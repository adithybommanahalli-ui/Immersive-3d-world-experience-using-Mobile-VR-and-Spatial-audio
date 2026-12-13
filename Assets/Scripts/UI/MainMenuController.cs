using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Core;
using MobileControls;

namespace UI
{
    /// <summary>
    /// Master controller for the Main Menu scene (Scene 0).
    /// Displays the premium environment-selection menu immediately upon app launch
    /// with zero startup delay or splash screen.
    /// Manages cards for all 7 GLB environments, thumbnail previews, control settings,
    /// and scene transitions via SceneNavigationManager.
    /// </summary>
    public class MainMenuController : MonoBehaviour
    {
        [System.Serializable]
        public class EnvironmentCardInfo
        {
            public string displayName;
            public string sceneName;
            public string description;
            public string glbFileName;
            public string thumbnailPath;
            public bool hasWater;
            public bool hasVegetation;
        }

        [Header("UI References")]
        [SerializeField] private Canvas menuCanvas;
        [SerializeField] private GameObject settingsModal;
        [SerializeField] private GameObject loadingOverlay;
        [SerializeField] private Slider loadingProgressBar;
        [SerializeField] private Text loadingStatusText;
        [SerializeField] private Text loadingEnvNameText;

        // Theme colors matching premium 3D exploration games
        private static readonly Color BgDark          = new Color(0.035f, 0.065f, 0.09f, 1f);
        private static readonly Color HeaderBg        = new Color(0.055f, 0.10f, 0.14f, 1f);
        private static readonly Color CardBg          = new Color(0.08f, 0.14f, 0.19f, 1f);
        private static readonly Color CardBgHighlight = new Color(0.16f, 0.21f, 0.32f, 1f);
        private static readonly Color AccentBlue      = new Color(0.18f, 0.45f, 0.95f, 1f);
        private static readonly Color AccentBlueActive= new Color(0.12f, 0.35f, 0.85f, 1f);
        private static readonly Color AccentCyan      = new Color(0.41f, 0.89f, 0.81f, 1f);
        private static readonly Color TextWhite       = new Color(0.96f, 0.97f, 1.0f, 1f);
        private static readonly Color TextMuted       = new Color(0.65f, 0.70f, 0.80f, 1f);

        private readonly List<EnvironmentCardInfo> environments = new List<EnvironmentCardInfo>()
        {
            new EnvironmentCardInfo
            {
                displayName = "Modern City",
                sceneName = SceneNavigationManager.SCENE_MODERN_CITY,
                description = "Dense urban metropolis with towering skyscrapers, paved avenues, and city architecture.",
                glbFileName = "city.glb",
                thumbnailPath = "Assets/Textures/Thumbnails/Thumb_ModernCity.png",
                hasWater = false,
                hasVegetation = true
            },
            new EnvironmentCardInfo
            {
                displayName = "Modular City",
                sceneName = SceneNavigationManager.SCENE_MODULAR_CITY,
                description = "Architectural modular city block with detailed buildings, sidewalks, and urban walkways.",
                glbFileName = "Modular_city.glb",
                thumbnailPath = "Assets/Textures/Thumbnails/Thumb_ModularCity.png",
                hasWater = false,
                hasVegetation = true
            },
            new EnvironmentCardInfo
            {
                displayName = "Medieval Fortress",
                sceneName = SceneNavigationManager.SCENE_MEDIEVAL_FORTRESS,
                description = "Ancient stone fortress with courtyard paths, high ramparts, watchtowers, and fortifications.",
                glbFileName = "fortress.glb",
                thumbnailPath = "Assets/Textures/Thumbnails/Thumb_MedievalFortress.png",
                hasWater = false,
                hasVegetation = true
            },
            new EnvironmentCardInfo
            {
                displayName = "Momoyama Castle",
                sceneName = SceneNavigationManager.SCENE_MOMOYAMA_CASTLE,
                description = "Historic Japanese castle photogrammetry scan with massive stone base and multi-tiered roofs.",
                glbFileName = "momoyama_castle_-rawscan.glb",
                thumbnailPath = "Assets/Textures/Thumbnails/Thumb_MomoyamaCastle.png",
                hasWater = false,
                hasVegetation = true
            },
            new EnvironmentCardInfo
            {
                displayName = "New York Highway",
                sceneName = SceneNavigationManager.SCENE_NEW_YORK_HIGHWAY,
                description = "Multi-lane elevated highway corridor overlooking vast metropolitan skyscraper vistas.",
                glbFileName = "New_York_Highway.glb",
                thumbnailPath = "Assets/Textures/Thumbnails/Thumb_NewYorkHighway.png",
                hasWater = false,
                hasVegetation = false
            },
            new EnvironmentCardInfo
            {
                displayName = "Racing Track",
                sceneName = SceneNavigationManager.SCENE_RACING_TRACK,
                description = "High-speed asphalt race circuit with grandstands, curbs, safety barriers, and trackside scenery.",
                glbFileName = "racing_track.glb",
                thumbnailPath = "Assets/Textures/Thumbnails/Thumb_RacingTrack.png",
                hasWater = false,
                hasVegetation = true
            },
            new EnvironmentCardInfo
            {
                displayName = "Rome Riverside",
                sceneName = SceneNavigationManager.SCENE_ROME_RIVERSIDE,
                description = "Historic Roman riverside promenade featuring Tiber river waters, stone bridges, and embankments.",
                glbFileName = "rome_river_side.glb",
                thumbnailPath = "Assets/Textures/Thumbnails/Thumb_RomeRiverside.png",
                hasWater = true,
                hasVegetation = true
            }
        };

