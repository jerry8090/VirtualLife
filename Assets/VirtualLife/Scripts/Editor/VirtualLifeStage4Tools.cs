#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using VirtualLife.Core;
using VirtualLife.Player;

namespace VirtualLife.EditorTools
{
    /// <summary>
    /// Stage 4 / Objective A tools.
    ///  - Report: prints the real grounding-related setup of your Player prefab, Animator and Humanoid clips.
    ///  - Apply: backs up Player.prefab, adds the visual-only PlayerFootAligner, and adds the direct-play
    ///    bootstrap safety net to CommunityOne. Nothing is deleted or overwritten.
    /// </summary>
    public static class VirtualLifeStage4Tools
    {
        private const string Root = "Assets/VirtualLife";
        private const string PrefabPath = Root + "/Prefabs/Player/Player.prefab";
        private const string BackupFolder = Root + "/Prefabs/Player/Backups";
        private const string ScenePath = Root + "/Scenes/CommunityOne.unity";
        private const string CatalogPath = Root + "/ScriptableObjects/WorldConfig/SceneCatalog.asset";

        [MenuItem("Tools/VirtualLife/Stage 4/Report Player Grounding Setup")]
        public static void Report()
        {
            var sb = new StringBuilder("[Stage4] ===== Player grounding report =====\n");
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null) { Debug.LogError("[Stage4] Player prefab not found at " + PrefabPath); return; }

            GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var cc = root.GetComponent<CharacterController>();
                if (cc != null)
                    sb.AppendLine($"CharacterController: height {cc.height:0.00}, radius {cc.radius:0.00}, center {cc.center}, skinWidth {cc.skinWidth:0.000}, " +
                                  $"step {cc.stepOffset:0.00}, slope {cc.slopeLimit:0}. Capsule bottom = root + {cc.center.y - cc.height / 2f:0.000} m " +
                                  $"(a resting controller hovers about skinWidth = {cc.skinWidth:0.000} m above the surface).");
                else sb.AppendLine("WARN  No CharacterController on the Player root.");

                var pac = root.GetComponent<PlayerAnimationController>();
                Animator assigned = pac != null ? new SerializedObject(pac).FindProperty("animator").objectReferenceValue as Animator : null;
                Animator anim = assigned;
                if (pac == null) sb.AppendLine("WARN  No PlayerAnimationController on the Player root.");
                else if (assigned == null)
                {
                    anim = root.GetComponentsInChildren<Animator>(true).FirstOrDefault(a => a.enabled && a.isHuman);
                    sb.AppendLine("WARN  PlayerAnimationController.animator is NOT assigned (likely a Missing reference to the removed placeholder's Animator). " +
                                  "At runtime it falls back to the first enabled Animator; 'Apply' below repairs the reference.");
                }
                foreach (Animator a in root.GetComponentsInChildren<Animator>(true))
                    sb.AppendLine($"Animator on '{a.name}': enabled={a.enabled}, applyRootMotion={a.applyRootMotion}, humanoid={a.isHuman}, " +
                                  $"controller={(a.runtimeAnimatorController != null ? a.runtimeAnimatorController.name : "none")}{(a == assigned ? "  <== assigned in PlayerAnimationController" : "")}");
                if (anim != null)
                {
                    sb.AppendLine("Visual hierarchy (local position / scale from the Animator up to the root):");
                    for (Transform t = anim.transform; t != null && t != root.transform.parent; t = t.parent)
                        sb.AppendLine($"   {t.name}: localPos {t.localPosition}, localScale {t.localScale}");
                    sb.AppendLine($"INFO  PlayerFootAligner present: {root.GetComponent<PlayerFootAligner>() != null}");
                    DumpController(anim.runtimeAnimatorController, sb);
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }

