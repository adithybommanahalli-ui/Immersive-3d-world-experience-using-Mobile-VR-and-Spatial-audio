using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Core
{
    /// <summary>
    /// Central scene navigation system for the 3D / VR exploration application.
    /// Manages loading the dedicated scenes for all seven environments and returning
    /// to the Main Menu cleanly without state or memory leaks.
    /// </summary>
    public class SceneNavigationManager : MonoBehaviour
    {
        public const string SCENE_MAIN_MENU         = "MainMenu";
        public const string SCENE_MODERN_CITY       = "Scene_ModernCity";
        public const string SCENE_MODULAR_CITY      = "Scene_ModularCity";
        public const string SCENE_MEDIEVAL_FORTRESS = "Scene_MedievalFortress";
        public const string SCENE_MOMOYAMA_CASTLE   = "Scene_MomoyamaCastle";
        public const string SCENE_NEW_YORK_HIGHWAY  = "Scene_NewYorkHighway";
        public const string SCENE_RACING_TRACK      = "Scene_RacingTrack";
        public const string SCENE_ROME_RIVERSIDE    = "Scene_RomeRiverside";

        public static readonly string[] EnvironmentScenes = new string[]
        {
            SCENE_MODERN_CITY,
            SCENE_MODULAR_CITY,
            SCENE_MEDIEVAL_FORTRESS,
            SCENE_MOMOYAMA_CASTLE,
            SCENE_NEW_YORK_HIGHWAY,
            SCENE_RACING_TRACK,
            SCENE_ROME_RIVERSIDE
        };

        public static SceneNavigationManager Instance { get; private set; }

        private bool isLoading = false;
        public bool IsLoading => isLoading;

        public event System.Action<float> OnLoadProgress;
        public event System.Action OnLoadStarted;
        public event System.Action OnLoadCompleted;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        /// <summary>
        /// Loads an environment scene by its unique scene name.
        /// </summary>
        public void LoadEnvironmentScene(string sceneName)
        {
            if (isLoading) return;
            StartCoroutine(LoadSceneAsyncCoroutine(sceneName));
        }

        /// <summary>
        /// Returns to the Main Menu scene safely, releasing VR / camera resources.
        /// </summary>
        public void ReturnToMainMenu()
        {
            if (isLoading) return;

            // Ensure any active XR / AR camera state is stopped
            var xr = Object.FindAnyObjectByType<XRModeManager>();
            if (xr != null && xr.CurrentMode == XRModeManager.AppMode.VR)
            {
                xr.EnterNormalMode();
            }

            StartCoroutine(LoadSceneAsyncCoroutine(SCENE_MAIN_MENU));
        }

        private IEnumerator LoadSceneAsyncCoroutine(string sceneName)
        {
            isLoading = true;
            OnLoadStarted?.Invoke();

            // Allow UI to update
            yield return null;

            // Clean up unused memory before loading new heavy 3D scene
            yield return Resources.UnloadUnusedAssets();
            System.GC.Collect();

            AsyncOperation asyncOp = SceneManager.LoadSceneAsync(sceneName);
            asyncOp.allowSceneActivation = true;

            while (!asyncOp.isDone)
            {
                float progress = Mathf.Clamp01(asyncOp.progress / 0.9f);
                OnLoadProgress?.Invoke(progress);
                yield return null;
            }

            OnLoadProgress?.Invoke(1f);
            yield return null;

            isLoading = false;
            OnLoadCompleted?.Invoke();
            Debug.Log($"[SceneNavigationManager] Scene '{sceneName}' loaded successfully.");
        }
    }
}
