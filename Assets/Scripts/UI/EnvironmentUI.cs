using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace EnvironmentSystem
{
    /// <summary>
    /// Master UI manager for:
    /// 1. Startup Splash Screen
    /// 2. Environment Selection Menu (All 7 GLB models)
    /// 3. Environment Loading Screen (Async progress)
    /// 4. Exploration HUD (Joystick, touch-look, back button)
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public class EnvironmentUI : MonoBehaviour
    {
        public enum ScreenMode { Startup, Menu, Loading, Exploration }

        [Header("References")]
        [SerializeField] private EnvironmentManager environmentManager;
        [SerializeField] private Canvas mainCanvas;

        [Header("Existing Exploration Panels")]
        [SerializeField] private GameObject normalUIPanel;
        [SerializeField] private GameObject vrUIPanel;

        [Header("Configuration")]
        [SerializeField] private float startupDuration = 0.8f; // Fast, responsive startup
        [SerializeField] private string appTitle = "ARVR Explorer";
        [SerializeField] private string appSubtitle = "Mobile 6DoF Multi-Environment Explorer";

        // Screen roots
        private GameObject startupScreen;
        private GameObject menuScreen;
        private GameObject loadingScreen;
        private GameObject explorationBackButton;

        // Control scheme selector overlay (built into canvas root)
        private GameObject controlSchemeOverlay;

        // Loading widgets
        private Slider loadingProgressBar;
        private Text loadingStatusText;
        private Text loadingEnvNameText;

        // Menu widgets
        private Transform cardContainer;
        private ScrollRect menuScrollRect;

        // State
        private ScreenMode currentScreen = ScreenMode.Startup;
        public ScreenMode CurrentScreen => currentScreen;

        // Events
        public event System.Action OnReturnToMenu;

        // ──────────────────────────────────────────────────────────────────
        // Color Palette (Modern Dark VR Theme)
        // ──────────────────────────────────────────────────────────────────
        private static readonly Color BgDark = new Color(0.06f, 0.07f, 0.11f, 1f);
        private static readonly Color HeaderBg = new Color(0.09f, 0.11f, 0.17f, 0.95f);
        private static readonly Color CardBg = new Color(0.12f, 0.15f, 0.23f, 1f);
        private static readonly Color CardBgHighlight = new Color(0.16f, 0.20f, 0.30f, 1f);
        private static readonly Color AccentBlue = new Color(0.18f, 0.45f, 0.95f, 1f);
        private static readonly Color AccentBlueActive = new Color(0.12f, 0.35f, 0.85f, 1f);
        private static readonly Color AccentCyan = new Color(0.0f, 0.80f, 0.90f, 1f);
        private static readonly Color TextWhite = new Color(0.96f, 0.97f, 1.0f, 1f);
        private static readonly Color TextMuted = new Color(0.65f, 0.70f, 0.80f, 1f);
        private static readonly Color TextDim = new Color(0.45f, 0.50f, 0.60f, 1f);

        // Cached default font
        private static Font defaultFont;

        public static Font GetDefaultFont()
        {
            if (defaultFont != null) return defaultFont;

            try
            {
                defaultFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
            catch {}

            if (defaultFont == null)
            {
                try
                {
                    defaultFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
                }
                catch {}
            }

            if (defaultFont == null)
            {
                Font[] allFonts = Resources.FindObjectsOfTypeAll<Font>();
                if (allFonts != null && allFonts.Length > 0)
                {
                    defaultFont = allFonts[0];
                }
            }
            return defaultFont;
        }

        // ──────────────────────────────────────────────────────────────────
        // Lifecycle
        // ──────────────────────────────────────────────────────────────────

        private void Awake()
        {
            if (mainCanvas == null)
            {
                mainCanvas = FindAnyObjectByType<Canvas>();
            }

            if (mainCanvas != null)
            {
                mainCanvas.transform.localScale = Vector3.one;
            }

            if (environmentManager == null)
            {
                environmentManager = FindAnyObjectByType<EnvironmentManager>();
            }

            BuildAllScreens();
            PopulateMenuCards();
            SubscribeToEvents();
        }

        private void Start()
        {
            StartCoroutine(StartupFlow());
        }

        private void SubscribeToEvents()
        {
            if (environmentManager == null) return;

            environmentManager.OnEnvironmentLoadStarted += () => ShowScreen(ScreenMode.Loading);
            environmentManager.OnEnvironmentLoadProgress += UpdateLoadingProgress;
            environmentManager.OnEnvironmentLoaded += OnEnvironmentLoaded;
            environmentManager.OnEnvironmentUnloaded += () => ShowScreen(ScreenMode.Menu);
            environmentManager.OnEnvironmentLoadFailed += OnLoadFailed;
        }

        // ──────────────────────────────────────────────────────────────────
        // Screen Switching
        // ──────────────────────────────────────────────────────────────────

        public void ShowScreen(ScreenMode screen)
        {
            currentScreen = screen;

            if (startupScreen != null) startupScreen.SetActive(screen == ScreenMode.Startup);
            if (menuScreen != null)
            {
                menuScreen.SetActive(screen == ScreenMode.Menu);
                if (screen == ScreenMode.Menu)
                {
                    menuScreen.transform.SetAsLastSibling();
                    // Reset scroll to top
                    if (menuScrollRect != null) menuScrollRect.verticalNormalizedPosition = 1f;
                }
            }
            if (loadingScreen != null)
            {
                loadingScreen.SetActive(screen == ScreenMode.Loading);
                if (screen == ScreenMode.Loading) loadingScreen.transform.SetAsLastSibling();
            }

            // Normal exploration UI
            bool isExploring = (screen == ScreenMode.Exploration);
            if (vrUIPanel != null) vrUIPanel.SetActive(false); // Handled by XRModeManager
            if (explorationBackButton != null)
            {
                explorationBackButton.SetActive(isExploring);
                if (isExploring) explorationBackButton.transform.SetAsLastSibling();
            }

            // Control scheme HUD: show/hide based on screen
            if (controlSchemeOverlay != null)
                controlSchemeOverlay.SetActive(isExploring);

            // Activate control panels via ControlSchemeManager
            var schemeManager = MobileControls.ControlSchemeManager.Instance;
            if (schemeManager != null)
            {
                schemeManager.SetControlsVisible(isExploring);
            }
            else
            {
                // Fallback: use normalUIPanel directly
                if (normalUIPanel != null) normalUIPanel.SetActive(isExploring);
            }
        }

        private IEnumerator StartupFlow()
        {
            ShowScreen(ScreenMode.Startup);

            // Brief, reliable splash transition using unscaled realtime (immune to timeScale and input system)
            yield return new WaitForSecondsRealtime(startupDuration);

            // Transition to environment menu
            ShowScreen(ScreenMode.Menu);
        }

        // ──────────────────────────────────────────────────────────────────
        // Loading Updates
        // ──────────────────────────────────────────────────────────────────

        private void UpdateLoadingProgress(float progress)
        {
            if (loadingProgressBar != null)
                loadingProgressBar.value = progress;

            if (loadingStatusText != null)
            {
                if (progress < 0.25f)
                    loadingStatusText.text = "Clearing previous environment...";
                else if (progress < 0.55f)
                    loadingStatusText.text = "Instantiating 3D model...";
                else if (progress < 0.80f)
                    loadingStatusText.text = "Generating mesh colliders...";
                else if (progress < 0.95f)
                    loadingStatusText.text = "Configuring shaders & lighting...";
                else
                    loadingStatusText.text = "Ready to explore!";
            }
        }

        private void OnEnvironmentLoaded(EnvironmentProfile profile)
        {
            ShowScreen(ScreenMode.Exploration);
        }

        private void OnLoadFailed(string error)
        {
            Debug.LogError($"[EnvironmentUI] Load Failed: {error}");
            if (loadingStatusText != null)
                loadingStatusText.text = $"Error: {error}";

            StartCoroutine(ReturnToMenuAfterDelay(2.5f));
        }

        private IEnumerator ReturnToMenuAfterDelay(float delay)
        {
            yield return new WaitForSeconds(delay);
            ShowScreen(ScreenMode.Menu);
        }

        public void ReturnToMenu()
        {
            if (environmentManager != null)
            {
                environmentManager.UnloadCurrentEnvironment();
            }

            OnReturnToMenu?.Invoke();
            ShowScreen(ScreenMode.Menu);
        }

        // ──────────────────────────────────────────────────────────────────
        // Screen Builders
        // ──────────────────────────────────────────────────────────────────

        private void BuildAllScreens()
        {
            if (mainCanvas == null) return;

            BuildStartupScreen();
            BuildMenuScreen();
            BuildLoadingScreen();
            BuildExplorationBackButton();
            BuildControlSchemeSelector();
        }

        private void BuildStartupScreen()
        {
            startupScreen = CreateFullscreenPanel("StartupScreen", mainCanvas.transform, BgDark);

            // Tap anywhere on splash screen to instantly skip to menu
            var skipBtn = startupScreen.AddComponent<Button>();
            skipBtn.transition = Selectable.Transition.None;
            skipBtn.onClick.AddListener(() =>
            {
                StopAllCoroutines();
                ShowScreen(ScreenMode.Menu);
            });

            // Center container
            var center = CreateChildRect(startupScreen.transform, "Center",
                Vector2.zero, new Vector2(700, 360),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));

            // App title
            CreateTextLabel(center.transform, "Title", appTitle, 52, FontStyle.Bold, TextWhite,
                new Vector2(0, 70), new Vector2(650, 70), TextAnchor.MiddleCenter);

            // Subtitle
            CreateTextLabel(center.transform, "Subtitle", appSubtitle, 22, FontStyle.Normal, TextMuted,
                new Vector2(0, 10), new Vector2(650, 40), TextAnchor.MiddleCenter);

            // Loading label
            CreateTextLabel(center.transform, "LoadingLabel", "INITIALIZING 3D WORLDS...", 16, FontStyle.Bold, AccentCyan,
                new Vector2(0, -60), new Vector2(500, 30), TextAnchor.MiddleCenter);

            // Animated dots
            var dots = CreateTextLabel(center.transform, "Dots", "● ● ●", 24, FontStyle.Normal, AccentBlue,
                new Vector2(0, -95), new Vector2(200, 30), TextAnchor.MiddleCenter);
            dots.gameObject.AddComponent<LoadingDotsAnimator>();
        }

        private void BuildMenuScreen()
        {
            menuScreen = CreateFullscreenPanel("MenuScreen", mainCanvas.transform, BgDark);

            // Top Header Bar
            var header = CreateChildRect(menuScreen.transform, "HeaderBar",
                new Vector2(0, 0), new Vector2(0, 85),
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1f));
            var headerImg = header.AddComponent<Image>();
            headerImg.color = HeaderBg;

            CreateTextLabel(header.transform, "HeaderTitle", "SELECT 3D ENVIRONMENT", 28, FontStyle.Bold, TextWhite,
                new Vector2(30, -5), new Vector2(500, 40), TextAnchor.MiddleLeft,
                new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f));

            CreateTextLabel(header.transform, "HeaderSub", "Choose an environment to explore in 3D / 6DoF VR", 15, FontStyle.Normal, TextMuted,
                new Vector2(30, -32), new Vector2(600, 25), TextAnchor.MiddleLeft,
                new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f));

            // Scroll View Root
            var scrollViewGO = CreateChildRect(menuScreen.transform, "ScrollView",
                Vector2.zero, Vector2.zero,
                new Vector2(0, 0), new Vector2(1, 1), new Vector2(0.5f, 0.5f));
            var scrollRectTrans = scrollViewGO.GetComponent<RectTransform>();
            scrollRectTrans.offsetMin = new Vector2(24, 20);
            scrollRectTrans.offsetMax = new Vector2(-24, -95);

            menuScrollRect = scrollViewGO.AddComponent<ScrollRect>();
            menuScrollRect.horizontal = false;
            menuScrollRect.vertical = true;
            menuScrollRect.movementType = ScrollRect.MovementType.Clamped;
            menuScrollRect.scrollSensitivity = 35f;

            // Viewport with RectMask2D for robust, hardware-independent clipping
            var viewportGO = CreateChildRect(scrollViewGO.transform, "Viewport",
                Vector2.zero, Vector2.zero,
                new Vector2(0, 0), new Vector2(1, 1), new Vector2(0, 1));
            var viewportRect = viewportGO.GetComponent<RectTransform>();
            viewportRect.offsetMin = Vector2.zero;
            viewportRect.offsetMax = Vector2.zero;
            viewportGO.AddComponent<RectMask2D>(); // Clips children without stencil buffer issues!

            // Content Container
            var contentGO = CreateChildRect(viewportGO.transform, "Content",
                Vector2.zero, Vector2.zero,
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1f));
            var contentRect = contentGO.GetComponent<RectTransform>();
            contentRect.anchoredPosition = Vector2.zero;

            var vlg = contentGO.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 14;
            vlg.padding = new RectOffset(6, 6, 8, 20);
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;

            var csf = contentGO.AddComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            menuScrollRect.viewport = viewportRect;
            menuScrollRect.content = contentRect;
            cardContainer = contentGO.transform;
        }

        private void BuildLoadingScreen()
        {
            loadingScreen = CreateFullscreenPanel("LoadingScreen", mainCanvas.transform, BgDark);

            var center = CreateChildRect(loadingScreen.transform, "Center",
                Vector2.zero, new Vector2(700, 320),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));

            // Loading Title
            loadingEnvNameText = CreateTextLabel(center.transform, "EnvName", "Loading Environment...",
                34, FontStyle.Bold, TextWhite,
                new Vector2(0, 60), new Vector2(650, 50), TextAnchor.MiddleCenter);

            // Status message
            loadingStatusText = CreateTextLabel(center.transform, "Status", "Preparing 3D environment...",
                19, FontStyle.Normal, TextMuted,
                new Vector2(0, 10), new Vector2(650, 35), TextAnchor.MiddleCenter);

            // Progress Bar Track
            var progressTrack = CreateChildRect(center.transform, "ProgressTrack",
                new Vector2(0, -50), new Vector2(520, 16),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            var trackImg = progressTrack.AddComponent<Image>();
            trackImg.color = new Color(0.15f, 0.18f, 0.28f, 1f);

            // Progress Bar Fill
            var progressFill = CreateChildRect(progressTrack.transform, "Fill",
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

            // Dots
            var dots = CreateTextLabel(center.transform, "Dots", "● ● ●", 20, FontStyle.Normal, AccentBlue,
                new Vector2(0, -95), new Vector2(200, 25), TextAnchor.MiddleCenter);
            dots.gameObject.AddComponent<LoadingDotsAnimator>();
        }

        private void BuildExplorationBackButton()
        {
            // Dedicated Home button during exploration to exit environment back to menu
            explorationBackButton = new GameObject("HomeMenuButton");
            explorationBackButton.transform.SetParent(mainCanvas.transform, false);

            var rect = explorationBackButton.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0, 1);
            rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(30, -25);
            rect.sizeDelta = new Vector2(170, 60);

            var img = explorationBackButton.AddComponent<Image>();
            img.color = new Color(0.12f, 0.15f, 0.24f, 0.95f);

            var btn = explorationBackButton.AddComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.normalColor = new Color(0.12f, 0.15f, 0.24f, 0.95f);
            colors.highlightedColor = new Color(0.22f, 0.28f, 0.42f, 1f);
            colors.pressedColor = AccentBlue;
            btn.colors = colors;
            btn.onClick.AddListener(ReturnToMenu);

            CreateTextLabel(explorationBackButton.transform, "HomeBtnText", "🏠 HOME",
                22, FontStyle.Bold, TextWhite,
                Vector2.zero, Vector2.zero, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));

            explorationBackButton.SetActive(false);
        }

        /// <summary>
        /// Builds the ⚙ Controls button and floating scheme-selector panel.
        /// The panel contains two buttons: "🕹 Joystick" and "👆 Touch & Drag".
        /// The ControlSchemeManager wires into this via its schemeSelectorPanel reference.
        /// </summary>
        private void BuildControlSchemeSelector()
        {
            // Wrapper that holds both the cog button and the dropdown panel
            controlSchemeOverlay = new GameObject("ControlSchemeOverlay");
            controlSchemeOverlay.transform.SetParent(mainCanvas.transform, false);
            var overlayRect = controlSchemeOverlay.AddComponent<RectTransform>();
            overlayRect.anchorMin = new Vector2(1, 1);
            overlayRect.anchorMax = new Vector2(1, 1);
            overlayRect.pivot = new Vector2(1, 1);
            overlayRect.anchoredPosition = new Vector2(-30, -25);
            overlayRect.sizeDelta = new Vector2(210, 190);
            controlSchemeOverlay.SetActive(false);

            // ── Cog / Controls button ─────────────────────────────────────────
            var cogBtnGO = new GameObject("ControlsCogBtn");
            cogBtnGO.transform.SetParent(controlSchemeOverlay.transform, false);
            var cogRect = cogBtnGO.AddComponent<RectTransform>();
            cogRect.anchorMin = new Vector2(0, 1);
            cogRect.anchorMax = new Vector2(1, 1);
            cogRect.pivot = new Vector2(0.5f, 1f);
            cogRect.anchoredPosition = Vector2.zero;
            cogRect.sizeDelta = new Vector2(0, 60);

            var cogImg = cogBtnGO.AddComponent<Image>();
            cogImg.color = new Color(0.12f, 0.15f, 0.24f, 0.95f);

            var cogBtn = cogBtnGO.AddComponent<Button>();
            cogBtn.targetGraphic = cogImg;
            var cogColors = cogBtn.colors;
            cogColors.normalColor = new Color(0.12f, 0.15f, 0.24f, 0.95f);
            cogColors.highlightedColor = new Color(0.22f, 0.28f, 0.42f, 1f);
            cogColors.pressedColor = AccentBlue;
            cogBtn.colors = cogColors;

            CreateTextLabel(cogBtnGO.transform, "CogLabel", "⚙ Controls",
                20, FontStyle.Bold, TextWhite,
                Vector2.zero, Vector2.zero, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));

            // ── Scheme selector dropdown panel ────────────────────────────────
            var selectorPanel = new GameObject("SchemeSelectorPanel");
            selectorPanel.transform.SetParent(controlSchemeOverlay.transform, false);
            var selRect = selectorPanel.AddComponent<RectTransform>();
            selRect.anchorMin = new Vector2(0, 1);
            selRect.anchorMax = new Vector2(1, 1);
            selRect.pivot = new Vector2(0.5f, 1f);
            selRect.anchoredPosition = new Vector2(0, -66);
            selRect.sizeDelta = new Vector2(0, 120);

            var selImg = selectorPanel.AddComponent<Image>();
            selImg.color = new Color(0.08f, 0.10f, 0.18f, 0.97f);
            selectorPanel.SetActive(false);

            // Add VLG for the two scheme buttons
            var vlg = selectorPanel.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 8;
            vlg.padding = new RectOffset(8, 8, 8, 8);
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;

            // Joystick button
            CreateSchemeButton(selectorPanel.transform, "🕹 Joystick", () =>
            {
                var sm = MobileControls.ControlSchemeManager.Instance;
                if (sm != null) sm.SelectJoystick();
                else selectorPanel.SetActive(false);
            });

            // Touch & Drag button
            CreateSchemeButton(selectorPanel.transform, "👆 Touch & Drag", () =>
            {
                var sm = MobileControls.ControlSchemeManager.Instance;
                if (sm != null) sm.SelectTouchDrag();
                else selectorPanel.SetActive(false);
            });

            // Wire cog button to toggle selector panel
            cogBtn.onClick.AddListener(() => selectorPanel.SetActive(!selectorPanel.activeSelf));

            // Hand the selector panel reference to the ControlSchemeManager at runtime
            var schemeManager = MobileControls.ControlSchemeManager.Instance;
            if (schemeManager != null)
            {
                // Use reflection-free approach: set via public property if CSM exposes one,
                // or simply use the lambda-based wiring above (no reference needed).
                // The ControlSchemeManager's HideSchemeSelectorPanel() internally manages visibility.
            }
        }

        private void CreateSchemeButton(Transform parent, string label, System.Action onClick)
        {
            var go = new GameObject($"SchemeBtn_{label}");
            go.transform.SetParent(parent, false);

            var le = go.AddComponent<LayoutElement>();
            le.preferredHeight = 48;
            le.flexibleWidth = 1;

            var img = go.AddComponent<Image>();
            img.color = new Color(0.18f, 0.22f, 0.34f, 1f);

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            var c = btn.colors;
            c.normalColor = new Color(0.18f, 0.22f, 0.34f, 1f);
            c.highlightedColor = AccentBlue;
            c.pressedColor = AccentBlueActive;
            btn.colors = c;
            btn.onClick.AddListener(() => onClick?.Invoke());

            CreateTextLabel(go.transform, "Label", label,
                18, FontStyle.Bold, TextWhite,
                Vector2.zero, Vector2.zero, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
        }

        // ──────────────────────────────────────────────────────────────────
        // Environment Card Generation
        // ──────────────────────────────────────────────────────────────────

        public void PopulateMenuCards()
        {
            if (environmentManager == null || cardContainer == null) return;

            // Clear old cards
            for (int i = cardContainer.childCount - 1; i >= 0; i--)
            {
                Destroy(cardContainer.GetChild(i).gameObject);
            }

            var envList = environmentManager.Environments;
            int validCount = 0;

            for (int i = 0; i < envList.Count; i++)
            {
                var profile = envList[i];
                if (profile == null) continue;

                try
                {
                    CreateCard(profile, i);
                    validCount++;
                }
                catch (System.Exception e)
                {
                    Debug.LogError($"[EnvironmentUI] Error creating card for '{profile.displayName}': {e.Message}");
                }
            }

            if (validCount == 0)
            {
                CreateTextLabel(cardContainer, "EmptyLabel",
                    "No 3D environments found.\nPlease check Assets/ folder.",
                    22, FontStyle.Normal, TextMuted,
                    Vector2.zero, new Vector2(600, 80), TextAnchor.MiddleCenter);
            }

            Debug.Log($"[EnvironmentUI] Built {validCount} environment selection cards.");
        }

        private void CreateCard(EnvironmentProfile profile, int index)
        {
            var card = new GameObject($"Card_{index}_{profile.displayName}");
            card.transform.SetParent(cardContainer, false);

            var cardRect = card.AddComponent<RectTransform>();
            cardRect.sizeDelta = new Vector2(0, 140);

            var layout = card.AddComponent<LayoutElement>();
            layout.preferredHeight = 140;
            layout.flexibleWidth = 1;

            var cardImg = card.AddComponent<Image>();
            cardImg.color = CardBg;

            // Make whole card clickable
            var cardBtn = card.AddComponent<Button>();
            cardBtn.targetGraphic = cardImg;
            var cardColors = cardBtn.colors;
            cardColors.normalColor = CardBg;
            cardColors.highlightedColor = CardBgHighlight;
            cardColors.pressedColor = new Color(0.14f, 0.18f, 0.28f, 1f);
            cardBtn.colors = cardColors;

            int targetIndex = index;
            cardBtn.onClick.AddListener(() => LaunchEnvironment(targetIndex));

            // Horizontal layout inside card
            var hlg = card.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 18;
            hlg.padding = new RectOffset(16, 16, 14, 14);
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = true;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childAlignment = TextAnchor.MiddleLeft;

            // ── Left: Thumbnail / Icon Box ──────────────────────────────
            var thumbGO = new GameObject("Thumbnail");
            thumbGO.transform.SetParent(card.transform, false);
            var thumbLayout = thumbGO.AddComponent<LayoutElement>();
            thumbLayout.preferredWidth = 110;
            thumbLayout.preferredHeight = 110;
            thumbLayout.flexibleWidth = 0;

            var thumbImg = thumbGO.AddComponent<Image>();
            if (profile.thumbnail != null)
            {
                thumbImg.sprite = Sprite.Create(profile.thumbnail,
                    new Rect(0, 0, profile.thumbnail.width, profile.thumbnail.height),
                    new Vector2(0.5f, 0.5f));
                thumbImg.color = Color.white;
            }
            else
            {
                // Distinct thematic color per model
                Color iconColor = GetEnvironmentThemeColor(profile.displayName);
                thumbImg.color = iconColor;

                // First letter
                string initial = string.IsNullOrEmpty(profile.displayName) ? "?" : profile.displayName.Substring(0, 1).ToUpper();
                CreateTextLabel(thumbGO.transform, "Letter", initial, 46, FontStyle.Bold, TextWhite,
                    Vector2.zero, Vector2.zero, TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
            }

            // ── Middle: Info Box ─────────────────────────────────────────
            var infoGO = new GameObject("Info");
            infoGO.transform.SetParent(card.transform, false);
            var infoLayout = infoGO.AddComponent<LayoutElement>();
            infoLayout.flexibleWidth = 1;

            var vlg = infoGO.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 6;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childAlignment = TextAnchor.MiddleLeft;

            // Title
            CreateTextLabel(infoGO.transform, "Title", profile.displayName, 24, FontStyle.Bold, TextWhite,
                Vector2.zero, new Vector2(0, 30), TextAnchor.MiddleLeft);

            // Description
            string desc = string.IsNullOrEmpty(profile.description) ? "Explore this 3D environment." : profile.description;
            CreateTextLabel(infoGO.transform, "Desc", desc, 14, FontStyle.Normal, TextMuted,
                Vector2.zero, new Vector2(0, 22), TextAnchor.MiddleLeft);

            // Badges
            string badges = "";
            if (profile.hasWater) badges += "💧 Water  ";
            if (profile.hasVegetation) badges += "🌿 Wind  ";
            badges += "☀ 6-Min Day/Night  |  6DoF VR";

            CreateTextLabel(infoGO.transform, "Badges", badges, 13, FontStyle.Normal, AccentCyan,
                Vector2.zero, new Vector2(0, 20), TextAnchor.MiddleLeft);

            // ── Right: Explore Button ────────────────────────────────────
            var btnGO = new GameObject("ExploreBtn");
            btnGO.transform.SetParent(card.transform, false);
            var btnLayout = btnGO.AddComponent<LayoutElement>();
            btnLayout.preferredWidth = 110;
            btnLayout.preferredHeight = 52;
            btnLayout.flexibleWidth = 0;

            var btnImg = btnGO.AddComponent<Image>();
            btnImg.color = AccentBlue;

            var btn = btnGO.AddComponent<Button>();
            btn.targetGraphic = btnImg;
            var btnCol = btn.colors;
            btnCol.normalColor = AccentBlue;
            btnCol.highlightedColor = new Color(0.28f, 0.55f, 1.0f, 1f);
            btnCol.pressedColor = AccentBlueActive;
            btn.colors = btnCol;
            btn.onClick.AddListener(() => LaunchEnvironment(targetIndex));

            CreateTextLabel(btnGO.transform, "BtnText", "EXPLORE", 16, FontStyle.Bold, TextWhite,
                Vector2.zero, Vector2.zero, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
        }

        private void LaunchEnvironment(int index)
        {
            if (environmentManager == null || environmentManager.IsLoading) return;

            var profile = environmentManager.Environments[index];
            if (loadingEnvNameText != null && profile != null)
                loadingEnvNameText.text = profile.displayName;
            if (loadingProgressBar != null)
                loadingProgressBar.value = 0f;

            environmentManager.LoadEnvironment(index);
        }

        private Color GetEnvironmentThemeColor(string name)
        {
            string lower = name.ToLowerInvariant();
            if (lower.Contains("city") && !lower.Contains("modular")) return new Color(0.18f, 0.38f, 0.65f, 1f);
            if (lower.Contains("modular")) return new Color(0.35f, 0.25f, 0.55f, 1f);
            if (lower.Contains("fortress")) return new Color(0.55f, 0.35f, 0.20f, 1f);
            if (lower.Contains("castle") || lower.Contains("momoyama")) return new Color(0.65f, 0.25f, 0.25f, 1f);
            if (lower.Contains("highway") || lower.Contains("york")) return new Color(0.25f, 0.45f, 0.50f, 1f);
            if (lower.Contains("racing") || lower.Contains("track")) return new Color(0.70f, 0.35f, 0.15f, 1f);
            if (lower.Contains("rome") || lower.Contains("river")) return new Color(0.15f, 0.50f, 0.55f, 1f);
            return new Color(0.25f, 0.35f, 0.50f, 1f);
        }

        // ──────────────────────────────────────────────────────────────────
        // Low-Level UI Helpers
        // ──────────────────────────────────────────────────────────────────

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

        private GameObject CreateChildRect(Transform parent, string name,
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

        private Text CreateTextLabel(Transform parent, string name, string textContent,
            int fontSize, FontStyle style, Color color,
            Vector2 pos, Vector2 size, TextAnchor alignment,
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
            text.font = GetDefaultFont();
            text.text = textContent;
            text.fontSize = fontSize;
            text.fontStyle = style;
            text.color = color;
            text.alignment = alignment;
            text.raycastTarget = false;

            return text;
        }
    }

    /// <summary>
    /// Subtle pulsing dots animator.
    /// </summary>
    public class LoadingDotsAnimator : MonoBehaviour
    {
        private Text text;
        private float timer = 0f;
        private int index = 0;
        private static readonly string[] Frames = { "●", "● ●", "● ● ●", "● ● ● ●" };

        private void Awake()
        {
            text = GetComponent<Text>();
        }

        private void Update()
        {
            if (text == null) return;
            timer += Time.unscaledDeltaTime;
            if (timer >= 0.35f)
            {
                timer = 0f;
                index = (index + 1) % Frames.Length;
                text.text = Frames[index];
            }
        }
    }
}
