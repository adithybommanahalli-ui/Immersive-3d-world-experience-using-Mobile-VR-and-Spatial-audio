using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using Core;

namespace VRMode
{
    /// <summary>
    /// Hands-free VR Exit Controller for Google Cardboard / mobile VR.
    ///
    /// Gesture Workflow:
    /// 1. User tilts head UP towards the sky (pitch > 50°).
    /// 2. User holds head UP for 3.0 seconds. A subtle gaze circle fills.
    /// 3. After 3 seconds, a countdown appears in VR view: 3... 2... 1...
    /// 4. If the user looks back down at ANY time, the countdown cancels immediately.
    /// 5. If the countdown reaches 0, VR mode exits back to normal exploration.
    /// </summary>
    public class VRHeadGestureExit : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("The VR Head transform whose orientation is evaluated.")]
        [SerializeField] private Transform vrHead;

        [Tooltip("The XRModeManager to trigger VR exit.")]
        [SerializeField] private XRModeManager xrModeManager;

        [Header("Gesture Settings")]
        [Tooltip("Minimum forward.y to be considered looking up (0.7 ~= 45° up, 0.8 ~= 53° up).")]
        [Range(0.5f, 0.95f)]
        [SerializeField] private float lookUpThreshold = 0.72f;

        [Tooltip("Seconds required to hold head up before countdown begins.")]
        [SerializeField] private float holdDuration = 3.0f;

        [Tooltip("Duration of the exit countdown in seconds.")]
        [SerializeField] private float countdownDuration = 3.0f;

        // Runtime State
        private enum GestureState { Idle, HoldingLookUp, CountingDown }
        private GestureState currentState = GestureState.Idle;

        private float currentHoldTimer = 0f;
        private float currentCountdownTimer = 0f;

        // Floating VR HUD (Stereo Canvas child of VR_Head)
        private GameObject vrHudCanvasGO;
        private Text statusText;
        private Text countdownText;
        private Image progressRing;
        private Text cancelHintText;

        private void Awake()
        {
            if (vrHead == null) vrHead = transform;
            if (xrModeManager == null) xrModeManager = FindAnyObjectByType<XRModeManager>();

            BuildStereoVRHUD();
        }

        private void OnEnable()
        {
            ResetGesture();
        }

        private void OnDisable()
        {
            ResetGesture();
            if (vrHudCanvasGO != null) vrHudCanvasGO.SetActive(false);
        }

        private void Update()
        {
            // Only evaluate gesture when actively in VR Mode
            if (xrModeManager == null || xrModeManager.CurrentMode != XRModeManager.AppMode.VR)
            {
                if (vrHudCanvasGO != null && vrHudCanvasGO.activeSelf)
                    vrHudCanvasGO.SetActive(false);
                return;
            }

            if (vrHead == null) return;

            // Check if user is looking up towards the sky
            // forward.y > threshold means pitched upwards significantly
            bool isLookingUp = (vrHead.forward.y >= lookUpThreshold);

            switch (currentState)
            {
                case GestureState.Idle:
                    if (isLookingUp)
                    {
                        currentState = GestureState.HoldingLookUp;
                        currentHoldTimer = 0f;
                        ShowHUD(true);
                        UpdateHUDHolding(0f);
                    }
                    break;

                case GestureState.HoldingLookUp:
                    if (!isLookingUp)
                    {
                        // User looked back down before 3s -> cancel immediately
                        ResetGesture();
                    }
                    else
                    {
                        currentHoldTimer += Time.deltaTime;
                        float progress = Mathf.Clamp01(currentHoldTimer / holdDuration);
                        UpdateHUDHolding(progress);

                        if (currentHoldTimer >= holdDuration)
                        {
                            // Hold complete! Transition to countdown phase (3, 2, 1)
                            currentState = GestureState.CountingDown;
                            currentCountdownTimer = countdownDuration;
                        }
                    }
                    break;

                case GestureState.CountingDown:
                    if (!isLookingUp)
                    {
                        // User changed position away from upside view -> CANCEL IMMEDIATELY!
                        ResetGesture();
                    }
                    else
                    {
                        currentCountdownTimer -= Time.deltaTime;
                        int displaySeconds = Mathf.CeilToInt(currentCountdownTimer);
                        UpdateHUDCountdown(displaySeconds);

                        if (currentCountdownTimer <= 0f)
                        {
                            // Countdown reached 0 -> Exit VR Mode!
                            ExecuteExitVR();
                        }
                    }
                    break;
            }
        }

        private void ResetGesture()
        {
            currentState = GestureState.Idle;
            currentHoldTimer = 0f;
            currentCountdownTimer = 0f;
            ShowHUD(false);
        }

        private void ExecuteExitVR()
        {
            ResetGesture();
            if (xrModeManager != null)
            {
                Debug.Log("[VRHeadGestureExit] Head-up gesture complete. Exiting VR mode!");
                xrModeManager.EnterNormalMode();
            }
        }

        private void ShowHUD(bool visible)
        {
            if (vrHudCanvasGO != null)
                vrHudCanvasGO.SetActive(visible);
        }

        private void UpdateHUDHolding(float progress)
        {
            if (statusText != null)
                statusText.text = "HOLD HEAD UP TO EXIT VR";

            if (progressRing != null)
                progressRing.fillAmount = progress;

            if (countdownText != null)
                countdownText.text = $"{Mathf.CeilToInt(holdDuration * (1f - progress))}s";

            if (cancelHintText != null)
                cancelHintText.text = "(Look down to cancel)";
        }

        private void UpdateHUDCountdown(int secondsRemaining)
        {
            if (statusText != null)
                statusText.text = "EXITING VR MODE IN";

            if (progressRing != null)
                progressRing.fillAmount = Mathf.Clamp01(currentCountdownTimer / countdownDuration);

            if (countdownText != null)
            {
                countdownText.text = secondsRemaining.ToString();
                countdownText.fontSize = 72;
                countdownText.color = (secondsRemaining == 1) ? Color.red : Color.yellow;
            }

            if (cancelHintText != null)
                cancelHintText.text = "LOOK DOWN TO STAY IN VR";
        }

        // ──────────────────────────────────────────────────────────────────
        // Floating Stereoscopic VR HUD Construction
        // ──────────────────────────────────────────────────────────────────

        private void BuildStereoVRHUD()
        {
            if (vrHudCanvasGO != null) return;

            // Create World-Space Canvas parented to VR Head
            vrHudCanvasGO = new GameObject("VR_ExitGestureHUD");
            vrHudCanvasGO.transform.SetParent(vrHead, false);

            // Position 1.6 meters directly in front of head, angled slightly up
            vrHudCanvasGO.transform.localPosition = new Vector3(0f, 0.15f, 1.6f);
            vrHudCanvasGO.transform.localRotation = Quaternion.identity;
            vrHudCanvasGO.transform.localScale = Vector3.one * 0.0022f; // Scale down for world space

            var canvas = vrHudCanvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;

            var scaler = vrHudCanvasGO.AddComponent<CanvasScaler>();
            scaler.dynamicPixelsPerUnit = 2;

            // Background panel
            var panelGO = new GameObject("BgPanel");
            panelGO.transform.SetParent(vrHudCanvasGO.transform, false);
            var panelRect = panelGO.AddComponent<RectTransform>();
            panelRect.sizeDelta = new Vector2(480, 260);
            var panelImg = panelGO.AddComponent<Image>();
            panelImg.color = new Color(0.06f, 0.08f, 0.14f, 0.92f);

            Font font = EnvironmentSystem.EnvironmentUI.GetDefaultFont();

            // Status Title
            var statusGO = new GameObject("StatusText");
            statusGO.transform.SetParent(panelGO.transform, false);
            var statusRect = statusGO.AddComponent<RectTransform>();
            statusRect.anchoredPosition = new Vector2(0, 75);
            statusRect.sizeDelta = new Vector2(440, 40);
            statusText = statusGO.AddComponent<Text>();
            statusText.font = font;
            statusText.text = "HOLD HEAD UP TO EXIT VR";
            statusText.fontSize = 22;
            statusText.fontStyle = FontStyle.Bold;
            statusText.alignment = TextAnchor.MiddleCenter;
            statusText.color = Color.white;

            // Countdown / Number
            var countGO = new GameObject("CountdownText");
            countGO.transform.SetParent(panelGO.transform, false);
            var countRect = countGO.AddComponent<RectTransform>();
            countRect.anchoredPosition = new Vector2(0, 10);
            countRect.sizeDelta = new Vector2(200, 80);
            countdownText = countGO.AddComponent<Text>();
            countdownText.font = font;
            countdownText.text = "3";
            countdownText.fontSize = 64;
            countdownText.fontStyle = FontStyle.Bold;
            countdownText.alignment = TextAnchor.MiddleCenter;
            countdownText.color = new Color(0.2f, 0.7f, 1f, 1f);

            // Progress Ring Background Track
            var trackGO = new GameObject("ProgressTrack");
            trackGO.transform.SetParent(panelGO.transform, false);
            var trackRect = trackGO.AddComponent<RectTransform>();
            trackRect.anchoredPosition = new Vector2(0, -50);
            trackRect.sizeDelta = new Vector2(340, 10);
            var trackImg = trackGO.AddComponent<Image>();
            trackImg.color = new Color(0.2f, 0.25f, 0.35f, 1f);

            // Progress Fill Bar
            var fillGO = new GameObject("ProgressFill");
            fillGO.transform.SetParent(trackGO.transform, false);
            var fillRect = fillGO.AddComponent<RectTransform>();
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.offsetMin = Vector2.zero;
            fillRect.offsetMax = Vector2.zero;
            progressRing = fillGO.AddComponent<Image>();
            progressRing.color = new Color(0.0f, 0.85f, 0.95f, 1f);
            progressRing.type = Image.Type.Filled;
            progressRing.fillMethod = Image.FillMethod.Horizontal;
            progressRing.fillAmount = 0f;

            // Cancel Hint
            var hintGO = new GameObject("HintText");
            hintGO.transform.SetParent(panelGO.transform, false);
            var hintRect = hintGO.AddComponent<RectTransform>();
            hintRect.anchoredPosition = new Vector2(0, -90);
            hintRect.sizeDelta = new Vector2(440, 30);
            cancelHintText = hintGO.AddComponent<Text>();
            cancelHintText.font = font;
            cancelHintText.text = "(Look down to cancel)";
            cancelHintText.fontSize = 17;
            cancelHintText.fontStyle = FontStyle.Normal;
            cancelHintText.alignment = TextAnchor.MiddleCenter;
            cancelHintText.color = new Color(0.7f, 0.75f, 0.85f, 1f);

            vrHudCanvasGO.SetActive(false);
        }
    }
}
