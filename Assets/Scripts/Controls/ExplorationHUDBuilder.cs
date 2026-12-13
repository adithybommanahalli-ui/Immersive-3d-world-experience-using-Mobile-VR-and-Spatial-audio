using UnityEngine;
using UnityEngine.UI;


namespace MobileControls
{
    /// <summary>
    /// Master runtime builder for the mobile Exploration HUD.
    /// Builds:
    /// 1. Virtual Joystick HUD (Joystick + Sprint + Jump + right-side 360 look)
    /// 2. Touch & Drag HUD (Left-side touch movement pad + right-side drag camera look)
    /// 3. Top Navigation Bar: 🏠 HOME button, 🥽 VR Mode button, ⚙ Controls Settings button
    /// 4. Settings overlay with instant scheme switching and sensitivity adjustment.
    ///
    /// Built for 1920×1080 reference resolution, ensuring crisp, large, responsive touch targets on all mobile screens.
    /// </summary>
    [DefaultExecutionOrder(-30)]
    public class ExplorationHUDBuilder : MonoBehaviour
    {
        [Header("References (auto-found if null)")]
        [SerializeField] private Canvas targetCanvas;
        [SerializeField] private PlayerExplorationController playerController;
        [SerializeField] private TouchLookController touchLookController;
        [SerializeField] private TouchDragController touchDragController;
        [SerializeField] private ControlSchemeManager schemeManager;

        // ── Colors: high-visibility modern exploration theme ─────────────────
        private static readonly Color HeaderBtnBg   = new Color(0.10f, 0.13f, 0.22f, 0.95f);
        private static readonly Color BtnBlue       = new Color(0.18f, 0.45f, 0.95f, 1.0f);
        private static readonly Color BtnGreen      = new Color(0.08f, 0.38f, 0.36f, 0.95f);
        private static readonly Color BtnOrange     = new Color(0.10f, 0.13f, 0.22f, 0.95f);
        private static readonly Color VrButtonBackground     = new Color(0.08f, 0.38f, 0.36f, 1.0f);
        private static readonly Color JoystickBg    = new Color(0.05f, 0.10f, 0.11f, 0.65f);
        private static readonly Color JoystickKnob  = new Color(0.96f, 0.77f, 0.42f, 0.90f);
        private static readonly Color TextWhite     = new Color(0.96f, 0.98f, 1.0f, 1.0f);

        // ── Sizing constants (1920×1080 space) ──────────────────────────────
        private const float JOY_SIZE    = 270f;
        private const float KNOB_SIZE   = 120f;
        private const float SPRINT_W    = 220f;
        private const float SPRINT_H    = 80f;
        private const float JUMP_W      = 180f;
        private const float JUMP_H      = 100f;
        private const float MARGIN      = 32f;
        private const int   FONT_BTN    = 26;
        private const int   FONT_TOP    = 22;

        // Built HUD GameObjects
        [HideInInspector] public GameObject joystickPanel;
        [HideInInspector] public GameObject touchDragPanel;
        [HideInInspector] public GameObject topBarPanel;
        [HideInInspector] public GameObject settingsPanel;

        private bool built = false;

        private void Start()
        {
            FindReferences();
            if (!built) BuildHUD();
        }

        private void FindReferences()
        {
            if (targetCanvas == null)
                targetCanvas = FindAnyObjectByType<Canvas>();

            if (playerController == null)
                playerController = FindAnyObjectByType<PlayerExplorationController>();

            if (touchLookController == null)
                touchLookController = FindAnyObjectByType<TouchLookController>();

            if (touchDragController == null)
                touchDragController = FindAnyObjectByType<TouchDragController>();

            if (schemeManager == null)
                schemeManager = FindAnyObjectByType<ControlSchemeManager>();
        }

        public void BuildHUD()
        {
            if (targetCanvas == null)
            {
                Debug.LogWarning("[ExplorationHUDBuilder] No Canvas found!");
                return;
            }

            joystickPanel  = BuildJoystickPanel();
            touchDragPanel = BuildTouchDragPanel();
            topBarPanel    = BuildTopBar();
            settingsPanel  = BuildSettingsModal();

            if (schemeManager != null)
            {
                schemeManager.InjectPanels(joystickPanel, touchDragPanel, touchLookController, touchDragController, playerController);
                schemeManager.RegisterSelectorPanel(settingsPanel);
                // In a dedicated environment scene, controls are visible immediately
                schemeManager.SetControlsVisible(true);
            }

            built = true;
            Debug.Log("[ExplorationHUDBuilder] Complete Exploration HUD constructed.");
        }

        // ── Joystick Panel ───────────────────────────────────────────────────

