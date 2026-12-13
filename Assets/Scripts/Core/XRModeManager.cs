using UnityEngine;
using UnityEngine.UI;
using MobileControls;
using VRMode;

namespace Core
{
    /// <summary>
    /// Master mode manager controlling the transition between Normal 3D Exploration Mode
    /// and Google Cardboard Stereoscopic 6DoF VR Mode.
    /// Handles camera activation, control switching, UI toggling, and pose handover.
    /// </summary>
    public class XRModeManager : MonoBehaviour
    {
        public enum AppMode { Normal, VR }

        [Header("Current Mode")]
        [SerializeField] private AppMode currentMode = AppMode.Normal;

        [Header("Player & Normal Controls")]
        [Tooltip("The player GameObject carrying the CharacterController.")]
        [SerializeField] private Transform playerTransform;

        [Tooltip("Player movement controller.")]
        [SerializeField] private PlayerExplorationController playerMovement;

        [Tooltip("Touchscreen drag look controller.")]
        [SerializeField] private TouchLookController touchLook;

        [Tooltip("Single perspective camera for normal exploration mode.")]
        [SerializeField] private Camera normalCamera;

        [Header("VR Rig & 6DoF Tracking")]
        [Tooltip("Stereoscopic camera rig for Cardboard VR.")]
        [SerializeField] private CardboardStereoRig stereoRig;

        [Tooltip("6DoF tracker mapping physical phone motion to VR Head.")]
        [SerializeField] private ARCore6DoFTracker sixDofTracker;

        [Tooltip("VR Head transform carrying the stereo cameras.")]
        [SerializeField] private Transform vrHeadTransform;

        [Tooltip("Vertical eye height above player ground origin (meters).")]
        [SerializeField] private float eyeHeight = 1.6f;

        [Header("AR Foundation / Hardware Camera")]
        [Tooltip("The AR Session controlling physical phone camera & ARCore tracking.")]
        [SerializeField] private UnityEngine.XR.ARFoundation.ARSession arSession;

        [Tooltip("The XR Origin GameObject containing the AR Camera (starts disabled in normal exploration).")]
        [SerializeField] private GameObject xrOrigin;

        [Header("UI Panels & Buttons")]
        [Tooltip("UI panel containing joystick, touch-look area, and VR Button.")]
        [SerializeField] private GameObject normalUIPanel;

        [Tooltip("UI panel for VR mode containing the Exit VR button.")]
        [SerializeField] private GameObject vrUIPanel;

        [Tooltip("Button pressed to switch into VR Mode.")]
        [SerializeField] private Button vrButton;

        [Tooltip("Button pressed to return to Normal Exploration Mode.")]
        [SerializeField] private Button exitVRButton;

        public AppMode CurrentMode => currentMode;

        private void Start()
        {
            if (vrButton != null)
            {
                vrButton.onClick.AddListener(EnterVRMode);
            }

            if (exitVRButton != null)
            {
                exitVRButton.onClick.AddListener(EnterNormalMode);
            }

            // Start in Normal Mode by default
            ApplyNormalMode();
        }

        private bool choosingTracking, positionalMode;
        private GUIStyle noticeStyle;
        private ExplorationHUDBuilder hud;
        private Pose entryPose;
        private bool restoreBar;

        public void EnterVRMode()
        {
            if (currentMode != AppMode.Normal || choosingTracking) return;
            var entry = normalCamera ? normalCamera.transform : vrHeadTransform;
            entryPose = new Pose(entry.position, entry.rotation);
            choosingTracking = true;
            hud = FindAnyObjectByType<ExplorationHUDBuilder>();
            restoreBar = hud && hud.topBarPanel && hud.topBarPanel.activeSelf;
            if (restoreBar) hud.topBarPanel.SetActive(false);
            if (ControlSchemeManager.Instance) ControlSchemeManager.Instance.SetControlsVisible(false);
            if (playerMovement) playerMovement.isEnabled = false;
            if (touchLook) touchLook.isEnabled = false;
            if (hud) hud.ShowTrackingOptions(BeginVR, CancelSelection);
        }

