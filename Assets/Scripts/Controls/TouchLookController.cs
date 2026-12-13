using UnityEngine;
using UnityEngine.EventSystems;

namespace MobileControls
{
    /// <summary>
    /// Touchscreen look controller implementing Unity UI EventSystem interfaces.
    /// Attached to a transparent UI touch panel covering the camera-look region.
    /// Works seamlessly with the New Input System (InputSystemUIInputModule) and mobile multi-touch.
    /// Ensures 100% separation from the joystick and buttons with zero input conflicts.
    /// </summary>
    public class TouchLookController : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        [Header("Target Transforms")]
        [Tooltip("The player body rotated horizontally (yaw) around the world Y axis.")]
        [SerializeField] private Transform playerBody;

        [Tooltip("The camera transform rotated vertically (pitch) around the local X axis.")]
        [SerializeField] private Transform cameraTransform;

        [Header("Sensitivity & Bounds")]
        [Tooltip("Look sensitivity multiplier.")]
        [SerializeField] private float sensitivity = 0.12f;

        public float Sensitivity
        {
            get => sensitivity;
            set => sensitivity = Mathf.Clamp(value, 0.02f, 1.0f);
        }

        [Tooltip("Minimum vertical angle (degrees).")]
        [SerializeField] private float minPitch = -80f;

        [Tooltip("Maximum vertical angle (degrees).")]
        [SerializeField] private float maxPitch = 80f;

        [Tooltip("Whether touch looking is enabled.")]
        public bool isEnabled = true;

        private float currentPitch = 0f;
        private int activePointerId = -1;
        private Vector2 previousPointerPos;

        public void Initialize(Transform body, Transform cam)
        {
            playerBody = body;
            cameraTransform = cam;
            if (cameraTransform != null)
            {
                currentPitch = cameraTransform.localEulerAngles.x;
                if (currentPitch > 180f) currentPitch -= 360f;
            }
        }

        private void Start()
        {
            if (cameraTransform != null)
            {
                currentPitch = cameraTransform.localEulerAngles.x;
                if (currentPitch > 180f) currentPitch -= 360f;
            }
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!isEnabled) return;

            if (activePointerId == -1)
            {
                activePointerId = eventData.pointerId;
                previousPointerPos = eventData.position;
            }
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!isEnabled) return;

            if (eventData.pointerId == activePointerId)
            {
                Vector2 currentPos = eventData.position;
                Vector2 delta = currentPos - previousPointerPos;
                ApplyRotation(delta.x, delta.y);
                previousPointerPos = currentPos;
            }
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId == activePointerId)
            {
                activePointerId = -1;
            }
        }

        private void ApplyRotation(float deltaX, float deltaY)
        {
            float yawDelta = deltaX * sensitivity;
            float pitchDelta = deltaY * sensitivity;

            // Horizontal rotation on player body
            if (playerBody != null)
            {
                playerBody.Rotate(Vector3.up, yawDelta, Space.World);
            }

            // Vertical rotation on camera
            if (cameraTransform != null)
            {
                currentPitch -= pitchDelta;
                currentPitch = Mathf.Clamp(currentPitch, minPitch, maxPitch);
                cameraTransform.localRotation = Quaternion.Euler(currentPitch, 0f, 0f);
            }
        }

        public void SetPitch(float pitch)
        {
            currentPitch = Mathf.Clamp(pitch, minPitch, maxPitch);
            if (cameraTransform != null)
            {
                cameraTransform.localRotation = Quaternion.Euler(currentPitch, 0f, 0f);
            }
        }

        public void ResetTracking()
        {
            activePointerId = -1;
        }
    }
}
