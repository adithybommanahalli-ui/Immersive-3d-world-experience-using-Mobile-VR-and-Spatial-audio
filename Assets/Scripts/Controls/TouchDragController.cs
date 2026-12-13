using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace MobileControls
{
    /// <summary>
    /// 3D Model Viewing Controller for Touch & Drag mode.
    /// Replaces first-person movement with an elevated model-viewing interaction:
    /// - 1 Finger Drag: Orbit/rotate around the environment (horizontal yaw + vertical pitch).
    /// - 2 Finger Drag: Pan the camera view horizontally and vertically (left/right/up/down).
    /// - 2 Finger Pinch: Smooth zoom in/out with bounded limits.
    /// - Editor Mouse Fallback: Left-drag orbit, Right/Middle-drag pan, Scrollwheel zoom.
    ///
    /// Preserves original first-person camera transforms when switching between modes.
    /// Does not modify any serialized scene/prefab transforms.
    /// </summary>
    public class TouchDragController : MonoBehaviour
    {
        [Header("Target Camera")]
        [SerializeField] private Transform cameraTransform;
        [SerializeField] private Transform playerBody;

        [Header("Orbit (1 Finger)")]
        [SerializeField] private float orbitSensitivityX = 0.25f;
        [SerializeField] private float orbitSensitivityY = 0.20f;
        [SerializeField] private float minPitch = 5.0f;    // Near ground level
        [SerializeField] private float maxPitch = 85.0f;   // Top-down view

        [Header("Pan (2 Fingers)")]
        [SerializeField] private float panSensitivity = 0.04f;
        [SerializeField] private float maxPanDistance = 300f; // Limit boundary from spawn

        [Header("Zoom (Pinch)")]
        [SerializeField] private float zoomSensitivity = 0.08f;
        [SerializeField] private float minDistance = 3.0f;
        [SerializeField] private float maxDistance = 250.0f;

        [Header("Smoothing")]
        [SerializeField] private float smoothTime = 0.08f;

        [Header("State")]
        public bool isEnabled = false;

        // Orbit & Position state
        private Vector3 focalPoint;
        private Vector3 initialFocalPoint;
        private float currentDistance = 35.0f;
        private float targetDistance = 35.0f;
        private float currentYaw = 0.0f;
        private float targetYaw = 0.0f;
        private float currentPitch = 40.0f;
        private float targetPitch = 40.0f;
        private Vector3 currentFocalPoint;
        private Vector3 targetFocalPoint;

        // Damping velocities
        private float yawVelocity;
        private float pitchVelocity;
        private float distanceVelocity;
        private Vector3 panVelocity;

        // Original camera pose (restored when switching back to Joystick mode)
        private Vector3 originalCamLocalPos;
        private Quaternion originalCamLocalRot;
        private bool hasSavedOriginalPose = false;

        // Multi-touch tracking
        private float previousPinchDistance = 0f;
        private Vector2 previousPanCenter = Vector2.zero;
        private Vector2 previousSingleTouchPos = Vector2.zero;
        private bool wasMultiTouch = false;
        private bool isTrackingSingleTouch = false;

        public void Initialize(Transform body, Transform cam)
        {
            playerBody = body;
            cameraTransform = cam;
        }

        private void Awake()
        {
            if (cameraTransform == null)
            {
                var cam = GetComponentInChildren<Camera>();
                if (cam != null) cameraTransform = cam.transform;
            }
        }

        private void OnEnable()
        {
            EnhancedTouchSupport.Enable();
            SetupModelViewing();
        }

        private void OnDisable()
        {
            EnhancedTouchSupport.Disable();
            RestoreFirstPersonView();
        }

        /// <summary>
        /// Initializes the elevated 3D model-viewing interaction focal center.
        /// </summary>
        public void SetupModelViewing()
        {
            if (cameraTransform == null)
            {
                var cam = FindAnyObjectByType<Camera>();
                if (cam != null) cameraTransform = cam.transform;
            }

            if (cameraTransform == null) return;

            if (!hasSavedOriginalPose)
            {
                originalCamLocalPos = cameraTransform.localPosition;
                originalCamLocalRot = cameraTransform.localRotation;
                hasSavedOriginalPose = true;
            }

            // Focal center is placed slightly forward and down from current player position
            Vector3 centerBase = playerBody != null ? playerBody.position : cameraTransform.position;
            initialFocalPoint = centerBase + (cameraTransform.forward * 12.0f);
            initialFocalPoint.y = centerBase.y + 1.0f; // Focal point around chest/ground level

            targetFocalPoint = initialFocalPoint;
            currentFocalPoint = initialFocalPoint;

            targetDistance = 28.0f;
            currentDistance = 28.0f;

            targetPitch = 38.0f; // Pleasant isometric angle
            currentPitch = 38.0f;

            yawVelocity = pitchVelocity = distanceVelocity = 0f;
            panVelocity = Vector3.zero;
            wasMultiTouch = isTrackingSingleTouch = false;
            targetYaw = cameraTransform.eulerAngles.y;
            currentYaw = targetYaw;
        }

        /// <summary>
        /// Restores first-person camera positioning when leaving Touch & Drag mode.
        /// </summary>
        public void RestoreFirstPersonView()
        {
            if (cameraTransform != null && hasSavedOriginalPose)
            {
                cameraTransform.localPosition = originalCamLocalPos;
                cameraTransform.localRotation = originalCamLocalRot;
                hasSavedOriginalPose = false;
            }
        }

        private void Update()
        {
            if (!isEnabled || cameraTransform == null) return;

            HandleTouchInput();
            HandleMouseFallback();
        }

        private void LateUpdate()
        {
            if (!isEnabled || cameraTransform == null) return;

            // Smooth interpolation
            currentDistance = Mathf.SmoothDamp(currentDistance, targetDistance, ref distanceVelocity, smoothTime);
            currentYaw = Mathf.SmoothDamp(currentYaw, targetYaw, ref yawVelocity, smoothTime);
            currentPitch = Mathf.SmoothDamp(currentPitch, targetPitch, ref pitchVelocity, smoothTime);
            currentFocalPoint = Vector3.SmoothDamp(currentFocalPoint, targetFocalPoint, ref panVelocity, smoothTime);

            // Calculate spherical coordinate position relative to focal point
            Quaternion rotation = Quaternion.Euler(currentPitch, currentYaw, 0f);
            Vector3 offset = rotation * new Vector3(0f, 0f, -currentDistance);

            cameraTransform.position = currentFocalPoint + offset;
            cameraTransform.rotation = rotation;
        }

        // ── Touch Gesture Processing ─────────────────────────────────────────

        private void HandleTouchInput()
        {
            var touches = Touch.activeTouches;
            int touchCount = touches.Count;

            if (touchCount == 0)
            {
                isTrackingSingleTouch = false;
                wasMultiTouch = false;
                return;
            }

            // Filter touches over UI
            if (IsPointerOverUI(touches[0].touchId)) return;

            if (touchCount == 1)
            {
                Touch touch = touches[0];

                if (wasMultiTouch || touch.phase == TouchPhase.Began)
                {
                    previousSingleTouchPos = touch.screenPosition;
                    isTrackingSingleTouch = true;
                    wasMultiTouch = false;
                    return;
                }

                if (isTrackingSingleTouch && touch.phase == TouchPhase.Moved)
                {
                    Vector2 delta = touch.screenPosition - previousSingleTouchPos;
                    previousSingleTouchPos = touch.screenPosition;

                    // Gesture C: 1-Finger Orbit / Rotate
                    targetYaw += delta.x * orbitSensitivityX;
                    targetPitch -= delta.y * orbitSensitivityY;
                    targetPitch = Mathf.Clamp(targetPitch, minPitch, maxPitch);
                }
            }
            else if (touchCount >= 2)
            {
                Touch t0 = touches[0];
                Touch t1 = touches[1];

                if (IsPointerOverUI(touches[1].touchId)) return;

                Vector2 currentCenter = (t0.screenPosition + t1.screenPosition) * 0.5f;
                float currentDistanceBetweenTouches = Vector2.Distance(t0.screenPosition, t1.screenPosition);

                if (!wasMultiTouch || t0.phase == TouchPhase.Began || t1.phase == TouchPhase.Began)
                {
                    previousPanCenter = currentCenter;
                    previousPinchDistance = currentDistanceBetweenTouches;
                    wasMultiTouch = true;
                    isTrackingSingleTouch = false;
                    return;
                }

                // ── Gesture A: Pinch In / Out — Zoom ────────────────────────
                float pinchDelta = currentDistanceBetweenTouches - previousPinchDistance;
                if (Mathf.Abs(pinchDelta) > 1.0f)
                {
                    // Moving apart (pinchDelta > 0) zooms IN (decreases distance)
                    // Moving together (pinchDelta < 0) zooms OUT (increases distance)
                    targetDistance -= pinchDelta * (zoomSensitivity * (targetDistance * 0.05f));
                    targetDistance = Mathf.Clamp(targetDistance, minDistance, maxDistance);
                    previousPinchDistance = currentDistanceBetweenTouches;
                }

                // ── Gesture B: Two-Finger Pan — Move View ────────────────────
                Vector2 panDelta = currentCenter - previousPanCenter;
                if (panDelta.sqrMagnitude > 1.0f)
                {
                    // Pan along camera's right and up vectors in world space
                    Vector3 camRight = cameraTransform.right;
                    Vector3 camUp = Vector3.ProjectOnPlane(cameraTransform.up, Vector3.up).normalized;
                    if (camUp.sqrMagnitude < 0.01f) camUp = cameraTransform.forward;

                    float panFactor = panSensitivity * (targetDistance * 0.04f);
                    Vector3 moveVec = (-camRight * panDelta.x - camUp * panDelta.y) * panFactor;

                    targetFocalPoint += moveVec;

                    // Clamp to maximum boundary
                    Vector3 offsetFromOrigin = targetFocalPoint - initialFocalPoint;
                    if (offsetFromOrigin.magnitude > maxPanDistance)
                    {
                        targetFocalPoint = initialFocalPoint + (offsetFromOrigin.normalized * maxPanDistance);
                    }

                    previousPanCenter = currentCenter;
                }
            }
        }

        // ── Mouse Fallback (Editor & Standalone) ──────────────────────────────

        private void HandleMouseFallback()
        {
#if UNITY_EDITOR || UNITY_STANDALONE
            // 1. Mouse Scroll Wheel = Zoom
            var mouse = Mouse.current;
            if (mouse == null || Touch.activeTouches.Count > 0 ||
                EventSystem.current?.IsPointerOverGameObject() == true) return;
            Vector2 delta = mouse.delta.ReadValue();
            float scroll = mouse.scroll.ReadValue().y / 120f;
            if (Mathf.Abs(scroll) > 0.001f)
            {
                targetDistance -= scroll * (zoomSensitivity * 40f * (targetDistance * 0.05f));
                targetDistance = Mathf.Clamp(targetDistance, minDistance, maxDistance);
            }

            // 2. Right or Middle Click Drag = Pan
            if (mouse.rightButton.isPressed || mouse.middleButton.isPressed)
            {
                float mx = delta.x * 0.1f;
                float my = delta.y * 0.1f;
                if (Mathf.Abs(mx) > 0.01f || Mathf.Abs(my) > 0.01f)
                {
                    Vector3 camRight = cameraTransform.right;
                    Vector3 camUp = cameraTransform.up;
                    float panFactor = panSensitivity * 25f * (targetDistance * 0.04f);
                    targetFocalPoint += (-camRight * mx - camUp * my) * panFactor;
                }
            }
            // 3. Left Click Drag = Orbit
            else if (mouse.leftButton.isPressed)
            {
                float mx = delta.x * 0.1f;
                float my = delta.y * 0.1f;
                targetYaw += mx * orbitSensitivityX * 10f;
                targetPitch -= my * orbitSensitivityY * 10f;
                targetPitch = Mathf.Clamp(targetPitch, minPitch, maxPitch);
            }
#endif
        }

        private bool IsPointerOverUI(int fingerId)
        {
            if (EventSystem.current == null) return false;
            return EventSystem.current.IsPointerOverGameObject(fingerId);
        }
    }
}