        private void CancelSelection()
        {
            choosingTracking = false;
            if (playerMovement) playerMovement.isEnabled = true;
            if (touchLook) touchLook.isEnabled = true;
            if (ControlSchemeManager.Instance) ControlSchemeManager.Instance.SetControlsVisible(true);
            RestoreBar();
        }

        private void RestoreBar()
        {
            if (restoreBar && hud && hud.topBarPanel) hud.topBarPanel.SetActive(true);
            restoreBar = false;
        }

        private void OnGUI()
        {
            if (choosingTracking && !hud)
            {
                float w = Mathf.Min(Screen.width * .82f, 560f);
                float h = Mathf.Min(Screen.height * .64f, 310f);
                var area = new Rect((Screen.width-w)/2, (Screen.height-h)/2, w, h);
                GUILayout.BeginArea(area, GUI.skin.box);
                GUILayout.Label("Choose VR tracking");
                if (GUILayout.Button("3DoF  /  Look around", GUILayout.ExpandHeight(true))) BeginVR(false);
                if (GUILayout.Button("6DoF  /  Look and move", GUILayout.ExpandHeight(true))) BeginVR(true);
                if (GUILayout.Button("Cancel", GUILayout.ExpandHeight(true))) CancelSelection();
                GUILayout.EndArea();
            }
            else if (currentMode == AppMode.VR && positionalMode)
            {
                if (noticeStyle == null) noticeStyle = new GUIStyle(GUI.skin.box) {
                    alignment = TextAnchor.MiddleCenter, wordWrap = true
                };
                float eyeWidth = Screen.width * .5f;
                noticeStyle.fontSize = Mathf.Clamp(Mathf.RoundToInt(eyeWidth / 40), 13, 25);
                const string message = "this feature wont work on some devices we are working on it";
                for (int eye = 0; eye < 2; eye++)
                    GUI.Box(new Rect(eyeWidth * (eye + .08f), Screen.height*.035f,
                        eyeWidth*.84f, noticeStyle.fontSize*3.2f), message, noticeStyle);
            }
        }

        private void BeginVR(bool usePosition)
        {
            if (currentMode == AppMode.VR) return;
            StopAllCoroutines();
            choosingTracking = false;
            positionalMode = usePosition;
            StartCoroutine(EnterVRModeCoroutine());
        }

        private System.Collections.IEnumerator EnterVRModeCoroutine()
        {
            currentMode = AppMode.VR;
            var startPos = entryPose.position;
            var startRot = entryPose.rotation;

            // 1. Request Android Camera Permission if needed before starting ARSession
#if UNITY_ANDROID && !UNITY_EDITOR
            if (positionalMode && !UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Camera))
            {
                Debug.Log("[XRModeManager] Requesting Android Camera permission for VR mode...");
                UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Camera);

                // Give the user enough time to respond to the OS permission dialog
                float waitTimeout = 15.0f;
                while (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Camera) && waitTimeout > 0f)
                {
                    waitTimeout -= Time.unscaledDeltaTime;
                    yield return null;
                }

