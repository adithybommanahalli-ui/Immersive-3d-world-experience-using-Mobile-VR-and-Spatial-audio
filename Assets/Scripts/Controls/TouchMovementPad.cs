using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace MobileControls
{
    /// <summary>
    /// Left-side touch movement pad for Touch & Drag exploration mode.
    /// Touch anywhere on the left half of the screen and drag in any direction
    /// to walk forward, backward, left, or right. Releasing stops movement.
    /// Operates without requiring a fixed virtual joystick graphic.
    /// </summary>
    [RequireComponent(typeof(Image))]
    public class TouchMovementPad : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        [Header("Target Player")]
        [SerializeField] private PlayerExplorationController playerController;

        [Header("Drag Calibration")]
        [Tooltip("Distance in reference pixels for maximum move speed.")]
        [SerializeField] private float maxDragDistance = 90f;

        [Tooltip("Deadzone radius in reference pixels to avoid micro-movements.")]
        [SerializeField] private float deadzone = 10f;

        [Header("Touch Indicator")]
        [SerializeField] private RectTransform touchIndicator;

        [Header("State")]
        public bool isEnabled = true;

        private int activePointerId = -1;
        private Vector2 originPos;
        private Vector2 currentInput = Vector2.zero;

        public void Initialize(PlayerExplorationController controller, RectTransform indicator = null)
        {
            playerController = controller;
            touchIndicator = indicator;
        }

        private void Start()
        {
            if (playerController == null)
                playerController = FindAnyObjectByType<PlayerExplorationController>();

            var img = GetComponent<Image>();
            if (img != null)
            {
                img.color = new Color(0f, 0f, 0f, 0f);
                img.raycastTarget = true;
            }

            if (touchIndicator != null)
                touchIndicator.gameObject.SetActive(false);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!isEnabled) return;
            // Only accept touches on the left half of the screen
            if (eventData.position.x > Screen.width * 0.5f) return;

            if (activePointerId == -1)
            {
                activePointerId = eventData.pointerId;
                originPos = eventData.position;

                if (touchIndicator != null)
                {
                    touchIndicator.position = originPos;
                    touchIndicator.gameObject.SetActive(true);
                }
            }
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!isEnabled || eventData.pointerId != activePointerId) return;

            Vector2 delta = eventData.position - originPos;
            float dist = delta.magnitude;

            if (dist < deadzone)
            {
                currentInput = Vector2.zero;
            }
            else
            {
                float clamped = Mathf.Clamp01((dist - deadzone) / (maxDragDistance - deadzone));
                currentInput = delta.normalized * clamped;
            }

            if (touchIndicator != null)
            {
                Vector2 indicatorOffset = Vector2.ClampMagnitude(delta, maxDragDistance);
                touchIndicator.position = originPos + indicatorOffset;
            }

            if (playerController != null)
            {
                playerController.SetMoveInput(currentInput);
            }
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId == activePointerId)
            {
                activePointerId = -1;
                currentInput = Vector2.zero;

                if (playerController != null)
                {
                    playerController.SetMoveInput(Vector2.zero);
                }

                if (touchIndicator != null)
                {
                    touchIndicator.gameObject.SetActive(false);
                }
            }
        }

        private void OnDisable()
        {
            activePointerId = -1;
            currentInput = Vector2.zero;
            if (playerController != null)
            {
                playerController.SetMoveInput(Vector2.zero);
            }
            if (touchIndicator != null)
            {
                touchIndicator.gameObject.SetActive(false);
            }
        }
    }
}
