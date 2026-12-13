using UnityEngine;

namespace MobileControls
{
    /// <summary>
    /// First-person exploration controller with full physics:
    /// - Gravity: accelerates downward when airborne
    /// - Sprint: 2× speed when sprint button held
    /// - Jump: applies upward impulse when grounded
    /// - Ground snapping: prevents hovering over small bumps
    ///
    /// Control Scheme support:
    ///   Joystick Mode: reads VirtualJoystick for movement, TouchLookController for look
    ///   Touch & Drag Mode: reads VirtualJoystick for movement, TouchDragController for look
    ///   (look controllers are managed by ControlSchemeManager)
    ///
    /// Uses Unity New Input System for keyboard fallback in Editor.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerExplorationController : MonoBehaviour
    {
        [Header("Movement Settings")]
        [Tooltip("Walking speed in m/s.")]
        [SerializeField] private float walkSpeed = 4.5f;

        [Tooltip("Sprint speed in m/s (held by Sprint button or Left Shift in Editor).")]
        [SerializeField] private float sprintSpeed = 10f;

        [Tooltip("Jump force (upward velocity applied on jump).")]
        [SerializeField] private float jumpForce = 6f;

        [Tooltip("Gravity acceleration when airborne (negative = downward).")]
        [SerializeField] private float gravity = -20f;

        [Tooltip("Small constant downward push to keep player grounded on slopes.")]
        [SerializeField] private float groundedGravity = -2f;

        [Header("Ground Detection")]
        [Tooltip("Raycast distance below player to look for ground.")]
        [SerializeField] private float groundCheckDistance = 3.0f;

        [Tooltip("Layers to consider as ground. Leave as Everything.")]
        [SerializeField] private LayerMask groundLayers = ~0;

        [Tooltip("Height above player pivot that the raycast starts (should match CC center.y).")]
        [SerializeField] private float raycastOriginY = 0.9f;

        [Header("References")]
        [Tooltip("Virtual joystick providing movement direction.")]
        [SerializeField] private VirtualJoystick joystick;

        [Tooltip("The CharacterController handling movement and collision.")]
        [SerializeField] private CharacterController controller;

        [Header("State")]
        [Tooltip("Whether movement input is currently enabled.")]
        public bool isEnabled = true;

        // Physics state
        private float verticalVelocity = 0f;
        private bool wasGrounded = false;

        // Sprint/Jump input flags set by UI buttons
        private bool sprintHeld = false;
        private bool jumpRequested = false;
        private Vector2 directMoveInput = Vector2.zero;

        // Computed current move speed
        public bool IsSprintToggled { get; private set; }
        private bool keyboardSprintHeld;
        private float CurrentSpeed => IsSprintToggled || sprintHeld || keyboardSprintHeld ? sprintSpeed : walkSpeed;

        public void ToggleSprint()
        {
            IsSprintToggled = !IsSprintToggled;
        }

        private void Awake()
        {
            if (controller == null)
                controller = GetComponent<CharacterController>();

            EnsureShadowCaster();
        }

        /// <summary>
        /// Dynamically attaches a ShadowsOnly capsule mesh to cast real-time shadows
        /// onto the environment without rendering in the first-person camera or modifying serialized scene files.
        /// </summary>
        private void EnsureShadowCaster()
        {
            Transform existing = transform.Find("ShadowCasterBody");
            if (existing != null) return;

            GameObject caster = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            caster.name = "ShadowCasterBody";
            caster.transform.SetParent(transform, false);

            Vector3 center = (controller != null) ? controller.center : new Vector3(0f, 0.9f, 0f);
            float h = (controller != null) ? controller.height : 1.8f;
            float r = (controller != null) ? controller.radius : 0.35f;

            caster.transform.localPosition = center;
            caster.transform.localRotation = Quaternion.identity;
            caster.transform.localScale = new Vector3(r * 2f, h * 0.5f, r * 2f);

            // Strip collider so it never interferes with character physics
            Collider col = caster.GetComponent<Collider>();
            if (col != null) Destroy(col);

            // Cast dynamic shadow without drawing geometry into the player's view
            MeshRenderer mr = caster.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
                mr.receiveShadows = false;
            }
        }