                if (positionalMode && !UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Camera))
                {
                    Debug.LogWarning("[XRModeManager] Camera permission was not granted; 6DoF SLAM will be unavailable (3DoF sensor fallback active).");
                }
            }

            // Ensure XR Management initializes and starts the ARCore loader
            try
            {
                if (positionalMode && UnityEngine.XR.Management.XRGeneralSettings.Instance != null &&
                    UnityEngine.XR.Management.XRGeneralSettings.Instance.Manager != null)
                {
                    var mgr = UnityEngine.XR.Management.XRGeneralSettings.Instance.Manager;
                    if (mgr.activeLoader == null)
                    {
                        Debug.Log("[XRModeManager] Initializing XR Loader for ARCore...");
                        mgr.InitializeLoaderSync();
                    }
                    if (mgr.activeLoader != null)
                    {
                        Debug.Log("[XRModeManager] Starting XR Subsystems for ARCore...");
                        mgr.StartSubsystems();
                    }
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[XRModeManager] XR Loader init exception: {ex.Message}");
            }
#endif

            // 2. Enable hardware gyroscope & attitude sensors for instant 3DoF orientation response
#if ENABLE_INPUT_SYSTEM
            try
            {
                if (UnityEngine.InputSystem.AttitudeSensor.current != null && !UnityEngine.InputSystem.AttitudeSensor.current.enabled)
                {
                    UnityEngine.InputSystem.InputSystem.EnableDevice(UnityEngine.InputSystem.AttitudeSensor.current);
                    Debug.Log("[XRModeManager] Enabled New Input System AttitudeSensor.");
                }
            }
            catch { }
#endif
            try { Input.gyro.enabled = true; } catch { }

            // 3. Power on ARCore Camera, AR Session, and ARInputManager for 6DoF tracking
            SetCameraActive(positionalMode);

            // Wait two frames so ARSession, ARInputManager, and TrackedPoseDriver complete OnEnable/Start
            yield return null;
            yield return null;

            // 4. Initialize physical 6DoF tracking starting at player's current viewpoint
            if (sixDofTracker != null && playerTransform != null)
            {
                sixDofTracker.SetEyeHeight(eyeHeight);
                sixDofTracker.InitializeTracking(startPos, startRot, positionalMode);
                Debug.Log($"[XRModeManager] Initialized {(positionalMode ? "6DoF" : "3DoF")} tracking at Pos: {startPos}, Rot: {startRot.eulerAngles}");
            }

            // 5. Diagnostic logging of tracking status
            var arSessionComp = arSession != null ? arSession : FindAnyObjectByType<UnityEngine.XR.ARFoundation.ARSession>(FindObjectsInactive.Include);
            if (arSessionComp != null)
            {
                var inputMgr = arSessionComp.GetComponent<UnityEngine.XR.ARFoundation.ARInputManager>();
                bool inputRunning = inputMgr != null && inputMgr.enabled && inputMgr.subsystem != null && inputMgr.subsystem.running;
                Debug.Log($"[XRModeManager] ARSession State: {UnityEngine.XR.ARFoundation.ARSession.state}, Reason: {UnityEngine.XR.ARFoundation.ARSession.notTrackingReason}, ARInputRunning: {inputRunning}");
            }

            // 6. Enable stereoscopic VR rendering
            if (stereoRig != null)
            {
                stereoRig.ActivateStereo(true);
            }

            // Disable normal camera & its audio listener
            if (normalCamera != null)
            {
                normalCamera.enabled = false;
                var listener = normalCamera.GetComponent<AudioListener>();
                if (listener != null) listener.enabled = false;
            }

            // Toggle UI panels
            if (normalUIPanel != null) normalUIPanel.SetActive(false);
            if (vrUIPanel != null) vrUIPanel.SetActive(true);

            Debug.Log("[XRModeManager] Stereo active. Positional tracking requires a fresh tracked AR pose.");
        }

        public void EnterNormalMode()
        {
            if (currentMode == AppMode.Normal) return;
            StopAllCoroutines();
            ApplyNormalMode();
        }

        public void ToggleMode()
        {
            if (currentMode == AppMode.Normal)
                EnterVRMode();
            else
                EnterNormalMode();
        }

        private void ApplyNormalMode()
        {
            currentMode = AppMode.Normal;

            // ── Turn OFF physical ARCore camera when returning to normal exploration ──
            SetCameraActive(false);

            // Hand over horizontal position & yaw from VR head back to player (preserve ground Y!)
            if (vrHeadTransform != null && playerTransform != null && sixDofTracker != null && sixDofTracker.IsTrackingActive && positionalMode)
            {
                Vector3 headWorldPos = vrHeadTransform.position;
                Vector3 returnPos = new Vector3(headWorldPos.x, playerTransform.position.y, headWorldPos.z);
                float returnYaw = vrHeadTransform.eulerAngles.y;

                // Sync player transform
                var cc = playerTransform.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                playerTransform.position = returnPos;
                playerTransform.rotation = Quaternion.Euler(0f, returnYaw, 0f);
                if (cc != null) cc.enabled = true;

                if (touchLook != null)
                {
                    touchLook.SetPitch(0f);
                }
            }

            // Stop 6DoF VR tracking
            if (sixDofTracker != null)
            {
                sixDofTracker.StopTracking();
            }

            // Reset VR Head local transform to nominal eye level
            if (vrHeadTransform != null)
            {
                vrHeadTransform.localPosition = new Vector3(0f, eyeHeight, 0f);
                vrHeadTransform.localRotation = Quaternion.identity;
            }

            // Disable stereo VR rendering
            if (stereoRig != null)
            {
                stereoRig.ActivateStereo(false);
            }

            // Enable single normal exploration camera
            if (normalCamera != null)
            {
                normalCamera.rect = new Rect(0f, 0f, 1f, 1f);
                normalCamera.enabled = true;

                var listener = normalCamera.GetComponent<AudioListener>();
                if (listener != null) listener.enabled = true;
            }

            // Enable normal exploration controls
            if (playerMovement != null) playerMovement.isEnabled = true;
            if (touchLook != null) touchLook.isEnabled = true;

            // Restore control scheme panels
            var schemeManager = MobileControls.ControlSchemeManager.Instance;
            if (schemeManager != null)
            {
                schemeManager.SetControlsVisible(true);
            }
            else
            {
                if (normalUIPanel != null) normalUIPanel.SetActive(false);
            }

            RestoreBar();
            if (vrUIPanel != null) vrUIPanel.SetActive(false);

            Debug.Log("[XRModeManager] Returned to Normal Exploration Mode.");
        }

        public void RecenterVR()
        {
            if (currentMode == AppMode.VR && sixDofTracker != null)
            {
                sixDofTracker.Recenter();
            }
        }

        /// <summary>
        /// Powers the physical ARCore camera, ARSession, and ARInputManager on or off.
        /// ONLY enabled in VR Mode for 6DoF tracking. Normal exploration never accesses physical camera.
        /// </summary>
        public void SetCameraActive(bool active)
        {
            if (arSession == null)
                arSession = FindAnyObjectByType<UnityEngine.XR.ARFoundation.ARSession>(FindObjectsInactive.Include);
            if (xrOrigin == null)
            {
                var originComp = FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>(FindObjectsInactive.Include);
                if (originComp != null)
                    xrOrigin = originComp.gameObject;
                else
                {
                    var o = GameObject.Find("XR Origin");
                    if (o != null) xrOrigin = o;
                }
            }

            if (arSession != null)
            {
                arSession.enabled = active;
                var inputMgr = arSession.GetComponent<UnityEngine.XR.ARFoundation.ARInputManager>();
                if (inputMgr == null && active)
                {
                    inputMgr = arSession.gameObject.AddComponent<UnityEngine.XR.ARFoundation.ARInputManager>();
                }
                if (inputMgr != null)
                {
                    inputMgr.enabled = active;
                }
                arSession.gameObject.SetActive(active);
            }

            if (xrOrigin != null)
            {
                xrOrigin.SetActive(active);
                if (active)
                {
                    var camMgr = xrOrigin.GetComponentInChildren<UnityEngine.XR.ARFoundation.ARCameraManager>(true);
                    if (camMgr != null)
                    {
                        camMgr.enabled = true;
                        var tpd = camMgr.GetComponent<UnityEngine.InputSystem.XR.TrackedPoseDriver>();
                        if (tpd != null) tpd.enabled = true;

                        // Keep AR Camera component & passthrough background disabled so stereo VR eyes render cleanly
                        var arCam = camMgr.GetComponent<Camera>();
                        if (arCam != null) arCam.enabled = false;
                        var bg = camMgr.GetComponent<UnityEngine.XR.ARFoundation.ARCameraBackground>();
                        if (bg != null) bg.enabled = false;
                    }
                }
            }

            // Always ensure Player remains active so normal mode camera and controls function
            if (playerTransform != null && !playerTransform.gameObject.activeSelf)
            {
                playerTransform.gameObject.SetActive(true);
            }

            Debug.Log($"[XRModeManager] Physical ARCore camera & input active = {active}");
        }
    }
}
