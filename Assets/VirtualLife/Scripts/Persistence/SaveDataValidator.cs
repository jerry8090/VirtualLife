using System.Collections.Generic;
using UnityEngine;
using VirtualLife.Core;

namespace VirtualLife.Persistence
{
    public static class SaveDataValidator
    {
        private const float MaxCoordinate = 100000f;

        /// <summary>Upgrades older versions in place. Version 1 is current, so this only fills missing parts.</summary>
        public static SaveData Migrate(SaveData d)
        {
            if (d == null) return null;
            d.player ??= new PlayerSaveData();
            d.world ??= new WorldSaveData();
            return d;
        }

        /// <summary>Hard failures (returns false): null, unknown version. Bad player position is soft: the
        /// position is dropped (new-game spawn) but world data is kept.</summary>
        public static bool Validate(SaveData d, SceneCatalog catalog, out string error)
        {
            error = null;
            if (d == null) { error = "save is null/unreadable"; return false; }
            if (d.version < 1 || d.version > SaveData.CurrentVersion)
            { error = $"unsupported save version {d.version} (this build supports 1..{SaveData.CurrentVersion})"; return false; }
            if (d.player == null || d.world == null) { error = "missing player/world section"; return false; }

            PlayerSaveData p = d.player;
            if (p.hasPosition)
            {
                if (!Finite(p.position) || Mathf.Abs(p.position.x) > MaxCoordinate || Mathf.Abs(p.position.y) > MaxCoordinate || Mathf.Abs(p.position.z) > MaxCoordinate || !Finite(p.yawDegrees))
                { Debug.LogWarning("[Save] Saved player position is not a valid number; falling back to the default spawn."); p.hasPosition = false; }
                else if (string.IsNullOrWhiteSpace(p.sceneName) || (catalog != null && !catalog.IsWorldScene(p.sceneName)))
                { Debug.LogWarning($"[Save] Saved scene '{p.sceneName}' is not a world scene; ignoring saved position."); p.hasPosition = false; }
                else p.yawDegrees = Mathf.Repeat(p.yawDegrees, 360f);
            }
            if (p.playTimeSeconds < 0) p.playTimeSeconds = 0;
            if (string.IsNullOrEmpty(d.playerId)) d.playerId = System.Guid.NewGuid().ToString("N");
            Sanitize(d.world);
            return true;
        }

        private static void Sanitize(WorldSaveData world)
        {
            world.scenes.RemoveAll(s => s == null || string.IsNullOrEmpty(s.sceneName));
            foreach (SceneWorldData s in world.scenes)
            {
                s.objects ??= new List<PersistentObjectData>();
                var seen = new HashSet<string>();
                s.objects.RemoveAll(o => o == null || string.IsNullOrEmpty(o.id) || !seen.Add(o.id));
            }
        }

        private static bool Finite(float f) => !float.IsNaN(f) && !float.IsInfinity(f);
        private static bool Finite(Vector3 v) => Finite(v.x) && Finite(v.y) && Finite(v.z);
    }
}
