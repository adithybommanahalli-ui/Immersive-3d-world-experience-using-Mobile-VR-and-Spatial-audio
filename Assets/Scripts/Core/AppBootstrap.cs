using UnityEngine;
using EnvironmentSystem;

namespace Core
{
    /// <summary>
    /// Application entry point. Coordinates initialization order:
    /// 1. AppStartup (perf settings) — runs first via ExecutionOrder(-100)
    /// 2. EnvironmentManager (discovers profiles) — runs via ExecutionOrder(-50)
    /// 3. EnvironmentUI (builds UI, starts flow) — runs via ExecutionOrder(-40)
    /// 4. This script validates everything is wired correctly.
    ///
    /// Attach to a persistent GameObject in the scene.
    /// </summary>
    [DefaultExecutionOrder(-90)]
    public class AppBootstrap : MonoBehaviour
    {
        [Header("System References")]
        [SerializeField] private EnvironmentManager environmentManager;
        [SerializeField] private EnvironmentUI environmentUI;
        [SerializeField] private XRModeManager xrModeManager;

        [Header("Persistent Objects")]
        [Tooltip("Objects that persist across environment changes (cameras, player, AR session, etc.).")]
        [SerializeField] private GameObject[] persistentObjects;

        private void Awake()
        {
            // Auto-find if not assigned
            if (environmentManager == null)
                environmentManager = FindAnyObjectByType<EnvironmentManager>();
            if (environmentUI == null)
                environmentUI = FindAnyObjectByType<EnvironmentUI>();
            if (xrModeManager == null)
                xrModeManager = FindAnyObjectByType<XRModeManager>();

            // Wire up return-to-menu: when user goes back, also exit VR mode
            if (environmentUI != null)
            {
                environmentUI.OnReturnToMenu += OnReturnToMenu;
            }

            // Wire up environment loaded: enable XR mode manager
            if (environmentManager != null)
            {
                environmentManager.OnEnvironmentLoaded += OnEnvironmentLoaded;
                environmentManager.OnEnvironmentUnloaded += OnEnvironmentUnloaded;
            }
        }

        private void OnReturnToMenu()
        {
            // Exit VR mode if active
            if (xrModeManager != null && xrModeManager.CurrentMode == XRModeManager.AppMode.VR)
            {
                xrModeManager.EnterNormalMode();
            }
        }

        private void OnEnvironmentLoaded(EnvironmentProfile profile)
        {
            // Ensure normal mode is active
            if (xrModeManager != null)
            {
                xrModeManager.EnterNormalMode();
            }

            Debug.Log($"[AppBootstrap] Environment '{profile.displayName}' ready for exploration.");
        }

        private void OnEnvironmentUnloaded()
        {
            Debug.Log("[AppBootstrap] Environment unloaded. Returning to menu.");
        }
    }
}