        private void Update()
        {
            if (!isEnabled || controller == null)
            {
                verticalVelocity = 0f;
                return;
            }

            Vector2 input = GetMovementInput();
            input = Vector2.ClampMagnitude(input, 1f);

            // Horizontal movement in the direction the player faces
            Vector3 moveDirection = transform.right * input.x + transform.forward * input.y;

            // ── Ground detection ───────────────────────────────────────────────
            bool isGrounded = IsGrounded(out float groundY);

            if (isGrounded)
            {
                // Prevent accumulation of downward velocity while grounded
                if (verticalVelocity < 0f)
                    verticalVelocity = groundedGravity;

                // ── Intelligent Stair & Step Climbing Assist ──────────────────────
                // Allows effortless traversal up steep castle stairs and steps
                if (input.sqrMagnitude > 0.01f && moveDirection.sqrMagnitude > 0.001f)
                {
                    Vector3 forwardDir = moveDirection.normalized;
                    float stepSearchDist = controller.radius + 0.35f;

                    // 1. Detect step face at foot level (0.15m above player base)
                    Vector3 lowOrigin = transform.position + Vector3.up * 0.15f;
                    if (Physics.Raycast(lowOrigin, forwardDir, out RaycastHit stepHit, stepSearchDist, groundLayers, QueryTriggerInteraction.Ignore))
                    {
                        if (stepHit.collider != controller && !stepHit.collider.transform.IsChildOf(transform))
                        {
                            // 2. Cast downward onto the step top from above the step
                            float maxStepHeight = 0.65f;
                            Vector3 stepTestPos = stepHit.point + forwardDir * 0.15f;
                            Vector3 highOrigin = new Vector3(stepTestPos.x, transform.position.y + maxStepHeight, stepTestPos.z);

                            if (Physics.Raycast(highOrigin, Vector3.down, out RaycastHit topHit, maxStepHeight - 0.03f, groundLayers, QueryTriggerInteraction.Ignore))
                            {
                                if (topHit.collider != controller && !topHit.collider.transform.IsChildOf(transform))
                                {
                                    // Verify the step surface is walkable (slope <= 60 degrees)
                                    if (topHit.normal.y > 0.5f)
                                    {
                                        float heightDelta = topHit.point.y - transform.position.y;
                                        if (heightDelta > 0.02f && heightDelta <= maxStepHeight)
                                        {
                                            // Check headroom
                                            Vector3 headCheckPos = topHit.point + Vector3.up * 0.1f;
                                            if (!Physics.Raycast(headCheckPos, Vector3.up, controller.height - 0.2f, groundLayers, QueryTriggerInteraction.Ignore))
                                            {
                                                float targetLift = Mathf.Clamp(heightDelta / Mathf.Max(Time.deltaTime, 0.016f) * 0.6f, CurrentSpeed * 0.8f, 7.0f);
                                                if (verticalVelocity < targetLift)
                                                    verticalVelocity = targetLift;
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }
                }

                // Handle jump — only when grounded
                if (jumpRequested)
                {
                    verticalVelocity = jumpForce;
                    jumpRequested = false;
                }
            }
            else
            {
                // Apply gravity while airborne
                verticalVelocity += gravity * Time.deltaTime;
                // Terminal velocity cap
                verticalVelocity = Mathf.Max(verticalVelocity, -30f);
                // Cannot jump in mid-air
                jumpRequested = false;
            }

            wasGrounded = isGrounded;

            // Combine horizontal + vertical movement
            Vector3 velocity = (moveDirection * CurrentSpeed) + (Vector3.up * verticalVelocity);
            controller.Move(velocity * Time.deltaTime);
        }

        // ── Ground Detection ────────────────────────────────────────────────────

        /// <summary>
        /// Raycast downward from the player's center to detect ground.
        /// Returns true if ground is within groundCheckDistance.
        /// </summary>
        private bool IsGrounded(out float groundY)
        {
            groundY = transform.position.y - controller.height; // safe fallback

            // Start raycast at CC center level
            Vector3 origin = transform.position + Vector3.up * raycastOriginY;
            float checkDist = raycastOriginY + groundCheckDistance;

            RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, checkDist, groundLayers, QueryTriggerInteraction.Ignore);
            float bestFeetDiff = float.MaxValue;
            bool foundGround = false;

            for (int i = 0; i < hits.Length; i++)
            {
                var hit = hits[i];
                if (hit.collider == null || hit.collider == controller || hit.collider.transform.IsChildOf(transform))
                    continue;

                float feetY = transform.position.y;
                float diff = feetY - hit.point.y;
                if (diff < bestFeetDiff)
                {
                    bestFeetDiff = diff;
                    groundY = hit.point.y;
                    if (diff <= (controller.skinWidth + 0.45f))
                    {
                        foundGround = true;
                    }
                }
            }

            if (foundGround) return true;

            // Built-in CharacterController grounded flag as fallback
            return controller.isGrounded;
        }

        // ── Input Reading ───────────────────────────────────────────────────────

        private Vector2 GetMovementInput()
        {
            keyboardSprintHeld = false;
            Vector2 input = directMoveInput;

            if (joystick != null && joystick.gameObject.activeInHierarchy)
            {
                input = joystick.InputVector;
            }

#if UNITY_EDITOR || UNITY_STANDALONE
            // Keyboard fallback in Editor / PC builds
            if (input.sqrMagnitude < 0.01f && UnityEngine.InputSystem.Keyboard.current != null)
            {
                var kb = UnityEngine.InputSystem.Keyboard.current;
                float h = 0f, v = 0f;

                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed)  h -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) h += 1f;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed)    v += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed)  v -= 1f;

                // Keyboard sprint with Left Shift (press to sprint, release to walk)
                keyboardSprintHeld = kb.leftShiftKey.isPressed;

                if (Mathf.Abs(h) > 0.01f || Mathf.Abs(v) > 0.01f)
                    input = new Vector2(h, v);
            }

            // Keyboard jump with Space
            if (UnityEngine.InputSystem.Keyboard.current != null &&
                UnityEngine.InputSystem.Keyboard.current.spaceKey.wasPressedThisFrame)
            {
                jumpRequested = true;
            }
#endif
            return input;
        }

        // ── UI Button Callbacks ─────────────────────────────────────────────────
        // These are called by UI Button events in the Inspector.

        /// <summary>
        /// Called by the Sprint button PointerDown event.
        /// </summary>
        public void OnSprintDown()
        {
            sprintHeld = true;
        }

        /// <summary>
        /// Called by the Sprint button PointerUp event.
        /// </summary>
        public void OnSprintUp()
        {
            sprintHeld = false;
        }

        /// <summary>
        /// Called by the Jump button Click event.
        /// </summary>
        public void OnJump()
        {
            jumpRequested = true;
        }

        // ── Public API ──────────────────────────────────────────────────────────

        /// <summary>
        /// Directly set movement input vector (used by Touch & Drag movement pad).
        /// </summary>
        public void SetMoveInput(Vector2 move)
        {
            directMoveInput = move;
        }

        /// <summary>
        /// Assign the active virtual joystick (called by HUD builder).
        /// </summary>
        public void SetJoystick(VirtualJoystick vJoy)
        {
            joystick = vJoy;
        }

        /// <summary>
        /// Override walk speed at runtime.
        /// </summary>
        public void SetSpeed(float newSpeed)
        {
            walkSpeed = Mathf.Max(0.1f, newSpeed);
        }

        /// <summary>
        /// Reset vertical velocity (call after teleporting player to prevent fall-through).
        /// </summary>
        public void ResetVerticalVelocity()
        {
            verticalVelocity = 0f;
        }
    }
}
