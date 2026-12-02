#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using VirtualLife.Persistence;

namespace VirtualLife.EditorTools
{
    /// <summary>Stage 5 helpers for testing persistence in the Editor.</summary>
    public static class VirtualLifeStage5Tools
    {
        private static string SaveDir => Path.Combine(Application.persistentDataPath, "Saves");

        [MenuItem("Tools/VirtualLife/Stage 5/Open Save Folder")]
        public static void OpenFolder()
        {
            Directory.CreateDirectory(SaveDir);
            EditorUtility.RevealInFinder(SaveDir);
        }

        [MenuItem("Tools/VirtualLife/Stage 5/Log Save File")]
        public static void LogSave()
        {
            string path = Path.Combine(SaveDir, "save_default.json");
            Debug.Log(File.Exists(path) ? $"[Stage5] {path}\n{File.ReadAllText(path)}" : "[Stage5] No save file at " + path);
        }

        [MenuItem("Tools/VirtualLife/Stage 5/Delete Save (explicit reset)")]
        public static void DeleteSave()
        {
            if (!EditorUtility.DisplayDialog("Delete save", "Delete save_default.json and its .bak? (*.corrupt-*/*.archived-* copies are kept.)", "Delete", "Cancel")) return;
            foreach (string f in new[] { "save_default.json", "save_default.json.bak", "save_default.json.tmp" })
            {
                string p = Path.Combine(SaveDir, f);
                if (File.Exists(p)) File.Delete(p);
            }
            Debug.Log("[Stage5] Save deleted.");
        }

        [MenuItem("Tools/VirtualLife/Stage 5/Validate Persistent IDs (open scenes)")]
        public static void ValidateIds()
        {
            var all = Object.FindObjectsByType<PersistentObjectBase>(FindObjectsInactive.Include);
            int problems = 0;
            foreach (var o in all.Where(o => string.IsNullOrEmpty(new SerializedObject(o).FindProperty("persistentId").stringValue)))
            { Debug.LogError($"[Stage5] '{o.name}' has an empty PersistentId (context menu > Regenerate Persistent ID).", o); problems++; }
            foreach (var g in all.GroupBy(o => new SerializedObject(o).FindProperty("persistentId").stringValue).Where(g => !string.IsNullOrEmpty(g.Key) && g.Count() > 1))
                foreach (var o in g) { Debug.LogError($"[Stage5] Duplicate PersistentId on '{o.name}'.", o); problems++; }
            Debug.Log($"[Stage5] Checked {all.Length} persistent object(s); {problems} problem(s).");
        }
    }
}
#endif
