using System;
using System.Collections.Generic;
using UnityEngine;
using VirtualLife.Core;
using VirtualLife.Player;
using VirtualLife.SaveSystem;

namespace VirtualLife.Persistence
{
    /// <summary>
    /// Central save/load coordinator (plain C#, owned by CoreServices). Player data and world data are
    /// stored separately inside one SaveData. Local-only; nothing here assumes the device is the final
    /// authority, so a server can later supply/override SaveData through the same shape.
    /// Never throws to callers: failures are logged and reported through return values.
    /// </summary>
    public sealed class SaveManager
    {
        private const string Tag = "[Save] ";

        private readonly ISaveService storage;
        private readonly SceneCatalog catalog;
        private readonly SaveSettings settings;
        private readonly HashSet<IPersistentObject> restored = new();
        private readonly List<IPersistentObject> buffer = new();

        private string slotId = "default";
        private SaveData current;
        private bool saving, dirty, sceneReady, hasLastSaved;
        private float lastSaveAt = -999f, nextAutosaveAt, sessionStart;
        private long baseSeconds;
        private PlayerController player;
        private PlayerSaveTracker tracker;
        private string playerScene;
        private Vector3 lastSavedPos;
        private float lastSavedYaw;

        public SaveData Current => current;
        public string SlotId => slotId;
        private string Key => "save_" + slotId;

        public SaveManager(ISaveService storage, SceneCatalog catalog, SaveSettings settings)
        {
            this.storage = storage;
            this.catalog = catalog;
            this.settings = settings ?? new SaveSettings();
        }

        public void Bind(SceneLoader loader)
        {
            if (loader != null) loader.LoadStarted += OnSceneLoadStarted;
        }

        // ---------------- Profile management ----------------

        public bool HasSaveOnDisk => storage.Exists(Key);

        /// <summary>Loads the active slot. Returns true if an existing valid save was loaded.
        /// Missing/corrupt/unsupported data never throws and never deletes: bad files are moved aside.</summary>
        public bool Load()
        {
            restored.Clear();
            hasLastSaved = false;
            SaveData data = null;
            try
            {
                if (!storage.Exists(Key)) Debug.Log(Tag + "No save found; a new profile will be used.");
                else
                {
                    if (storage.TryLoad(Key, out SaveData primary) && IsValid(primary, "primary")) data = primary;
                    else
                    {
                        if (storage.MoveAside(Key, "corrupt")) Debug.LogWarning(Tag + "Primary save unusable; kept a copy next to it as *.corrupt-*.");
                        if (storage.TryLoadBackup(Key, out SaveData backup) && IsValid(backup, "backup"))
                        { data = backup; dirty = true; Debug.LogWarning(Tag + "Recovered progress from the backup file."); }
                        else Debug.LogError(Tag + "No usable save or backup. Starting a new profile (old files were preserved).");
                    }
                }
            }
            catch (Exception e) { Debug.LogError(Tag + "Load failed: " + e.Message); }

            current = data ?? CreateNew();
            sessionStart = Time.realtimeSinceStartup;
            baseSeconds = current.player.playTimeSeconds;
            if (data != null) Debug.Log($"{Tag}Loaded '{Key}' v{current.version}, saved {current.savedUtc}, scene '{current.player.sceneName}'.");
            return data != null;
        }

        /// <summary>Starts a fresh profile in memory. The existing file is archived (not deleted); the next save replaces it.</summary>
        public void NewGame()
        {
            try { storage.MoveAside(Key, "archived"); } catch (Exception e) { Debug.LogError(Tag + e.Message); }
            current = CreateNew();
            restored.Clear();
            hasLastSaved = false; dirty = true;
            baseSeconds = 0; sessionStart = Time.realtimeSinceStartup;
            Debug.Log(Tag + "New game started (previous save archived).");
        }

        /// <summary>Explicit destructive reset: deletes the slot's save and backup, then starts a new profile.</summary>
        public bool ResetSave()
        {
            bool ok = storage.Delete(Key);
            current = CreateNew();
            restored.Clear();
            hasLastSaved = false; dirty = false;
            baseSeconds = 0; sessionStart = Time.realtimeSinceStartup;
            Debug.LogWarning(Tag + "Save data reset by explicit request.");
            return ok;
        }

        /// <summary>Prepared for multiple save slots: saves the current slot, switches, loads the new one.</summary>
        public void SetActiveSlot(string id)
        {
            if (string.IsNullOrWhiteSpace(id) || id == slotId || saving) return;
            Save("slot switch");
            slotId = id;
            Load();
        }

        // ---------------- Continue / placement queries ----------------

        public bool TryGetContinueScene(out string scene)
        {
            scene = null;
            PlayerSaveData p = current?.player;
            if (p == null || !p.hasPosition || !catalog.IsWorldScene(p.sceneName) || !Application.CanStreamedLevelBeLoaded(p.sceneName)) return false;
            scene = p.sceneName;
            return true;
        }

        public bool TryGetSavedPlacement(string scene, out Vector3 position, out float yaw)
        {
            position = default; yaw = 0f;
            PlayerSaveData p = current?.player;
            if (p == null || !p.hasPosition || p.sceneName != scene) return false;
            position = p.position; yaw = p.yawDegrees;
            return true;
        }

        // ---------------- Runtime wiring ----------------