        private int selectedWorld;
        private readonly Dictionary<string, Sprite> thumbnailSprites = new Dictionary<string, Sprite>();
        private Image worldArt;
        private Text worldName, worldDescription, worldIndex;
        private GameObject worldControls;
        private Texture2D shadeTexture;

        private void Awake()
        {
            if (menuCanvas == null) menuCanvas = FindAnyObjectByType<Canvas>();
            EnsureSceneNavigationManager();
            BuildUI();
        }

        private void EnsureSceneNavigationManager()
        {
            if (SceneNavigationManager.Instance == null)
            {
                var go = new GameObject("SceneNavigationManager");
                go.AddComponent<SceneNavigationManager>();
            }
        }

        private void Start()
        {
            // Subscribe to loading progress
            if (SceneNavigationManager.Instance != null)
            {
                SceneNavigationManager.Instance.OnLoadStarted += ShowLoading;
                SceneNavigationManager.Instance.OnLoadProgress += UpdateLoading;
                SceneNavigationManager.Instance.OnLoadCompleted += HideLoading;
            }

            if (loadingOverlay != null) loadingOverlay.SetActive(false);
            if (settingsModal != null) settingsModal.SetActive(false);
        }

        private void OnDestroy()
        {
            foreach (var sprite in thumbnailSprites.Values) Destroy(sprite);
            if (shadeTexture != null) Destroy(shadeTexture);
            if (SceneNavigationManager.Instance != null)
            {
                SceneNavigationManager.Instance.OnLoadStarted -= ShowLoading;
                SceneNavigationManager.Instance.OnLoadProgress -= UpdateLoading;
                SceneNavigationManager.Instance.OnLoadCompleted -= HideLoading;
            }
        }

        private void BuildUI()
        {
            if (menuCanvas == null) return;

            var bg = CreateFullscreenPanel("World backdrop", menuCanvas.transform, BgDark);
            var art = CreateRect("Destination art", bg.transform, Vector2.zero, Vector2.zero,
                Vector2.zero, Vector2.one, new Vector2(.5f, .5f));
            worldArt = art.AddComponent<Image>();
            worldArt.raycastTarget = false;
            var fit = art.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = 16f / 9f;

            // A continuous shadow keeps the foreground readable across all seven landscapes.
            var shade = CreateRect("Foreground shade", bg.transform, Vector2.zero, Vector2.zero,
                Vector2.zero, Vector2.one, new Vector2(.5f, .5f)).AddComponent<RawImage>();
            shadeTexture = new Texture2D(64, 32, TextureFormat.RGBA32, false);
            shadeTexture.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 64; x++)
                {
                    float leftShade = Mathf.Pow(1f - x / 63f, 2f);
                    float bottom = Mathf.Pow(1f - y / 31f, 3f);
                    shadeTexture.SetPixel(x, y, new Color(.025f, .048f, .055f,
                        Mathf.Clamp01(.12f + .74f * leftShade + .62f * bottom)));
                }
            shadeTexture.Apply(false, true);
            shade.texture = shadeTexture;
            shade.raycastTarget = false;

