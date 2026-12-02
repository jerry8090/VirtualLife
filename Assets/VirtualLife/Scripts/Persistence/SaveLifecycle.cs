using UnityEngine;

namespace VirtualLife.Persistence
{
    /// <summary>Lives on the DontDestroyOnLoad core root. Drives autosave and platform lifecycle saves.</summary>
    public sealed class SaveLifecycle : MonoBehaviour
    {
        private SaveManager saves;
        private SaveSettings settings;

        public void Init(SaveManager manager, SaveSettings s) { saves = manager; settings = s; }

        private void Update() => saves?.Tick(Time.realtimeSinceStartup);

        // Android: fired when backgrounded. Desktop: fired on focus loss because runInBackground is off.
        // The "nothing changed" check in SaveManager keeps alt-tabbing from touching the disk.
        private void OnApplicationPause(bool paused)
        {
            if (paused && settings != null && settings.saveOnPause) saves?.Save("application paused");
        }

        private void OnApplicationQuit() => saves?.Save("application quit");
    }
}