        private GameObject BuildJoystickPanel()
        {
            var panel = CreateRect("JoystickHUDPanel", targetCanvas.transform,
                Vector2.zero, Vector2.zero, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
            var panelImg = panel.AddComponent<Image>();
            panelImg.color = new Color(0, 0, 0, 0);
            panelImg.raycastTarget = false;

            // 1. Right-side camera look drag area (added first so buttons sit on top)
            var lookArea = CreateRect("LookDragArea_Joystick", panel.transform,
                Vector2.zero, Vector2.zero,
                new Vector2(0.40f, 0), new Vector2(1f, 1f), new Vector2(0, 0));
            var lookRect = lookArea.GetComponent<RectTransform>();
            lookRect.offsetMin = Vector2.zero;
            lookRect.offsetMax = Vector2.zero;
            var lookImg = lookArea.AddComponent<Image>();
            lookImg.color = new Color(0, 0, 0, 0);
            lookImg.raycastTarget = true;

            if (touchLookController == null && playerController != null)
            {
                var tlc = lookArea.AddComponent<TouchLookController>();
                var cam = playerController.GetComponentInChildren<Camera>();
                tlc.Initialize(playerController.transform, cam != null ? cam.transform : null);
                touchLookController = tlc;
            }

            // 2. Virtual Joystick (Bottom-Left)
            var joyContainer = CreateRect("JoystickContainer", panel.transform,
                new Vector2(MARGIN + JOY_SIZE * 0.5f, MARGIN + JOY_SIZE * 0.5f),
                new Vector2(JOY_SIZE, JOY_SIZE),
                new Vector2(0, 0), new Vector2(0, 0), new Vector2(0.5f, 0.5f));
            var jcImg = joyContainer.AddComponent<Image>();
            jcImg.color = JoystickBg;

            var knobGO = CreateRect("JoystickKnob", joyContainer.transform,
                Vector2.zero, new Vector2(KNOB_SIZE, KNOB_SIZE),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            var knobImg = knobGO.AddComponent<Image>();
            knobImg.color = JoystickKnob;

            var vj = joyContainer.AddComponent<VirtualJoystick>();
            vj.Initialize(joyContainer.GetComponent<RectTransform>(), knobGO.GetComponent<RectTransform>());
            if (playerController != null) playerController.SetJoystick(vj);

            // 3. Jump Button (Bottom-Right, anchored to bottom-right corner)
            var jumpBtn = BuildActionButton(panel.transform, "JUMP",
                new Vector2(-128f, 96f), new Vector2(192f, 96f), BtnGreen,
                new Vector2(1, 0), new Vector2(1, 0), new Vector2(0.5f, 0.5f));
            if (playerController != null)
            {
                var btn = jumpBtn.GetComponent<Button>();
                btn.onClick.AddListener(playerController.OnJump);
            }

            // 4. Sprint Button (Bottom-Right, above Jump button)
            var sprintBtn = BuildActionButton(panel.transform, "SPRINT",
                new Vector2(-128f, 208f), new Vector2(192f, 96f), BtnOrange,
                new Vector2(1, 0), new Vector2(1, 0), new Vector2(0.5f, 0.5f));
            if (playerController != null)
            {
                var sprintLabel = sprintBtn.GetComponentInChildren<Text>();
                sprintBtn.GetComponent<Button>().onClick.AddListener(() =>
                {
                    playerController.ToggleSprint();
                    sprintLabel.text = playerController.IsSprintToggled ? "SPRINT ON" : "SPRINT";
                });
            }

            return panel;
        }

        // ── Touch & Drag Panel (3D Model Viewing Interaction) ────────────────

        private GameObject BuildTouchDragPanel()
        {
            var panel = CreateRect("TouchDragHUDPanel", targetCanvas.transform,
                Vector2.zero, Vector2.zero, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
            var panelImg = panel.AddComponent<Image>();
            panelImg.color = new Color(0, 0, 0, 0);
            panelImg.raycastTarget = false;

            panel.SetActive(false);

            // Full-screen touch gesture area for 3D model viewing
            var gestureArea = CreateRect("ModelView_GestureArea", panel.transform,
                Vector2.zero, Vector2.zero,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
            var gestureRect = gestureArea.GetComponent<RectTransform>();
            gestureRect.offsetMin = Vector2.zero;
            gestureRect.offsetMax = Vector2.zero;
            var gImg = gestureArea.AddComponent<Image>();
            gImg.color = new Color(0, 0, 0, 0);
            gImg.raycastTarget = false;

            var tdc = gestureArea.AddComponent<TouchDragController>();
            if (playerController != null)
            {
                var cam = playerController.GetComponentInChildren<Camera>();
                tdc.Initialize(playerController.transform, cam != null ? cam.transform : null);
            }
            touchDragController = tdc;

            // Elegant hint pill at top-center explaining the model-viewing interaction
            var hintPill = CreateRect("ViewingModeHint", panel.transform,
                new Vector2(0, -95), new Vector2(580, 44),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f));
            var hpImg = hintPill.AddComponent<Image>();
            hpImg.color = new Color(0.06f, 0.08f, 0.14f, 0.75f);

            hpImg.raycastTarget = false;

            CreateLabel(hintPill.transform, "HintLabel",
                "Drag to orbit / Two fingers to pan / Pinch to zoom",
                17, FontStyle.Normal, new Color(0.85f, 0.92f, 1.0f, 0.90f),
                Vector2.zero, new Vector2(560, 40));

            return panel;
        }

        // ── Top Bar: Home, VR, Settings ──────────────────────────────────────

        private GameObject BuildTopBar()
        {
            var topBar = CreateRect("TopBarHUD", targetCanvas.transform,
                Vector2.zero, new Vector2(0, 80),
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1f));
            var topImg = topBar.AddComponent<Image>();
            topImg.color = new Color(0, 0, 0, 0);
            topImg.raycastTarget = false;

            // 🏠 HOME Button (top-left)
            var homeBtnGO = BuildActionButton(topBar.transform, "WORLDS",
                new Vector2(112, -130), new Vector2(160, 64), HeaderBtnBg,
                new Vector2(0, 1), new Vector2(0, 1), new Vector2(0.5f, 0.5f));
            var homeBtn = homeBtnGO.GetComponent<Button>();
            homeBtn.onClick.AddListener(() =>
            {
                if (Core.SceneNavigationManager.Instance != null)
                    Core.SceneNavigationManager.Instance.ReturnToMainMenu();
                else
                    UnityEngine.SceneManagement.SceneManager.LoadScene("MainMenu");
            });

            // 🥽 VR MODE Button (top-right)
            var vrBtnGO = BuildActionButton(topBar.transform, "VR MODE",
                new Vector2(-112, -64), new Vector2(160, 64), VrButtonBackground,
                new Vector2(1, 1), new Vector2(1, 1), new Vector2(0.5f, 0.5f));
            var vrBtn = vrBtnGO.GetComponent<Button>();
            vrBtn.onClick.AddListener(() =>
            {
                var xr = FindAnyObjectByType<Core.XRModeManager>();
                if (xr != null) xr.EnterVRMode();
            });

            // ⚙ Controls Button (top-right, adjacent to VR)
            var cogBtnGO = BuildActionButton(topBar.transform, "CONTROLS",
                new Vector2(112, -202), new Vector2(160, 64), HeaderBtnBg,
                new Vector2(0, 1), new Vector2(0, 1), new Vector2(0.5f, 0.5f));
            var cogBtn = cogBtnGO.GetComponent<Button>();
            cogBtn.onClick.AddListener(() =>
            {
                if (settingsPanel != null)
                    settingsPanel.SetActive(!settingsPanel.activeSelf);
            });

            var menu = BuildActionButton(topBar.transform, "MENU", new Vector2(112, -56),
                new Vector2(160, 64), HeaderBtnBg, Vector2.up, Vector2.up, new Vector2(.5f, .5f));
            homeBtnGO.SetActive(false);
            cogBtnGO.SetActive(false);
            var menuLabel = menu.GetComponentInChildren<Text>();
            menu.GetComponent<Button>().onClick.AddListener(() =>
            {
                bool open = !homeBtnGO.activeSelf;
                homeBtnGO.SetActive(open);
                cogBtnGO.SetActive(open);
                menuLabel.text = open ? "CLOSE" : "MENU";
            });
            return topBar;
        }

        // ── Settings Modal ───────────────────────────────────────────────────

        private GameObject BuildSettingsModal()
        {
            var modal = CreateRect("ControlsSettingsModal", targetCanvas.transform,
                Vector2.zero, new Vector2(520, 590),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            var mImg = modal.AddComponent<Image>();
            mImg.color = new Color(0.08f, 0.10f, 0.18f, 0.98f);

            // Title
            var title = CreateLabel(modal.transform, "Title", "SETTINGS", 24, FontStyle.Bold, TextWhite,
                new Vector2(0, 254), new Vector2(460, 38));

            // Subtitle
            var sub = CreateLabel(modal.transform, "Sub", "Choose your preferred mobile exploration controls", 15, FontStyle.Normal, new Color(0.7f, 0.75f, 0.85f),
                new Vector2(0, 218), new Vector2(460, 28));

            // Option 1: Virtual Joystick
            var joyOpt = BuildActionButton(modal.transform, "Virtual Joystick Controls",
                new Vector2(0, 166), new Vector2(440, 50), BtnBlue,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            joyOpt.GetComponent<Button>().onClick.AddListener(() =>
            {
                if (schemeManager != null) schemeManager.SelectJoystick();
                modal.SetActive(false);
            });

            // Option 2: Touch & Drag (3D Model Viewing)
            var dragOpt = BuildActionButton(modal.transform, "Touch & Drag (3D Model View)",
                new Vector2(0, 106), new Vector2(440, 50), new Color(0.20f, 0.25f, 0.38f, 1f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            dragOpt.GetComponent<Button>().onClick.AddListener(() =>
            {
                if (schemeManager != null) schemeManager.SelectTouchDrag();
                modal.SetActive(false);
            });

            // Audio Settings section (Master, BGM, SFX, Mute)
            AudioSystem.AudioSettingsUIHelper.BuildAudioSection(
                modal.transform,
                EnvironmentSystem.EnvironmentUI.GetDefaultFont(),
                48f,
                440f);

            // Close button
            var closeBtn = BuildActionButton(modal.transform, "CLOSE",
                new Vector2(0, -242), new Vector2(200, 46), new Color(0.15f, 0.18f, 0.28f, 1f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            closeBtn.GetComponent<Button>().onClick.AddListener(() => modal.SetActive(false));

            modal.SetActive(false);
            return modal;
        }

        // ── Helpers ──────────────────────────────────────────────────────────

        public void ShowTrackingOptions(System.Action<bool> enter, System.Action cancel)
        {
            var center = Vector2.one * .5f;
            var overlay = CreateRect("VR Selection", targetCanvas.transform, Vector2.zero,
                Vector2.zero, Vector2.zero, Vector2.one, center);
            overlay.AddComponent<Image>().color = new Color(.01f, .025f, .06f, .78f);
            var card = CreateRect("Tracking", overlay.transform, Vector2.zero,
                new Vector2(620, 370), center, center, center);
            card.AddComponent<Image>().color = new Color(.055f, .085f, .15f);
            CreateLabel(card.transform, "Title", "VR TRACKING", 30, FontStyle.Bold, TextWhite,
                new Vector2(0, 131), new Vector2(530, 48));
            void Option(string label, float y, Color tint, System.Action action)
            {
                var button = BuildActionButton(card.transform, label, new Vector2(0, y),
                    new Vector2(536, 72), tint, center, center, center);
                button.GetComponentInChildren<Text>().fontSize = 23;
                button.GetComponent<Button>().onClick.AddListener(() =>
                {
                    overlay.SetActive(false);
                    Destroy(overlay);
                    action();
                });
            }
            Option("3DoF   /   Look around", 52, BtnBlue, () => enter(false));
            Option("6DoF   /   Look and move", -32, new Color(.045f,.39f,.39f), () => enter(true));
            Option("CANCEL", -120, new Color(.14f,.19f,.28f), cancel);
        }

        private GameObject BuildActionButton(Transform parent, string label, Vector2 anchoredPos, Vector2 size, Color color,
            Vector2? anchorMin = null, Vector2? anchorMax = null, Vector2? pivot = null)
        {
            var go = CreateRect(label, parent, anchoredPos, size,
                anchorMin ?? new Vector2(0, 1), anchorMax ?? new Vector2(0, 1), pivot ?? new Vector2(0.5f, 0.5f));

            var img = go.AddComponent<Image>();
            img.color = color;

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            var c = btn.colors;
            c.normalColor = Color.white;
            c.highlightedColor = new Color(1.15f, 1.15f, 1.15f);
            c.pressedColor = color * 0.70f;
            btn.colors = c;

            var textGO = new GameObject("Label");
            textGO.transform.SetParent(go.transform, false);
            var textRect = textGO.AddComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;

            var text = textGO.AddComponent<Text>();
            text.font = EnvironmentSystem.EnvironmentUI.GetDefaultFont();
            text.text = label;
            text.fontSize = FONT_BTN;
            text.fontStyle = FontStyle.Bold;
            text.color = TextWhite;
            text.alignment = TextAnchor.MiddleCenter;
            text.raycastTarget = false;

            return go;
        }

        private GameObject CreateLabel(Transform parent, string name, string content, int fontSize, FontStyle style, Color color,
            Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;

            var text = go.AddComponent<Text>();
            text.font = EnvironmentSystem.EnvironmentUI.GetDefaultFont();
            text.text = content;
            text.fontSize = fontSize;
            text.fontStyle = style;
            text.color = color;
            text.alignment = TextAnchor.MiddleCenter;
            text.raycastTarget = false;
            return go;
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