            worldControls = CreateRect("World selection", bg.transform, Vector2.zero, Vector2.zero,
                Vector2.zero, Vector2.one, new Vector2(.5f, .5f));
            var ui = worldControls.transform;
            Vector2 topLeft = Vector2.up;
            Vector2 topRight = Vector2.one;
            var gold = new Color(.99f, .77f, .40f);
            var glass = new Color(.045f, .09f, .10f, .90f);
            CreateLabel(ui, "Game title", "ARVR  /  EXPLORER", 24, FontStyle.Bold, TextWhite,
                new Vector2(54, -40), new Vector2(340, 50), TextAnchor.MiddleLeft, topLeft, topLeft, topLeft);
            var settings = BuildButton(ui, "Settings", new Vector2(-48, -40), new Vector2(150, 56),
                glass, topRight, topRight, topRight);
            settings.GetComponent<Button>().onClick.AddListener(() => {
                worldControls.SetActive(false);
                settingsModal.SetActive(true);
            });

            Vector2 left = Vector2.zero;
            worldIndex = CreateLabel(ui, "World index", "", 21, FontStyle.Bold, gold,
                new Vector2(54, 299), new Vector2(500, 36), TextAnchor.MiddleLeft, left, left, left);
            worldName = CreateLabel(ui, "World name", "", 72, FontStyle.Bold, TextWhite,
                new Vector2(50, 199), new Vector2(-105, 102), TextAnchor.MiddleLeft, left, Vector2.right, left);
            worldName.resizeTextForBestFit = true;
            worldName.resizeTextMinSize = 34;
            worldName.resizeTextMaxSize = 72;
            worldDescription = CreateLabel(ui, "Location description", "", 23, FontStyle.Normal, TextWhite,
                new Vector2(54, 131), new Vector2(-108, 66), TextAnchor.UpperLeft, left, new Vector2(.90f, 0), left);
            var enter = BuildButton(ui, "Enter world", new Vector2(54, 48), new Vector2(208, 66),
                gold, left, left, left);
            enter.GetComponentInChildren<Text>().color = BgDark;
            enter.GetComponent<Button>().onClick.AddListener(() => LaunchEnvironment(environments[selectedWorld]));
            var previous = BuildButton(ui, "‹", new Vector2(282, 48), new Vector2(72, 66), glass, left, left, left);
            var next = BuildButton(ui, "›", new Vector2(362, 48), new Vector2(72, 66), glass, left, left, left);
            previous.GetComponentInChildren<Text>().fontSize = next.GetComponentInChildren<Text>().fontSize = 36;
            previous.GetComponent<Button>().onClick.AddListener(() => SelectWorld(-1));
            next.GetComponent<Button>().onClick.AddListener(() => SelectWorld(1));
            SelectWorld(0);
            BuildSettingsModal();
            BuildLoadingOverlay();
        }

        private void SelectWorld(int direction)
        {
            selectedWorld = (selectedWorld + direction + environments.Count) % environments.Count;
            var world = environments[selectedWorld];
            if (!thumbnailSprites.TryGetValue(world.thumbnailPath, out var sprite))
            {
                sprite = LoadThumbnailSprite(world.thumbnailPath);
                thumbnailSprites.Add(world.thumbnailPath, sprite);
            }
            worldArt.sprite = sprite;
            worldArt.enabled = sprite != null;
            worldName.text = world.displayName;
            worldDescription.text = world.description;
            worldIndex.text = $"WORLD SELECT    /    {selectedWorld + 1:00}   OF   {environments.Count:00}";
        }

