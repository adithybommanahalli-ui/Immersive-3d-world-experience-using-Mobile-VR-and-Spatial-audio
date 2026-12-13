using UnityEngine;

namespace MobileControls
{
    /// <summary>
    /// Control scheme options for the player exploration mode.
    /// Joystick: virtual on-screen joystick + right-side drag look.
    /// TouchDrag: tap-and-drag anywhere on right half for camera look, left half for movement.
    /// </summary>
    public enum ControlScheme
    {
        Joystick = 0,
        TouchDrag = 1
    }

    /// <summary>
    /// Manages the active control scheme for exploration mode.
    /// Persists user choice via PlayerPrefs. Activates/deactivates corresponding
    /// UI panels and input handlers. Provides a floating scheme-selector UI.
    ///
    /// VISIBILITY POLICY: Panels start hidden. They only become visible when
    /// EnvironmentUI.ShowScreen(Exploration) calls SetControlsVisible(true).
    /// During Startup, Menu, and Loading screens, controls remain hidden.
    /// </summary>
    [DefaultExecutionOrder(-45)]
    public class ControlSchemeManager : MonoBehaviour
    {
        private const string PREFS_KEY = "ControlScheme";

        [Header("Control Panels")]
        [Tooltip("Panel containing: virtual joystick, sprint button, jump button.")]
        [SerializeField] private GameObject joystickPanel;

        [Tooltip("Panel used in Touch & Drag mode (minimal - just shows indicator).")]
        [SerializeField] private GameObject touchDragPanel;

        [Header("Controllers")]
        [Tooltip("The joystick-based player movement controller.")]
        [SerializeField] private PlayerExplorationController joystickController;

        [Tooltip("The touch-drag camera controller (right side of screen).")]
        [SerializeField] private TouchDragController touchDragController;

        [Tooltip("The existing TouchLookController (used in Joystick mode for look).")]
        [SerializeField] private TouchLookController touchLookController;

        [Header("Scheme Selector UI")]
        [Tooltip("The floating scheme-selector panel (cog icon → shows two buttons).")]
        [SerializeField] private GameObject schemeSelectorPanel;

        // Current active scheme
        private ControlScheme currentScheme = ControlScheme.Joystick;
        public ControlScheme CurrentScheme => currentScheme;

        // Whether controls are currently visible (set by EnvironmentUI or HUD builder)
        private bool controlsVisible = false;

        // Scheme changed event
        public event System.Action<ControlScheme> OnSchemeChanged;

        // Singleton
        public static ControlSchemeManager Instance { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;

            // Load persisted scheme early in Awake so it is ready before Start() runs in any script
            int saved = PlayerPrefs.GetInt(PREFS_KEY, (int)ControlScheme.Joystick);
            currentScheme = (ControlScheme)saved;
        }

        private void Start()
        {
            // Only hide panels if controls are not already marked visible by HUD builder
            if (!controlsVisible)
            {
                HideAllPanels();
                SetControllersEnabled(false);
            }
            else
            {
                ApplyScheme(currentScheme, savePrefs: false);
            }
        }

        /// <summary>
        /// Switch to the Joystick control scheme.
        /// </summary>
        public void SelectJoystick()
        {
            ApplyScheme(ControlScheme.Joystick, savePrefs: true);
        }

        /// <summary>
        /// Switch to the Touch & Drag control scheme.
        /// </summary>
        public void SelectTouchDrag()
        {
            ApplyScheme(ControlScheme.TouchDrag, savePrefs: true);
        }

        /// <summary>
        /// Toggle the scheme selector panel visibility.
        /// Called by the settings / cog button in the exploration HUD.
        /// </summary>
        public void ToggleSchemeSelector()
        {
            if (schemeSelectorPanel != null)
                schemeSelectorPanel.SetActive(!schemeSelectorPanel.activeSelf);
        }

