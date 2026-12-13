using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Core;
using EnvironmentSystem;

namespace AudioSystem
{
    /// <summary>
    /// Persistent master audio coordinator across all scenes.
    /// Automatically loads the matching EnvironmentAudioProfile on scene load,
    /// tracks VR vs Normal mode for 3D spatialization, coordinates Day/Night audio,
    /// and enforces strictly one active AudioListener at all times.
    /// </summary>
    [DefaultExecutionOrder(-60)]
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        [Header("Profiles (Auto-loaded from Resources/AudioProfiles if empty)")]
        [SerializeField] private List<EnvironmentAudioProfile> profiles = new List<EnvironmentAudioProfile>();

        private AudioSettingsController settingsController;
        private BackgroundMusicController bgmController;
        private SpatialAudioController spatialController;
        private EnvironmentalSFXController sfxController;
        private AudioListener fallbackListener;

        private XRModeManager activeXRManager;
        private string activeSceneName = "";
        private float listenerCheckTimer = 0f;

        public AudioSettingsController Settings => settingsController;
        public BackgroundMusicController BGM => bgmController;
        public SpatialAudioController Spatial => spatialController;
        public EnvironmentalSFXController SFX => sfxController;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void EnsureInstanceAtStartup()
        {
            if (Instance != null) return;
            var existing = FindAnyObjectByType<AudioManager>();
            if (existing != null)
            {
                Instance = existing;
                return;
            }

            var go = new GameObject("AudioManager");
            go.AddComponent<AudioManager>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            InitializeSubsystems();
            LoadProfilesFromResources();
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void Start()
        {
            // Handle whichever scene is already loaded at startup
            HandleSceneAudio(SceneManager.GetActiveScene().name);
        }

        private void InitializeSubsystems()
        {
            settingsController = GetComponent<AudioSettingsController>() ?? gameObject.AddComponent<AudioSettingsController>();
            bgmController = GetComponent<BackgroundMusicController>() ?? gameObject.AddComponent<BackgroundMusicController>();
            spatialController = GetComponent<SpatialAudioController>() ?? gameObject.AddComponent<SpatialAudioController>();
            sfxController = GetComponent<EnvironmentalSFXController>() ?? gameObject.AddComponent<EnvironmentalSFXController>();

            fallbackListener = GetComponent<AudioListener>() ?? gameObject.AddComponent<AudioListener>();
            fallbackListener.enabled = false;

            bgmController.Initialize(settingsController);
            spatialController.Initialize();
            sfxController.Initialize(settingsController, spatialController);

            settingsController.OnSettingsChanged += OnAudioSettingsChanged;
        }

        private void LoadProfilesFromResources()
        {
            var loaded = Resources.LoadAll<EnvironmentAudioProfile>("AudioProfiles");
            if (loaded != null && loaded.Length > 0)
            {
                profiles.Clear();
                profiles.AddRange(loaded);
            }
        }

        private void OnAudioSettingsChanged()
        {
            if (bgmController != null) bgmController.RefreshVolume();
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            HandleSceneAudio(scene.name);
        }

        public void HandleSceneAudio(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName)) return;
            activeSceneName = sceneName;

            activeXRManager = FindAnyObjectByType<XRModeManager>();
            var dayNight = FindAnyObjectByType<DayNightCycleController>();
            sfxController.BindDayNightController(dayNight);

            EnsureSingleAudioListener();

            EnvironmentAudioProfile profile = FindProfileForScene(sceneName);
            if (profile != null)
            {
                bgmController.PlayBGM(profile.bgmClip, profile.bgmBaseVolume, profile.bgmFadeInSeconds, profile.bgmFadeOutSeconds);
                sfxController.LoadEnvironmentSFX(profile);
                Debug.Log($"[AudioManager] Engaged audio profile '{profile.environmentDisplayName}' for scene '{sceneName}' ({profile.spatialSounds.Count} spatial sources).");
            }
            else
            {
                // MainMenu or non-environment scene: fade out previous environment audio cleanly
                bgmController.StopBGM(1.0f);
                sfxController.StopAllSFX(0.8f);
            }
        }

        private EnvironmentAudioProfile FindProfileForScene(string sceneName)
        {
            if (profiles.Count == 0) LoadProfilesFromResources();

            for (int i = 0; i < profiles.Count; i++)
            {
                var p = profiles[i];
                if (p != null && string.Equals(p.environmentSceneName, sceneName, System.StringComparison.OrdinalIgnoreCase))
                    return p;
            }
            return null;
        }

        private void Update()
        {
            // Keep VR vs Normal spatialization synchronized with XRModeManager
            if (activeXRManager != null && spatialController != null)
            {
                spatialController.SetVRMode(activeXRManager.CurrentMode == XRModeManager.AppMode.VR);
            }

            // Periodically verify listener reference & enforce no duplicate AudioListeners
            listenerCheckTimer += Time.unscaledDeltaTime;
            if (listenerCheckTimer >= 0.25f)
            {
                listenerCheckTimer = 0f;
                EnsureSingleAudioListener();
            }
        }

        /// <summary>
        /// Guarantees exactly one enabled AudioListener exists at all times:
        /// prefers scene camera listeners (VR_Camera / LeftEyeCamera) and disables fallback;
        /// enables fallback only on camera-less scenes like MainMenu.
        /// </summary>
        private void EnsureSingleAudioListener()
        {
            var listeners = FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            AudioListener activeSceneListener = null;

            for (int i = 0; i < listeners.Length; i++)
            {
                var l = listeners[i];
                if (l == null || l == fallbackListener) continue;
                if (l.enabled && l.gameObject.activeInHierarchy)
                {
                    if (activeSceneListener == null)
                    {
                        activeSceneListener = l;
                    }
                    else
                    {
                        // Duplicate enabled listener found — disable extra one
                        l.enabled = false;
                    }
                }
            }

            if (activeSceneListener != null)
            {
                if (fallbackListener != null && fallbackListener.enabled)
                    fallbackListener.enabled = false;
                if (spatialController != null)
                    spatialController.SetListenerTransform(activeSceneListener.transform);
            }
            else
            {
                if (fallbackListener != null && !fallbackListener.enabled)
                    fallbackListener.enabled = true;
                if (spatialController != null)
                    spatialController.SetListenerTransform(transform);
            }
        }

        private void OnDestroy()
        {
            if (settingsController != null)
                settingsController.OnSettingsChanged -= OnAudioSettingsChanged;
        }
    }
}
