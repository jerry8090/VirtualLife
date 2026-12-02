namespace VirtualLife.SaveSystem
{
    /// <summary>
    /// Service boundary for persistence (JSON file backend today; a server-backed one later).
    /// </summary>
    public interface ISaveService
    {
        string RootPath { get; }
        bool Exists(string key);
        bool Save<T>(string key, T data);
        bool TryLoad<T>(string key, out T data);
        /// <summary>Loads the previous-generation backup written before the last overwrite.</summary>
        bool TryLoadBackup<T>(string key, out T data);
        /// <summary>Renames the primary file to key.json.{tag}-{utc timestamp} so nothing is ever destroyed.</summary>
        bool MoveAside(string key, string tag);
        /// <summary>Deletes the primary file and its backup. Explicit resets only.</summary>
        bool Delete(string key);
    }
}