        /// <summary>
        /// Hide the scheme selector panel.
        /// </summary>
        public void HideSchemeSelectorPanel()
        {
            if (schemeSelectorPanel != null)
                schemeSelectorPanel.SetActive(false);
        }

        /// <summary>
        /// Injects runtime HUD panels and controllers built by ExplorationHUDBuilder.
        /// Does NOT activate panels — they stay hidden until SetControlsVisible(true).
        /// </summary>
        public void InjectPanels(
            GameObject joystick,
            GameObject touchDrag,
            TouchLookController touchLook,
            TouchDragController touchDragCtrl,
            PlayerExplorationController playerCtrl)
        {
            joystickPanel = joystick;
            touchDragPanel = touchDrag;
            if (touchLook != null) touchLookController = touchLook;
            if (touchDragCtrl != null) touchDragController = touchDragCtrl;
            if (playerCtrl != null) joystickController = playerCtrl;

            // Do NOT call ApplyScheme here — panels must stay hidden until exploration starts.
            // Just make sure everything is off.
            HideAllPanels();
            SetControllersEnabled(false);

            Debug.Log("[ControlSchemeManager] Panels injected (hidden until exploration).");
        }

        /// <summary>
        /// Registers the dropdown selector panel if created dynamically.
        /// </summary>
        public void RegisterSelectorPanel(GameObject panel)
        {
            schemeSelectorPanel = panel;
        }

        /// <summary>
        /// Show or hide all control panels (call with false when on menu, true in exploration).
        /// </summary>
        public void SetControlsVisible(bool visible)
        {
            controlsVisible = visible;

            if (!visible)
            {
                HideAllPanels();
                SetControllersEnabled(false);
                return;
            }

            // Apply current scheme (this sets the correct panel on and the other off)
            ApplyScheme(currentScheme, savePrefs: false);
        }

        private void HideAllPanels()
        {
            if (joystickPanel != null) joystickPanel.SetActive(false);
            if (touchDragPanel != null) touchDragPanel.SetActive(false);
            if (schemeSelectorPanel != null) schemeSelectorPanel.SetActive(false);
        }

        private void ApplyScheme(ControlScheme scheme, bool savePrefs)
        {
            currentScheme = scheme;

            if (savePrefs)
            {
                PlayerPrefs.SetInt(PREFS_KEY, (int)scheme);
                PlayerPrefs.Save();
            }

            // Only activate panels if controls are supposed to be visible
            if (!controlsVisible)
            {
                HideAllPanels();
                SetControllersEnabled(false);
                OnSchemeChanged?.Invoke(scheme);
                return;
            }

            switch (scheme)
            {
                case ControlScheme.Joystick:
                    if (joystickPanel != null) joystickPanel.SetActive(true);
                    if (touchDragPanel != null) touchDragPanel.SetActive(false);
                    if (joystickController != null) joystickController.isEnabled = true;
                    if (touchLookController != null) touchLookController.isEnabled = true;
                    if (touchDragController != null) touchDragController.isEnabled = false;
                    break;

                case ControlScheme.TouchDrag:
                    if (joystickPanel != null) joystickPanel.SetActive(false);
                    if (touchDragPanel != null) touchDragPanel.SetActive(true);
                    // In Touch & Drag (Model Viewer) mode: disable first-person walking
                    if (joystickController != null) joystickController.isEnabled = false;
                    if (touchLookController != null) touchLookController.isEnabled = false;
                    if (touchDragController != null) touchDragController.isEnabled = true;
                    break;
            }

            // Hide selector after selection
            HideSchemeSelectorPanel();

            OnSchemeChanged?.Invoke(scheme);
            Debug.Log($"[ControlSchemeManager] Switched to {scheme} controls.");
        }

        private void SetControllersEnabled(bool enabled)
        {
            if (joystickController != null) joystickController.isEnabled = enabled;
            if (touchLookController != null) touchLookController.isEnabled = enabled;
            if (touchDragController != null) touchDragController.isEnabled = enabled;
        }
    }
}