        private void CloseSettings()
        {
            settingsModal.SetActive(false);
            worldControls.SetActive(true);
        }

        private Sprite LoadThumbnailSprite(string path)
        {
            string name = System.IO.Path.GetFileNameWithoutExtension(path);
            var texture = Resources.Load<Texture2D>("EnvironmentPreviews/" + name);
            if (texture == null) return null;
            var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                new Vector2(0.5f, 0.5f));
            return sprite;
        }

        private void LaunchEnvironment(EnvironmentCardInfo env)
        {
            if (loadingEnvNameText != null) loadingEnvNameText.text = env.displayName;
            if (SceneNavigationManager.Instance != null)
            {
                SceneNavigationManager.Instance.LoadEnvironmentScene(env.sceneName);
            }
            else
            {
                UnityEngine.SceneManagement.SceneManager.LoadScene(env.sceneName);
            }
        }

        private void BuildSettingsModal()
        {
            settingsModal = CreateRect("SettingsModal", menuCanvas.transform,
                Vector2.zero, new Vector2(560, 620),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            var sImg = settingsModal.AddComponent<Image>();
            sImg.color = new Color(0.08f, 0.10f, 0.18f, 0.98f);

            CreateLabel(settingsModal.transform, "Title", "EXPLORATION & AUDIO SETTINGS", 24, FontStyle.Bold, TextWhite,
                new Vector2(0, 268), new Vector2(500, 38), TextAnchor.MiddleCenter);

            CreateLabel(settingsModal.transform, "Sub", "Select your preferred exploration control system:", 15, FontStyle.Normal, TextMuted,
                new Vector2(0, 232), new Vector2(500, 28), TextAnchor.MiddleCenter);

            int current = PlayerPrefs.GetInt("ControlScheme", 0);

            // Option A: Virtual Joystick
            var joyBtn = BuildButton(settingsModal.transform, "Virtual joystick",
                new Vector2(0, 178), new Vector2(480, 54), current == 0 ? AccentBlue : new Color(0.18f, 0.22f, 0.32f, 1f));
            joyBtn.GetComponent<Button>().onClick.AddListener(() =>
            {
                PlayerPrefs.SetInt("ControlScheme", 0);
                PlayerPrefs.Save();
                CloseSettings();
            });

            // Option B: Touch & Drag
            var dragBtn = BuildButton(settingsModal.transform, "Touch and drag",
                new Vector2(0, 114), new Vector2(480, 54), current == 1 ? AccentBlue : new Color(0.18f, 0.22f, 0.32f, 1f));
            dragBtn.GetComponent<Button>().onClick.AddListener(() =>
            {
                PlayerPrefs.SetInt("ControlScheme", 1);
                PlayerPrefs.Save();
                CloseSettings();
            });

            // Audio Settings section (Master, BGM, SFX, Mute)
            AudioSystem.AudioSettingsUIHelper.BuildAudioSection(
                settingsModal.transform,
                EnvironmentSystem.EnvironmentUI.GetDefaultFont(),
                55f,
                480f);

            // Close
            var closeBtn = BuildButton(settingsModal.transform, "✕ CLOSE",
                new Vector2(0, -255), new Vector2(220, 48), new Color(0.14f, 0.17f, 0.26f, 1f));
            closeBtn.GetComponent<Button>().onClick.AddListener(CloseSettings);

            settingsModal.SetActive(false);
        }

        private void BuildLoadingOverlay()
        {
            loadingOverlay = CreateFullscreenPanel("LoadingOverlay", menuCanvas.transform, BgDark);

            var center = CreateRect("Center", loadingOverlay.transform,
                Vector2.zero, new Vector2(700, 320),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));

            loadingEnvNameText = CreateLabel(center.transform, "EnvName", "Loading Environment...",
                34, FontStyle.Bold, TextWhite,
                new Vector2(0, 60), new Vector2(650, 50), TextAnchor.MiddleCenter);

            loadingStatusText = CreateLabel(center.transform, "Status", "Entering 3D World...",
                19, FontStyle.Normal, TextMuted,
                new Vector2(0, 10), new Vector2(650, 35), TextAnchor.MiddleCenter);

            var progressTrack = CreateRect("ProgressTrack", center.transform,
                new Vector2(0, -50), new Vector2(520, 16),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            var trackImg = progressTrack.AddComponent<Image>();
            trackImg.color = new Color(0.15f, 0.18f, 0.28f, 1f);

            var progressFill = CreateRect("Fill", progressTrack.transform,
                Vector2.zero, Vector2.zero,
                new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f));
            var fillImg = progressFill.AddComponent<Image>();
            fillImg.color = AccentCyan;

            loadingProgressBar = progressTrack.AddComponent<Slider>();
            loadingProgressBar.interactable = false;
            loadingProgressBar.direction = Slider.Direction.LeftToRight;
            loadingProgressBar.minValue = 0f;
            loadingProgressBar.maxValue = 1f;
            loadingProgressBar.value = 0f;
            loadingProgressBar.fillRect = progressFill.GetComponent<RectTransform>();

            loadingOverlay.SetActive(false);
        }

        private void ShowLoading()
        {
            if (loadingOverlay != null) loadingOverlay.SetActive(true);
            if (loadingProgressBar != null) loadingProgressBar.value = 0f;
        }

        private void UpdateLoading(float progress)
        {
            if (loadingProgressBar != null) loadingProgressBar.value = progress;
            if (loadingStatusText != null)
                loadingStatusText.text = $"Loading scene... {(int)(progress * 100)}%";
        }

        private void HideLoading()
        {
            if (loadingOverlay != null) loadingOverlay.SetActive(false);
        }

        // ── Helpers ──────────────────────────────────────────────────────────

        private GameObject CreateFullscreenPanel(string name, Transform parent, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var img = go.AddComponent<Image>();
            img.color = color;
            return go;
        }

        private GameObject BuildButton(Transform parent, string label, Vector2 anchoredPos, Vector2 size, Color color,
            Vector2? anchorMin = null, Vector2? anchorMax = null, Vector2? pivot = null)
        {
            var go = CreateRect(label, parent, anchoredPos, size,
                anchorMin ?? new Vector2(0.5f, 0.5f), anchorMax ?? new Vector2(0.5f, 0.5f), pivot ?? new Vector2(0.5f, 0.5f));

            var img = go.AddComponent<Image>();
            img.color = color;

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            var c = btn.colors;
            c.normalColor = Color.white;
            c.highlightedColor = new Color(1.15f, 1.15f, 1.15f);
            c.pressedColor = new Color(0.75f, 0.75f, 0.75f);
            btn.colors = c;

            CreateLabel(go.transform, "Label", label, 18, FontStyle.Bold, TextWhite,
                Vector2.zero, Vector2.zero, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));

            return go;
        }

        private Text CreateLabel(Transform parent, string name, string content, int fontSize, FontStyle style, Color color,
            Vector2 pos, Vector2 size, TextAnchor alignment = TextAnchor.MiddleCenter,
            Vector2? anchorMin = null, Vector2? anchorMax = null, Vector2? pivot = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = anchorMin ?? new Vector2(0.5f, 0.5f);
            rect.anchorMax = anchorMax ?? new Vector2(0.5f, 0.5f);
            rect.pivot = pivot ?? new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = pos;
            if (size != Vector2.zero) rect.sizeDelta = size;

            var text = go.AddComponent<Text>();
            text.font = EnvironmentSystem.EnvironmentUI.GetDefaultFont();
            text.text = content;
            text.fontSize = fontSize;
            text.fontStyle = style;
            text.color = color;
            text.alignment = alignment;
            text.raycastTarget = false;
            return text;
        }

        private static GameObject CreateRect(string name, Transform parent,
            Vector2 anchoredPos, Vector2 sizeDelta,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = anchoredPos;
            rect.sizeDelta = sizeDelta;
            return go;
        }
    }
}