        /// <summary>Called by PlayerSpawnManager after the player is placed. Gameplay is "ready" from here.</summary>
        public void AttachPlayer(PlayerController p, string sceneName, Vector3 position, float yaw)
        {
            if (p == null) return;
            player = p;
            playerScene = sceneName;
            tracker = p.GetComponent<PlayerSaveTracker>();
            if (tracker == null) tracker = p.gameObject.AddComponent<PlayerSaveTracker>();
            tracker.Init(p.Movement, position, yaw);

            ApplyWorldState(sceneName);
            sceneReady = true;
            nextAutosaveAt = Time.realtimeSinceStartup + Mathf.Max(5f, settings.autosaveIntervalSeconds);
        }

        private void DetachPlayer()
        {
            sceneReady = false; player = null; tracker = null; playerScene = null;
            restored.Clear();
        }

        private void OnSceneLoadStarted(string scene)
        {
            if (settings.saveOnSceneChange) Save("scene change"); // old scene still alive here
            DetachPlayer();
        }

        // ---------------- Persistent objects ----------------

        /// <summary>Applies saved state to one object (once). Returns true if saved state existed.</summary>
        public bool RestoreObject(IPersistentObject o)
        {
            if (current == null || o == null || !restored.Add(o)) return false;
            PersistentObjectData e = current.world.Find(o.SceneName, o.PersistentId);
            if (e == null || string.IsNullOrEmpty(e.state)) return false;
            try { o.RestoreState(e.state); return true; }
            catch (Exception ex) { Debug.LogError($"{Tag}Could not restore '{o.PersistentId}': {ex.Message}"); return false; }
        }

        public void ForgetObject(IPersistentObject o) => restored.Remove(o);

        private void ApplyWorldState(string scene)
        {
            PersistentRegistry.Snapshot(buffer);
            for (int i = 0; i < buffer.Count; i++)
                if (buffer[i].SceneName == scene) RestoreObject(buffer[i]);
        }

        /// <summary>A persistent object changed; saved soon (debounced).</summary>
        public void RequestSave(string reason) => dirty = true;

        // ---------------- Saving ----------------

        public void Tick(float now)
        {
            if (!sceneReady || saving || current == null) return;
            if (settings.autosaveIntervalSeconds > 0f && now >= nextAutosaveAt)
            {
                nextAutosaveAt = now + settings.autosaveIntervalSeconds;
                Save("autosave");
            }
            else if (dirty && now - lastSaveAt >= settings.minSecondsBetweenSaves) Save("world changed");
        }

        public bool Save(string reason)
        {
            if (saving || current == null) return false;
            saving = true;
            try
            {
                bool havePlayer = sceneReady && player != null && tracker != null && tracker.HasValid;
                if (!havePlayer && !dirty) return true; // nothing meaningful to write
                if (havePlayer && !dirty && hasLastSaved &&
                    (tracker.Position - lastSavedPos).sqrMagnitude < 0.0025f &&
                    Mathf.Abs(Mathf.DeltaAngle(tracker.Yaw, lastSavedYaw)) < 1f) return true; // unchanged

                if (havePlayer)
                {
                    PlayerSaveData p = current.player;
                    p.sceneName = playerScene;
                    p.hasPosition = true;
                    p.position = tracker.Position;
                    p.yawDegrees = tracker.Yaw;
                }
                CaptureWorld();
                current.player.playTimeSeconds = baseSeconds + (long)(Time.realtimeSinceStartup - sessionStart);
                current.savedUtc = DateTime.UtcNow.ToString("o");
                current.saveCount++;

                bool ok = storage.Save(Key, current);
                if (ok)
                {
                    dirty = false;
                    lastSaveAt = Time.realtimeSinceStartup;
                    if (havePlayer) { hasLastSaved = true; lastSavedPos = tracker.Position; lastSavedYaw = tracker.Yaw; }
                    Debug.Log($"{Tag}Saved ({reason}) #{current.saveCount}.");
                }
                else Debug.LogError($"{Tag}Save failed ({reason}); will retry on the next opportunity.");
                return ok;
            }
            catch (Exception e) { Debug.LogError($"{Tag}Save error ({reason}): {e.Message}"); return false; }
            finally { saving = false; }
        }

        private void CaptureWorld()
        {
            PersistentRegistry.Snapshot(buffer);
            for (int i = 0; i < buffer.Count; i++)
            {
                IPersistentObject o = buffer[i];
                try
                {
                    string scene = o.SceneName;
                    if (string.IsNullOrEmpty(scene)) continue;
                    SceneWorldData sw = current.world.GetScene(scene, true);
                    PersistentObjectData e = sw.Find(o.PersistentId);
                    if (e == null) { e = new PersistentObjectData { id = o.PersistentId }; sw.objects.Add(e); }
                    e.type = o.StateType;
                    e.state = o.CaptureState();
                }
                catch (Exception ex) { Debug.LogError($"{Tag}Could not capture '{o.PersistentId}': {ex.Message}"); }
            }
        }

        // ---------------- Helpers ----------------

        private bool IsValid(SaveData d, string source)
        {
            d = SaveDataValidator.Migrate(d);
            if (SaveDataValidator.Validate(d, catalog, out string error)) return true;
            Debug.LogWarning($"{Tag}{source} save rejected: {error}");
            return false;
        }

        private SaveData CreateNew()
        {
            string now = DateTime.UtcNow.ToString("o");
            return new SaveData { slotId = slotId, playerId = Guid.NewGuid().ToString("N"), createdUtc = now, savedUtc = now };
        }
    }
}
