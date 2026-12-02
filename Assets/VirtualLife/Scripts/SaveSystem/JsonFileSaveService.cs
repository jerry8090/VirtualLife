using System;
using System.IO;
using UnityEngine;

namespace VirtualLife.SaveSystem
{
    /// <summary>JSON-file implementation of ISaveService (JsonUtility, persistentDataPath/Saves).
    /// Write order: tmp file -> verify it parses -> copy current to .bak -> replace current. A crash at any
    /// point leaves either the old file, the .bak, or the new file intact.</summary>
    public sealed class JsonFileSaveService : ISaveService
    {
        private const string BackupExt = ".bak";
        public string RootPath { get; }

        public JsonFileSaveService(string rootDirectory = null)
        {
            RootPath = rootDirectory ?? Path.Combine(Application.persistentDataPath, "Saves");
        }

        public bool Exists(string key) =>
            TryGetPath(key, out string path) && (File.Exists(path) || File.Exists(path + BackupExt));

        public bool Save<T>(string key, T data)
        {
            if (!TryGetPath(key, out string path)) return false;
            try
            {
                Directory.CreateDirectory(RootPath);
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(data, true));
                if ((object)JsonUtility.FromJson<T>(File.ReadAllText(tmp)) == null)
                    throw new IOException("written file did not read back");
                if (File.Exists(path))
                {
                    File.Copy(path, path + BackupExt, true);
                    File.Delete(path);
                }
                File.Move(tmp, path);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[Save] Failed to save '{key}': {e.Message}");
                return false;
            }
        }

        public bool TryLoad<T>(string key, out T data) => TryRead(key, "", out data);
        public bool TryLoadBackup<T>(string key, out T data) => TryRead(key, BackupExt, out data);

        private bool TryRead<T>(string key, string suffix, out T data)
        {
            data = default;
            if (!TryGetPath(key, out string path)) return false;
            path += suffix;
            if (!File.Exists(path)) return false;
            try
            {
                data = JsonUtility.FromJson<T>(File.ReadAllText(path));
                return (object)data != null;
            }
            catch (Exception e)
            {
                Debug.LogError($"[Save] Failed to read '{Path.GetFileName(path)}': {e.Message}");
                data = default;
                return false;
            }
        }

        public bool MoveAside(string key, string tag)
        {
            if (!TryGetPath(key, out string path) || !File.Exists(path)) return false;
            try
            {
                File.Move(path, $"{path}.{tag}-{DateTime.UtcNow:yyyyMMddHHmmss}");
                return true;
            }
            catch (Exception e) { Debug.LogError($"[Save] Could not move '{key}' aside: {e.Message}"); return false; }
        }

        public bool Delete(string key)
        {
            if (!TryGetPath(key, out string path)) return false;
            bool any = false;
            try
            {
                foreach (string p in new[] { path, path + BackupExt, path + ".tmp" })
                    if (File.Exists(p)) { File.Delete(p); any = true; }
            }
            catch (Exception e) { Debug.LogError($"[Save] Failed to delete '{key}': {e.Message}"); }
            return any;
        }

        private bool TryGetPath(string key, out string path)
        {
            path = null;
            if (string.IsNullOrWhiteSpace(key) || key.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            {
                Debug.LogError($"[Save] Invalid save key '{key}'.");
                return false;
            }
            path = Path.Combine(RootPath, key + ".json");
            return true;
        }
    }
}