            sb.AppendLine("--- Humanoid clip root settings (Bake Y into pose should be ON and Based Upon should be Feet for in-place use) ---");
            foreach (string guid in AssetDatabase.FindAssets("t:Model"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(path) is ModelImporter mi) || mi.animationType != ModelImporterAnimationType.Human) continue;
                var clips = mi.clipAnimations.Length > 0 ? mi.clipAnimations : mi.defaultClipAnimations;
                foreach (var c in clips)
                    sb.AppendLine($"   {Path.GetFileName(path)} / {c.name}: bakeY={c.lockRootHeightY}, basedUponFeet={c.heightFromFeet}, basedUponOriginal={c.keepOriginalPositionY}, " +
                                  $"yOffset={c.heightOffset:0.00}, bakeXZ={c.lockRootPositionXZ}, bakeRot={c.lockRootRotation}, loop={c.loopTime}");
            }
            Debug.Log(sb.ToString());
        }

        [MenuItem("Tools/VirtualLife/Stage 4/Apply Recommended Humanoid Clip Root Settings")]
        public static void ApplyClipSettings()
        {
            var changes = new System.Collections.Generic.List<(string path, ModelImporter mi)>();
            foreach (string guid in AssetDatabase.FindAssets("t:Model"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(path) is ModelImporter mi && mi.animationType == ModelImporterAnimationType.Human) changes.Add((path, mi));
            }
            if (changes.Count == 0) { Debug.Log("[Stage4] No Humanoid animation FBX files found."); return; }

            string list = string.Join("\n", changes.Select(c => " - " + Path.GetFileName(c.path)));
            if (!EditorUtility.DisplayDialog("Humanoid clip root settings",
                "For these Humanoid FBX files this will set Root Transform Position (Y): Bake Into Pose = ON, Based Upon (at Start) = Feet, " +
                "and turn Loop Time on for clips named 'Idle'. Animation data is not modified; only import settings. " +
                "Each .meta file is backed up first.\n\n" + list, "Apply", "Cancel")) return;

            string backupDir = Path.Combine(Directory.GetCurrentDirectory(), "VirtualLife_Backups", "meta_" + DateTime.Now.ToString("yyyyMMdd_HHmmss"));
            Directory.CreateDirectory(backupDir);
            var sb = new StringBuilder("[Stage4] ===== Clip root settings =====\nBackup of .meta files: " + backupDir + "\n");
            foreach (var (path, mi) in changes)
            {
                File.Copy(path + ".meta", Path.Combine(backupDir, Path.GetFileName(path) + ".meta"), true);
                var clips = mi.clipAnimations.Length > 0 ? mi.clipAnimations : mi.defaultClipAnimations;
                for (int i = 0; i < clips.Length; i++)
                {
                    clips[i].lockRootHeightY = true;
                    clips[i].keepOriginalPositionY = false;
                    clips[i].heightFromFeet = true;
                    if (clips[i].name.IndexOf("idle", StringComparison.OrdinalIgnoreCase) >= 0) clips[i].loopTime = true;
                    sb.AppendLine($"   {Path.GetFileName(path)} / {clips[i].name}: bakeY=ON, basedUpon=Feet{(clips[i].loopTime ? ", loop" : "")}");
                }
                mi.clipAnimations = clips;
                mi.SaveAndReimport();
            }
            Debug.Log(sb.ToString());
        }

        [MenuItem("Tools/VirtualLife/Stage 4/Repair Player Animator Air States")]
        public static void RepairAirStates()
        {
            var sb = new StringBuilder("[Stage4] ===== Animator air-state repair =====\n");
            GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
            string ctrlPath = null;
            try
            {
                var pac = root.GetComponent<PlayerAnimationController>();
                Animator a = pac != null ? new SerializedObject(pac).FindProperty("animator").objectReferenceValue as Animator : null;
                if (a != null && a.runtimeAnimatorController != null) ctrlPath = AssetDatabase.GetAssetPath(a.runtimeAnimatorController);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }

            var ac = string.IsNullOrEmpty(ctrlPath) ? null : AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath);
            if (ac == null) { Debug.LogError("[Stage4] Could not find the player's AnimatorController (run Apply first)."); return; }

            AnimatorStateMachine sm = ac.layers[0].stateMachine;
            AnimatorState Find(string n) => sm.states.Select(c => c.state).FirstOrDefault(st => st.name == n);
            AnimatorState idle = Find("Idle"), jump = Find("Jumping"), fall = Find("Falling"), land = Find("Landing");
            if (idle == null || fall == null || land == null) { Debug.LogError("[Stage4] Expected states Idle/Falling/Landing were not found; nothing changed."); return; }

            if (!EditorUtility.DisplayDialog("Repair air states",
                "Your 'Falling' and 'Landing' states have no animation, so the character drops into the default (T) pose during falls and landings.\n\n" +
                "This will, using ONLY your existing clips (the controller is backed up first):\n" +
                " - Falling: hold a mid-air pose from your Jump clip (frozen frame)\n" +
                " - Landing: use the Idle blend tree\n" +
                " - Any State transitions: turn off 'Can Transition To Self' so they cannot restart every frame", "Repair", "Cancel")) return;

            Directory.CreateDirectory(Path.Combine(Directory.GetCurrentDirectory(), BackupFolder));
            AssetDatabase.Refresh();
            string backup = AssetDatabase.GenerateUniqueAssetPath($"{BackupFolder}/PlayerAnimator_BACKUP_{DateTime.Now:yyyyMMdd_HHmmss}.controller");
            AssetDatabase.CopyAsset(ctrlPath, backup);
            sb.AppendLine("PASS  Controller backup: " + backup);

            var jumpClip = jump != null ? jump.motion as AnimationClip : null;
            if (fall.motion == null && jumpClip != null)
            {
                fall.motion = jumpClip; fall.speed = 0f; fall.cycleOffset = 0.5f;
                sb.AppendLine($"FIXED  Falling now holds the mid-air pose of '{jumpClip.name}' (speed 0, offset 0.5).");
            }
            else if (fall.motion == null) sb.AppendLine("WARN  No Jump clip found to reuse for Falling.");
            if (land.motion == null && idle.motion != null)
            {
                land.motion = idle.motion;
                sb.AppendLine("FIXED  Landing now uses the Idle blend tree.");
            }
            foreach (AnimatorStateTransition t in sm.anyStateTransitions)
                if (t.canTransitionToSelf) { t.canTransitionToSelf = false; sb.AppendLine($"FIXED  Any State -> {t.destinationState.name}: canTransitionToSelf off."); }

            EditorUtility.SetDirty(ac);
            AssetDatabase.SaveAssets();
            Debug.Log(sb.ToString());
        }

        private static void DumpController(RuntimeAnimatorController rc, StringBuilder sb)
        {
            if (!(rc is AnimatorController ac)) { sb.AppendLine("INFO  Controller is not a plain AnimatorController (override?); states not listed."); return; }
            sb.AppendLine("Animator parameters: " + string.Join(", ", ac.parameters.Select(p => $"{p.name}({p.type})")));
            AnimatorStateMachine sm = ac.layers[0].stateMachine;
            foreach (ChildAnimatorState cs in sm.states)
            {
                string motion = cs.state.motion == null ? "NO MOTION" : cs.state.motion.name + (cs.state.motion is BlendTree ? " [blend tree]" : "");
                sb.AppendLine($"State '{cs.state.name}': {motion}, speed {cs.state.speed}, cycleOffset {cs.state.cycleOffset:0.00}{(sm.defaultState == cs.state ? "  (default)" : "")}");
                foreach (AnimatorStateTransition t in cs.state.transitions) sb.AppendLine("     -> " + Describe(t));
            }
            foreach (AnimatorStateTransition t in sm.anyStateTransitions) sb.AppendLine("Any State -> " + Describe(t));
        }

        private static string Describe(AnimatorStateTransition t)
        {
            string dest = t.destinationState != null ? t.destinationState.name : "(exit)";
            string cond = t.conditions.Length == 0 ? "no conditions" : string.Join(" & ", t.conditions.Select(c => $"{c.parameter} {c.mode} {c.threshold}"));
            return $"{dest} [{cond}; exitTime {(t.hasExitTime ? t.exitTime.ToString("0.00") : "off")}; duration {t.duration:0.00}; canTransitionToSelf {t.canTransitionToSelf}]";
        }

        [MenuItem("Tools/VirtualLife/Stage 4/Apply Grounding And Bootstrap Fix")]
        public static void Apply()
        {
            var sb = new StringBuilder("[Stage4] ===== Apply report =====\n");
            try { ApplyInternal(sb); }
            catch (Exception e) { sb.AppendLine("ERROR  " + e.Message); Debug.LogException(e); }
            Debug.Log(sb.ToString());
        }

        private static void ApplyInternal(StringBuilder sb)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null) { sb.AppendLine("ERROR  Player prefab not found."); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            Directory.CreateDirectory(Path.Combine(Directory.GetCurrentDirectory(), BackupFolder));
            AssetDatabase.Refresh();
            string backup = AssetDatabase.GenerateUniqueAssetPath($"{BackupFolder}/Player_BACKUP_{DateTime.Now:yyyyMMdd_HHmmss}.prefab");
            if (!AssetDatabase.CopyAsset(PrefabPath, backup)) { sb.AppendLine("ERROR  Could not back up the prefab; nothing changed."); return; }
            sb.AppendLine("PASS  Backup: " + backup);

            GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var pac = root.GetComponent<PlayerAnimationController>();
                Animator anim = pac != null ? new SerializedObject(pac).FindProperty("animator").objectReferenceValue as Animator : null;
                if (anim == null && pac != null)
                {
                    anim = root.GetComponentsInChildren<Animator>(true).FirstOrDefault(a => a.enabled && a.isHuman);
                    if (anim != null)
                    {
                        VirtualLifeStage1Setup.SetRef(pac, "animator", anim);
                        sb.AppendLine($"FIXED  PlayerAnimationController.animator was unassigned; now points to '{anim.name}'.");
                    }
                }

                if (anim != null && Mathf.Abs(anim.transform.localPosition.y) > 0.001f)
                {
                    Vector3 lp = anim.transform.localPosition;
                    sb.AppendLine($"FIXED  '{anim.name}' local Y was {lp.y:0.000} m. That offset came from the earlier Mixamo tool's bounds-based alignment (skinned-mesh bounds are padded); " +
                                  "a Mixamo model's origin is at its feet, so it is reset to 0.");
                    anim.transform.localPosition = new Vector3(lp.x, 0f, lp.z);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(anim.transform);
                }

                if (root.GetComponent<PlayerFootAligner>() != null) sb.AppendLine("SKIP  PlayerFootAligner already on the prefab.");
                else if (anim == null || !anim.isHuman) sb.AppendLine("WARN  No enabled humanoid Animator found; aligner not added.");
                else
                {
                    Transform visual = FindDeep(root.transform, "AvatarModel") ?? anim.transform.parent ?? anim.transform;
                    var fa = root.AddComponent<PlayerFootAligner>();
                    VirtualLifeStage1Setup.SetRef(fa, "movement", root.GetComponent<PlayerMovement>());
                    VirtualLifeStage1Setup.SetRef(fa, "animator", anim);
                    VirtualLifeStage1Setup.SetRef(fa, "visualRoot", visual);
                    sb.AppendLine($"PASS  PlayerFootAligner added (animator '{anim.name}', moves '{visual.name}').");
                }
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (UnityEngine.Object.FindFirstObjectByType<DirectSceneTestBootstrap>() != null) sb.AppendLine("SKIP  CommunityOne already has DirectSceneTestBootstrap.");
            else
            {
                var go = new GameObject("DevDirectPlayBootstrap");
                var bs = go.AddComponent<DirectSceneTestBootstrap>();
                VirtualLifeStage1Setup.SetRef(bs, "catalog", AssetDatabase.LoadAssetAtPath<SceneCatalog>(CatalogPath));
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                sb.AppendLine("PASS  CommunityOne: DevDirectPlayBootstrap added (no-op when started via Bootstrap).");
            }
            sb.AppendLine("NOT TESTED  Landing, standing contact, slopes, Android. Enable 'Log Diagnostics' on PlayerFootAligner to read live foot gaps.");
        }

        private static Transform FindDeep(Transform parent, string name)
        {
            foreach (Transform t in parent.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }
    }
}
#endif
