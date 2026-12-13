using UnityEngine;
using UnityEngine.EventSystems;

namespace MobileControls
{
    /// <summary>
    /// Virtual on-screen joystick for mobile touchscreen controls.
    /// Handles touch and drag inputs, providing a normalized 2D movement vector.
    /// </summary>
    public class VirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        [Header("UI RectTransforms")]
        [Tooltip("The background container RectTransform of the joystick.")]
        [SerializeField] private RectTransform containerRect;

        [Tooltip("The knob/handle RectTransform moved by the user's touch.")]
        [SerializeField] private RectTransform handleRect;

        [Header("Settings")]
        [Tooltip("Maximum distance the handle can move from center in pixels.")]
        [SerializeField] private float handleRange = 75f;

        [Tooltip("Deadzone radius below which input is considered zero.")]
        [Range(0f, 0.5f)]
        [SerializeField] private float deadZone = 0.05f;

        private Vector2 inputVector = Vector2.zero;
        private Canvas canvas;
        private Camera targetCamera;

        public Vector2 InputVector => inputVector;
        public float Horizontal => inputVector.x;
        public float Vertical => inputVector.y;

        private void Awake()
        {
            if (containerRect == null)
                containerRect = GetComponent<RectTransform>();

            canvas = GetComponentInParent<Canvas>();
            if (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay)
            {
                targetCamera = canvas.worldCamera;
            }
        }

        public void Initialize(RectTransform container, RectTransform handle)
        {
            containerRect = container;
            handleRect = handle;
            canvas = GetComponentInParent<Canvas>();
            if (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay)
            {
                targetCamera = canvas.worldCamera;
            }
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            OnDrag(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (containerRect == null || handleRect == null) return;

            Vector2 localPoint;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    containerRect,
                    eventData.position,
                    targetCamera,
                    out localPoint))
            {
                // Normalize position relative to handleRange
                Vector2 normalizedPos = localPoint / handleRange;

                // Clamp magnitude to 1 for normalized output
                if (normalizedPos.magnitude > 1f)
                    normalizedPos = normalizedPos.normalized;

                // Deadzone check
                if (normalizedPos.magnitude < deadZone)
                {
                    inputVector = Vector2.zero;
                    handleRect.anchoredPosition = Vector2.zero;
                }
                else
                {
                    inputVector = normalizedPos;
                    handleRect.anchoredPosition = inputVector * handleRange;
                }
            }
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            inputVector = Vector2.zero;
            if (handleRect != null)
            {
                handleRect.anchoredPosition = Vector2.zero;
            }
        }

        public void ResetJoystick()
        {
            inputVector = Vector2.zero;
            if (handleRect != null)
            {
                handleRect.anchoredPosition = Vector2.zero;
            }
        }
    }
}
