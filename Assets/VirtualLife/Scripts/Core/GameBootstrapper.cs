using System;
using UnityEngine;
using VirtualLife.Persistence;
using VirtualLife.SaveSystem;

namespace VirtualLife.Core
{
    /// <summary>
    /// Application entry point. Lives only in the Bootstrap scene. Creates the persistent core
    /// services once (including the save system), then loads the main menu - or, optionally,
    /// straight into the saved world.
    /// </summary>
    public sealed class GameBootstrapper : MonoBehaviour
    {
        [SerializeField] private SceneCatalog catalog;
        [Tooltip("Editor-only: simulate a platform to test platform-specific UI.")]
        [SerializeField] private PlatformOverride platformOverride = PlatformOverride.None;
        [Tooltip("If a valid save exists, skip the main menu and load the saved world on launch.")]
        [SerializeField] private bool continueLastSaveOnLaunch = false;
        [SerializeField] private SaveSettings saveSettings = new SaveSettings();

        private void Start()
        {
            if (CoreServices.IsReady)
            {
                // Bootstrap was re-entered; never initialize twice.
                Debug.LogWarning("[Bootstrap] Core services already initialized; skipping initialization.");
                CoreServices.Scenes.TryLoad(CoreServices.Catalog.MainMenu);
                Destroy(gameObject);
                return;
            }

            try
            {
                Initialize();
            }
            catch (Exception e)
            {
                // Stay in Bootstrap; a clear console error beats a half-working game.
                Debug.LogError($"[Bootstrap] Initialization failed: {e.Message}\n{e}");
                return;
            }

            string target = catalog.MainMenu;
            if (continueLastSaveOnLaunch && CoreServices.Saves != null && CoreServices.Saves.TryGetContinueScene(out string saved))
                target = saved;
            CoreServices.Scenes.TryLoad(target);
        }

        private void Initialize() => CreateCore(catalog, platformOverride, saveSettings);

        /// <summary>Creates the persistent core services exactly once. Shared with DirectSceneTestBootstrap.</summary>
        internal static void CreateCore(SceneCatalog catalog, PlatformOverride platformOverride, SaveSettings saveSettings = null)
        {
            if (CoreServices.IsReady) return; // never create duplicate services
            if (catalog == null)
                throw new InvalidOperationException("SceneCatalog is not assigned.");
            if (!catalog.Validate(out string error))
                throw new InvalidOperationException(error);

            var root = new GameObject("VirtualLife.Core");
            DontDestroyOnLoad(root);
            try
            {
                var loader = root.AddComponent<SceneLoader>();
                var state = new GameStateManager();
                IPlatformService platform = new PlatformService(platformOverride);
                ISaveService save = new JsonFileSaveService();

                SaveSettings settings = saveSettings ?? new SaveSettings();
                var saves = new SaveManager(save, catalog, settings);
                saves.Load();            // never throws; bad files are moved aside, not deleted
                saves.Bind(loader);      // saves just before any scene change
                root.AddComponent<SaveLifecycle>().Init(saves, settings);

                CoreServices.Register(state, loader, platform, save, catalog, saves);
                SceneStateBinder.Bind(loader, state, catalog);
                Debug.Log($"[Bootstrap] Initialized. Platform: {platform.Kind}, Touchscreen: {platform.HasTouchscreen}, Save folder: {save.RootPath}");
            }
            catch
            {
                Destroy(root);
                throw;
            }
        }
    }
}
