using UnityEngine;
using UnityEngine.InputSystem;
using Subject22.Settings;
using Subject22.Story;

namespace Subject22.Player
{
    /// <summary>
    /// First-person movement for Subject 22 (GDD 3.1): WASD move, mouse look, Left Shift sprint,
    /// Space jump, C crouch, Z go prone (crawl). Sprinting and jumping cost stamina. Falling off an edge puts the
    /// player back on the last stable ground (GDD 3.2 "Falls").
    /// Reads Keyboard/Mouse directly because the project uses the Input System only.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(PlayerStamina))]
    public class FirstPersonController : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("The camera transform, a child of this object. Found automatically if left empty.")]
        [SerializeField] Transform cameraRoot;

        [Header("Look")]
        [Tooltip("Degrees of rotation per pixel of mouse movement.")]
        [SerializeField] float mouseSensitivity = 0.1f;
        [SerializeField] float maxPitch = 85f;

        [Header("Speeds (m/s)")]
        [SerializeField] float walkSpeed = 4f;
        [SerializeField] float sprintSpeed = 7f;
        [SerializeField] float crouchSpeed = 2f;
        [SerializeField] float proneSpeed = 1f;
        [Tooltip("How fast the player reaches the target speed. Higher feels snappier.")]
        [SerializeField] float acceleration = 12f;

        [Header("Jump & gravity")]
        [SerializeField] float jumpHeight = 1.1f;
        [SerializeField] float gravity = -20f;
        [Tooltip("W + Space: a forward jump at least this fast (m/s), kept until landing. Clears ~4 m gaps (stepping stones).")]
        [SerializeField] float frontJumpSpeed = 6f;

        [Header("Crouch")]
        [SerializeField] float standingHeight = 1.8f;
        [SerializeField] float crouchHeight = 1.0f;
        [Tooltip("Camera height above the feet, as a fraction of the capsule height.")]
        [SerializeField] float eyeHeightRatio = 0.95f;
        [SerializeField] float crouchTransitionSpeed = 10f;
        [Tooltip("Off: tap C to toggle crouch. On: hold C to stay crouched.")]
        [SerializeField] bool holdToCrouch;

        [Header("Prone (B9: crawl through the lowest cave gaps)")]
        [Tooltip("Capsule height while prone. Must be at least twice the prone radius.")]
        [SerializeField] float proneHeight = 0.6f;
        [Tooltip("Capsule radius while prone, so narrow gaps fit too. The standing radius is the CharacterController's.")]
        [SerializeField] float proneRadius = 0.28f;

        [Header("Stamina costs")]
        [SerializeField] float sprintDrainPerSecond = 8f;
        [SerializeField] float jumpCost = 5f;

        [Header("Fall recovery")]
        [Tooltip("Falling this far in one drop (from where the player last stood, or let go of a rope) puts them back on the last stable ground.")]
        [SerializeField] float fallRecoveryDrop = 20f;
        [Tooltip("Ground counts as stable only if the ground is also found this far out in four directions.")]
        [SerializeField] float stableGroundProbe = 0.6f;
        [SerializeField] LayerMask groundMask = ~0;

        [Header("Keys (GDD 3.1)")]
        Key sprintKey => GameSettings.KeyOf(GameAction.Sprint);   // Options > Controls
        Key jumpKey => GameSettings.KeyOf(GameAction.Jump);
        Key crouchKey => GameSettings.KeyOf(GameAction.Crouch);
        Key proneKey => GameSettings.KeyOf(GameAction.Prone);

        CharacterController _cc;
        PlayerStamina _stamina;
        Vector3 _horizontalVelocity;
        float _verticalVelocity;
        float _pitch;
        enum Stance { Standing, Crouching, Prone }
        Stance _stance;
        float _standingRadius;
        Vector3 _lastStablePosition;
        float _nextStableCheck;
        // Height the current drop started from: the last frame on the ground, or the last frame another
        // component moved the player (rope, fly, ladder, swim). Falls are measured from here.
        float _fallStartY;

        /// <summary>Set false to block sprinting, e.g. while carrying the spare lens (GDD 3.1).</summary>
        public bool SprintAllowed { get; set; } = true;
        /// <summary>Set false during cutscenes, menus and the Morse minigame.</summary>
        public bool InputEnabled { get; set; } = true;
        public bool IsSprinting { get; private set; }
        public bool IsCrouching => _stance == Stance.Crouching;
        public bool IsProne => _stance == Stance.Prone;
        public bool IsGrounded => _cc.isGrounded;
        /// <summary>
        /// Set true while another component moves the player (vault, ledge climb, ladder, swim).
        /// Mouse look keeps working; walking, gravity, crouch and fall recovery pause.
        /// </summary>
        public bool MovementSuspended { get; set; }
        /// <summary>The last spot with solid ground all around, used to put the player back after a fall.</summary>
        public Vector3 LastStablePosition => _lastStablePosition;

        /// <summary>
        /// Set where a fall or a tired swimmer is put back, without moving the player. For moves that go a long way
        /// down on purpose (roping down into water), which would otherwise count as a fall.
        /// </summary>
        public void SetStableGround(Vector3 position) { _lastStablePosition = position; _fallStartY = transform.position.y; }
        public Vector3 Velocity => _horizontalVelocity + Vector3.up * _verticalVelocity;
        public float StandingHeight => standingHeight;

        /// <summary>Stop all momentum, e.g. when handing back control after a climb.</summary>
        bool _frontJumping;

        public void ClearVelocity()
        {
            _frontJumping = false;
            _horizontalVelocity = Vector3.zero;
            _verticalVelocity = 0f;
        }

        LocationRestrictions _locations;

        void Awake()
        {
            _cc = GetComponent<CharacterController>();
            _stamina = GetComponent<PlayerStamina>();
            if (cameraRoot == null)
            {
                var cam = GetComponentInChildren<Camera>();
                if (cam != null) cameraRoot = cam.transform;
            }
            _standingRadius = _cc.radius;
            _cc.height = standingHeight;
            _cc.center = new Vector3(0f, standingHeight * 0.5f, 0f);
            _lastStablePosition = transform.position;
            _fallStartY = transform.position.y;
            _locations = gameObject.AddComponent<LocationRestrictions>();
        }

        void OnEnable() => LockCursor(true);
        void OnDisable() => LockCursor(false);

        void Update()
        {
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            bool canRead = InputEnabled && keyboard != null && mouse != null;

            if (canRead) HandleCursor(keyboard, mouse);
            bool lookActive = canRead && Cursor.lockState == CursorLockMode.Locked;

            if (lookActive) Look(mouse.delta.ReadValue());
            if (MovementSuspended) { _fallStartY = transform.position.y; return; }
            UpdateStance(canRead && keyboard[crouchKey].wasPressedThisFrame, canRead && keyboard[crouchKey].isPressed,
                         canRead && keyboard[proneKey].wasPressedThisFrame);
            Move(canRead ? ReadMoveInput(keyboard) : Vector2.zero,
                 canRead && keyboard[sprintKey].isPressed,
                 canRead && keyboard[jumpKey].wasPressedThisFrame);
            TrackStableGround();
        }

        /// <summary>
        /// Stand up at once, without the usual headroom check. For moves that take the capsule over
        /// (swimming, ladders, ledges), which always need the full-size body.
        /// </summary>
        public void StandUpNow()
        {
            _stance = Stance.Standing;
            ApplySize(standingHeight, _standingRadius);
            SetEyeHeight(standingHeight * eyeHeightRatio);
        }

        /// <summary>
        /// Lie down at once, without the usual animation. Fly mode uses this so the flying body fits
        /// through the same low gaps as crawling.
        /// </summary>
        public void LieDownNow()
        {
            _stance = Stance.Prone;
            ApplySize(proneHeight, Mathf.Min(proneRadius, proneHeight * 0.5f));
            SetEyeHeight(_cc.height * eyeHeightRatio);
        }

        /// <summary>Get up as far as there is room (stand, else crouch, else stay down), e.g. after landing from fly mode.</summary>
        public void GetUpIfRoom()
        {
            if (_stance == Stance.Standing) return;
            if (Fits(standingHeight, _standingRadius)) _stance = Stance.Standing;
            else if (_stance == Stance.Prone && Fits(crouchHeight, _standingRadius)) _stance = Stance.Crouching;
        }

        void SetEyeHeight(float y)
        {
            if (cameraRoot == null) return;
            var p = cameraRoot.localPosition;
            p.y = y;
            cameraRoot.localPosition = p;
        }

        /// <summary>Move the player instantly, e.g. for fast travel or cutscene hand-off.</summary>
        public void Teleport(Vector3 position, float? yaw = null)
        {
            if (_locations != null && !_locations.CanTeleport(position)) return;
            _cc.enabled = false;
            transform.position = position;
            if (yaw.HasValue) {
                transform.rotation = Quaternion.Euler(0f, yaw.Value, 0f);
                _pitch = 0f;
                if(cameraRoot) cameraRoot.localRotation = Quaternion.identity;
            }
            _cc.enabled = true;
            _horizontalVelocity = Vector3.zero;
            _verticalVelocity = 0f;
            _lastStablePosition = position;
            _fallStartY = position.y;
            if (_locations != null) _locations.Arrived(position);
        }

        static Vector2 ReadMoveInput(Keyboard k)
        {
            var v = new Vector2(
                (GameSettings.Held(GameAction.Right) ? 1f : 0f) - (GameSettings.Held(GameAction.Left) ? 1f : 0f),
                (GameSettings.Held(GameAction.Forward) ? 1f : 0f) - (GameSettings.Held(GameAction.Back) ? 1f : 0f));
            return v.sqrMagnitude > 1f ? v.normalized : v;
        }

        void HandleCursor(Keyboard keyboard, Mouse mouse)
        {
            if (keyboard[Key.Escape].wasPressedThisFrame) LockCursor(false);
            else if (Cursor.lockState != CursorLockMode.Locked && mouse.leftButton.wasPressedThisFrame) LockCursor(true);
        }

        static void LockCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        void Look(Vector2 mouseDelta)
        {
            float sens = mouseSensitivity * GameSettings.Sensitivity;
            transform.Rotate(0f, mouseDelta.x * sens, 0f, Space.Self);
            _pitch = Mathf.Clamp(_pitch - mouseDelta.y * sens, -maxPitch, maxPitch);
            if (cameraRoot != null) cameraRoot.localRotation = Quaternion.Euler(_pitch, 0f, CameraRoll);
        }

        /// <summary>Head tilt in degrees (the swim sway). Applied with the look each frame.</summary>
        public float CameraRoll { get; set; }

        /// <summary>Turn the view towards a point, <paramref name="rate"/> of the way per second (a forced glance).</summary>
        public void LookToward(Vector3 point, float rate)
        {
            var to = point - (cameraRoot != null ? cameraRoot.position : transform.position);
            var flat = new Vector3(to.x, 0f, to.z);
            if (flat.sqrMagnitude < 1e-4f) return;
            float k = Mathf.Min(1f, rate * Time.deltaTime);
            float yaw = Mathf.DeltaAngle(transform.eulerAngles.y, Quaternion.LookRotation(flat).eulerAngles.y);
            transform.Rotate(0f, yaw * k, 0f, Space.World);
            float wantPitch = Mathf.Clamp(-Mathf.Atan2(to.y, flat.magnitude) * Mathf.Rad2Deg, -maxPitch, maxPitch);
            _pitch = Mathf.Lerp(_pitch, wantPitch, k);
            if (cameraRoot != null) cameraRoot.localRotation = Quaternion.Euler(_pitch, 0f, CameraRoll);
        }

        void Move(Vector2 input, bool sprintHeld, bool jumpPressed)
        {
            bool grounded = _cc.isGrounded;
            bool moving = input.sqrMagnitude > 0.01f;

            IsSprinting = sprintHeld && moving && input.y > 0f && grounded && _stance == Stance.Standing
                          && SprintAllowed && !_stamina.IsExhausted && _stamina.Current > 0f;
            if (IsSprinting) _stamina.Drain(sprintDrainPerSecond * Time.deltaTime);

            float targetSpeed = _stance == Stance.Prone ? proneSpeed
                              : _stance == Stance.Crouching ? crouchSpeed
                              : IsSprinting ? sprintSpeed : walkSpeed;
            if (grounded) _frontJumping = false;
            if (_frontJumping && input.y > 0f) targetSpeed = Mathf.Max(targetSpeed, frontJumpSpeed); // keep the leap's speed in the air
            Vector3 wish = (transform.right * input.x + transform.forward * input.y) * targetSpeed;
            // Less control in the air so jumps keep their arc.
            float accel = grounded ? acceleration : acceleration * 0.3f;
            _horizontalVelocity = Vector3.MoveTowards(_horizontalVelocity, wish, accel * targetSpeed * Time.deltaTime);

            if (grounded && _verticalVelocity < 0f) _verticalVelocity = -2f; // keeps the controller snapped to slopes
            if (jumpPressed && grounded && _stance == Stance.Standing && _stamina.TrySpend(jumpCost))
            {
                _verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
                // W + Space is a front jump: a forward leap, not just the walking speed carried up.
                if (input.y > 0.5f)
                {
                    _frontJumping = true;
                    Vector3 fwd = transform.forward * Mathf.Max(frontJumpSpeed, Vector3.Dot(_horizontalVelocity, transform.forward));
                    _horizontalVelocity = fwd + transform.right * Vector3.Dot(_horizontalVelocity, transform.right);
                }
            }
            _verticalVelocity += gravity * Time.deltaTime;

            _cc.Move((_horizontalVelocity + Vector3.up * _verticalVelocity) * Time.deltaTime);
        }

        void UpdateStance(bool crouchPressed, bool crouchHeld, bool pronePressed)
        {
            Stance want = _stance;
            if (pronePressed)
                want = _stance == Stance.Prone ? Stance.Standing : Stance.Prone;          // Z: lie down / get up
            else if (crouchPressed && _stance == Stance.Prone)
                want = Stance.Crouching;                                                   // C while prone: up to a crouch
            else if (_stance != Stance.Prone)
                want = (holdToCrouch ? crouchHeld : (crouchPressed ? _stance != Stance.Crouching : _stance == Stance.Crouching))
                    ? Stance.Crouching : Stance.Standing;

            // Getting up needs room: if standing doesn't fit, try a crouch; if that doesn't fit either, stay down.
            if (want == Stance.Standing && _stance != Stance.Standing && !Fits(standingHeight, _standingRadius))
                want = Stance.Crouching;
            if (want == Stance.Crouching && _stance == Stance.Prone && !Fits(crouchHeight, _standingRadius))
                want = Stance.Prone;
            _stance = want;

            float targetHeight = _stance == Stance.Prone ? proneHeight : _stance == Stance.Crouching ? crouchHeight : standingHeight;
            float targetRadius = _stance == Stance.Prone ? Mathf.Min(proneRadius, proneHeight * 0.5f) : _standingRadius;
            float h = Mathf.MoveTowards(_cc.height, targetHeight, crouchTransitionSpeed * Time.deltaTime);
            float r = Mathf.MoveTowards(_cc.radius, targetRadius, crouchTransitionSpeed * 0.5f * Time.deltaTime);
            ApplySize(h, r);
            if (cameraRoot != null)
            {
                var p = cameraRoot.localPosition;
                p.y = Mathf.Lerp(p.y, h * eyeHeightRatio, crouchTransitionSpeed * Time.deltaTime);
                cameraRoot.localPosition = p;
            }
        }

        void ApplySize(float height, float radius)
        {
            _cc.radius = radius;
            _cc.height = Mathf.Max(height, radius * 2f);
            _cc.center = new Vector3(0f, _cc.height * 0.5f, 0f);
        }

        /// <summary>True if there is room above the current head to grow to this height (same check as the old crouch headroom).</summary>
        bool Fits(float height, float radius)
        {
            // Cast up from the current head. A cast that starts inside the player's own capsule ignores it.
            float r = radius * 0.9f;
            Vector3 head = transform.position + Vector3.up * Mathf.Max(_cc.height - r, r);
            float distance = height - _cc.height + 0.05f;
            return distance <= 0f || !Physics.SphereCast(head, r, Vector3.up, out _, distance, groundMask, QueryTriggerInteraction.Ignore);
        }

        void TrackStableGround()
        {
            // A long drop in one go (off a cliff) puts the player back. Measured from where this drop began, not
            // from the last stable spot, so walking down a long slope, roping down or landing from fly mode
            // far below the last stable spot doesn't count as a fall.
            if (transform.position.y < _fallStartY - fallRecoveryDrop)
            {
                Teleport(_lastStablePosition);
                return;
            }
            if (_cc.isGrounded) _fallStartY = transform.position.y;
            if (!_cc.isGrounded || Time.time < _nextStableCheck) return;
            _nextStableCheck = Time.time + 0.25f;

            Vector3 origin = transform.position + Vector3.up * 0.5f;
            Vector3[] offsets = { Vector3.forward, Vector3.back, Vector3.left, Vector3.right };
            foreach (var o in offsets)
                if (!Physics.Raycast(origin + o * stableGroundProbe, Vector3.down, 1.5f, groundMask, QueryTriggerInteraction.Ignore))
                    return; // near an edge: don't save this spot
            _lastStablePosition = transform.position;
        }
    }
}
