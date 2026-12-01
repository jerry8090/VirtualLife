using System;
using UnityEngine;

namespace VirtualLife.Core
{
    /// <summary>
    /// DEVELOPMENT SAFETY NET. Pressing Play inside CommunityOne skips Bootstrap, so no core services
    /// exist and Pause / return-to-menu cannot work. This creates the same services (via the one shared
    /// CreateCore path, so there are never duplicates) before anything else wakes up.
    /// In the normal flow (Bootstrap -> MainMenu -> CommunityOne) services already exist and this does nothing.
    /// </summary>
    [DefaultExecutionOrder(-10000)]
    public sealed class DirectSceneTestBootstrap : MonoBehaviour
    {
        [SerializeField] private SceneCatalog catalog;
        [Tooltip("Editor-only: simulate a platform when testing directly.")]
        [SerializeField] private PlatformOverride platformOverride = PlatformOverride.None;

        private void Awake()
        {
            if (CoreServices.IsReady) return;

            if (catalog == null)
            {
                Debug.LogWarning("[DevBootstrap] No SceneCatalog assigned: Pause and menu navigation are unavailable. Start from the Bootstrap scene.", this);
                return;
            }

            try { GameBootstrapper.CreateCore(catalog, platformOverride); }
            catch (Exception e) { Debug.LogError("[DevBootstrap] Could not create core services: " + e.Message, this); return; }

            GameStateManager state = CoreServices.State;
            state.TryTransition(GameState.MainMenu);
            if (gameObject.scene.name == catalog.CommunityOne)
            {
                state.TryTransition(GameState.LoadingWorld);
                state.TryTransition(GameState.Playing);
            }
            Debug.LogWarning("[DevBootstrap] This scene was started directly (not via Bootstrap). Core services were created for testing only. The real flow is Bootstrap -> MainMenu -> CommunityOne.", this);
        }
    }
}
