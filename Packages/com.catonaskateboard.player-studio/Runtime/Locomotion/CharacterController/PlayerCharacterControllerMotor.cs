using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Moves the player for walking, jumping, crouching, and floating through one CharacterController.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Player Studio/Character Controller Motor")]
    public sealed class PlayerCharacterControllerMotor : MonoBehaviour
    {
        #region Serialized Fields

        [Header("Connection")]
        [Tooltip("Player Host on this object. It needs a Character Controller binding and a Locomotion preset.")]
        [SerializeField]
        private PlayerHost host;

        [Tooltip("Input bridge for the same Host. Supplies movement, Jump, and Crouch.")]
        [SerializeField]
        private PlayerInputBridge input;

        #endregion

        #region Runtime State

        private PlayerLocomotionSettings settings;
        private CharacterController controller;
        private PlayerCameraRig cameraRig;
        private Vector3 requestedVelocity;
        private Vector3 actualVelocity;
        private PlayerJumpState jumpState;
        private readonly PlayerCrouchState crouch = new PlayerCrouchState();
        private readonly PlayerAudioMotion audio = new PlayerAudioMotion();
        private readonly PlayerFloatingMotion floating = new PlayerFloatingMotion();
        private float walkingStepOffset;
        private Vector3 moveVelocity;
        private bool wasGrounded;
        private float verticalVelocity;
        private CollisionFlags collisions;
        private bool initialized;
        private bool hasStarted;
        private bool reportedInvalidInput;
        private string initializationWarning = string.Empty;

        #endregion

        #region Properties

        /// <summary>Horizontal velocity requested before the controller hits anything.</summary>
        public Vector3 RequestedVelocity => requestedVelocity;

        /// <summary>Velocity measured from the distance the controller actually moved.</summary>
        public Vector3 ActualVelocity => actualVelocity;

        /// <summary>Whether the last move hit below while the player was level or falling.</summary>
        public bool IsGrounded => (collisions & CollisionFlags.Below) != 0 && verticalVelocity <= 0f;

        /// <summary>Collision directions reported by the last controller move.</summary>
        public CollisionFlags Collisions => collisions;

        /// <summary>Vertical velocity used for jumps, falls, and floating.</summary>
        public float VerticalVelocity => verticalVelocity;

        /// <summary>Whether the native capsule is currently below its standing height.</summary>
        public bool IsCrouched => crouch.Active;
        /// <summary>Local vertical camera offset supplied by the current posture.</summary>
        public float CrouchCameraOffset => crouch.CameraOffset;

        /// <summary>Most recent initialization issue, available for Editor diagnostics.</summary>
        public string InitializationWarning => initializationWarning;
        /// <summary>Whether at least one source is keeping the player in floating movement.</summary>
        public bool IsGravitySuspended => floating.Active;

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Starts the motor after the Player Host sets up the capsule.</summary>
        private void Start()
        {
            hasStarted = true;
            InitializeAndReport();
        }

        /// <summary>Reloads the motor settings when it is enabled again after Start.</summary>
        private void OnEnable()
        {
            // Let Start handle the first activation so the host can initialize first.
            if (hasStarted)
                InitializeAndReport();
        }

        /// <summary>Clears motor state and puts the controller back in its standing setup.</summary>
        private void OnDisable()
        {
            initialized = false;
            RestoreStepOffset();
            crouch.Restore();
            floating.Reset();
            ResetMotion();
        }

        /// <summary>Reads cached input, combines movement axes, and moves the controller once.</summary>
        private void Update()
        {
            if (!initialized)
                return;
            if (Time.deltaTime <= 0f)
            {
                // Discard button presses made while movement is paused.
                input?.ConsumeJump();
                input?.ConsumeCrouch();
                jumpState.Reset();
                return;
            }
            if (controller == null || !controller.enabled)
            {
                ResetMotion();
                return;
            }

            // Stop movement on invalid input and warn once until it becomes valid again.
            Vector2 command = input != null ? input.Movement : Vector2.zero;
            if (!float.IsFinite(command.x) || !float.IsFinite(command.y))
            {
                ResetMotion();
                if (!reportedInvalidInput)
                    Debug.LogWarning("Movement input must contain finite values. The motor is paused until valid input returns.", this);
                reportedInvalidInput = true;
                return;
            }

            reportedInvalidInput = false;
            // Update posture before checking jump permission and applying move speed.
            crouch.Tick(input != null ? input.ConsumeCrouch() : default, Time.deltaTime);
            if (floating.Active && controller.stepOffset > 0f)
                controller.stepOffset = 0f;
            PlayerButtonSignal jump = input != null ? input.ConsumeJump() : default;
            if (!jump.IsActive || jump.Interrupted)
                jumpState.Reset();
            if (!floating.Active && crouch.CanJump && jump.IsActive && jumpState.TryStart(jump.Pressed, IsGrounded, Time.timeAsDouble, settings.Jump))
                verticalVelocity = settings.Jump.LaunchSpeed;

            // Convert local input to world direction before changing velocity.
            if (cameraRig != null && cameraRig.Host == host && cameraRig.MovementFrame != PlayerMovementFrame.World)
            {
                Quaternion frame = cameraRig.MovementFrame == PlayerMovementFrame.Camera ? cameraRig.Heading
                    : Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
                Vector3 world = frame * new Vector3(command.x, 0f, command.y);
                command = new Vector2(world.x, world.z);
            }
            Vector3 displacement;
            // Floating controls replace walking and gravity until the last field releases.
            if (floating.Active)
            {
                Vector3 direction = new Vector3(command.x, 0f, command.y);
                if (floating.Settings.FollowCameraPitch && cameraRig != null && cameraRig.View != null)
                    direction = cameraRig.View.transform.rotation * new Vector3(input.Movement.x, 0f, input.Movement.y);
                displacement = floating.Advance(direction, jump, Time.deltaTime);
                requestedVelocity = new Vector3(floating.Velocity.x, 0f, floating.Velocity.z);
                verticalVelocity = floating.Velocity.y;
            }
            else
            {
                displacement = PlayerPlanarMotion.Advance(ref requestedVelocity, command * crouch.Speed, settings, Time.deltaTime);
                displacement.y = PlayerVerticalMotion.Advance(ref verticalVelocity, IsGrounded, settings.Gravity, Time.deltaTime);
            }
            actualVelocity = Vector3.zero;
            wasGrounded = IsGrounded;
            collisions = CollisionFlags.None;
            if (!float.IsFinite(displacement.x) || !float.IsFinite(displacement.y) || !float.IsFinite(displacement.z))
            {
                initializationWarning = "Movement exceeded the supported numeric range. Review the preset and explicitly reinitialize the motor.";
                initialized = false;
                ResetMotion();
                Debug.LogWarning(initializationWarning, this);
                return;
            }

            if (displacement.Equals(Vector3.zero))
            {
                // Use the last ground contact to finish a walk when there is no new move.
                audio.Tick(Vector3.zero, !floating.Active && wasGrounded, headTilt: false);
                return;
            }

            // Measure actual movement after the controller resolves contacts.
            Vector3 previousPosition = transform.position;
            moveVelocity = displacement / Time.deltaTime;
            collisions = controller.Move(displacement);
            if (floating.Active)
                verticalVelocity = floating.Velocity.y;
            else if (IsGrounded || ((collisions & CollisionFlags.Above) != 0 && verticalVelocity > 0f))
                verticalVelocity = 0f;
            actualVelocity = (transform.position - previousPosition) / Time.deltaTime;
            audio.Tick(actualVelocity, !floating.Active && IsGrounded, cameraRig != null && cameraRig.HeadTiltActive);
        }

        #endregion

        #region Configuration

        /// <summary>Starts or restarts the motor and logs the setup warning if it fails.</summary>
        private void InitializeAndReport()
        {
            if (!TryInitialize(out string warning))
                Debug.LogWarning(warning, this);
        }

        /// <summary>Reads current settings and starts from rest after setup or respawn.</summary>
        /// <param name="warning">Explains the first missing connection or invalid setting.</param>
        /// <returns>True when the motor is ready to move during Play.</returns>
        public bool TryInitialize(out string warning)
        {
            RestoreStepOffset();
            crouch.Restore();
            floating.Reset();
            ResetMotion();
            initialized = false;
            warning = string.Empty;
            if (!Application.isPlaying || !isActiveAndEnabled || host == null || host.gameObject != gameObject
                || host.BodyBinding != PlayerBodyBinding.CharacterController || host.BodyController == null
                || input == null || input.Host != host || host.MasterPreset == null || host.MasterPreset.LocomotionPreset == null)
                warning = "Connect this root's native Player Host, its Input Bridge and a Locomotion preset before starting the motor.";
            else if (host.TryGetBodySettings(out _, out warning)
                && host.MasterPreset.LocomotionPreset.TryGetSettings(out settings, out warning))
            {
                // Enabled jump and crouch each need their own Button action mapping.
                if (settings.Jump.Enabled && (host.MasterPreset.InputPreset == null
                    || !host.MasterPreset.InputPreset.TryGetJumpId(out System.Guid jumpId, out warning)
                    || jumpId == System.Guid.Empty))
                    warning = "Enable Jump only after assigning a Button action to the Input preset's Jump field.";
                else if (host.MasterPreset.LocomotionPreset.Crouch.Enabled && (host.MasterPreset.InputPreset == null
                    || !host.MasterPreset.InputPreset.TryGetCrouchId(out System.Guid crouchId, out warning) || crouchId == System.Guid.Empty))
                    warning = "Enable Crouch only after assigning its Button action in the Input preset.";
                else if (crouch.Bind(host.BodyController, host.MasterPreset.LocomotionPreset.Crouch, out warning))
                {
                    controller = host.BodyController;
                    // Find the rig once. It supplies movement heading and head-tilt timing.
                    cameraRig = GetComponent<PlayerCameraRig>();
                    audio.Bind(host.MasterPreset.LocomotionPreset.Audio, transform);
                    initialized = true;
                }
            }

            initializationWarning = warning;
            return initialized;
        }

        #endregion

        #region Audio

        /// <summary>Plays a step when the camera's Head Tilt reaches its step phase.</summary>
        internal void PlayFootstep()
        {
            if (initialized && isActiveAndEnabled && !floating.Active)
                audio.Step();
        }

        /// <summary>Handles pushes, floating collisions, and impact audio from a controller hit.</summary>
        /// <param name="hit">Actual controller contact.</param>
        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if (floating.Active)
                floating.Contact(hit.normal, hit.rigidbody);
            else
                PlayerSuspendedBodyPush.TryPush(hit.rigidbody, hit.normal, ref moveVelocity);
            // Audio uses the contact-time velocity instead of the final measured move.
            if (initialized)
                audio.Contact(hit, moveVelocity, wasGrounded);
        }

        #endregion

        #region Motion State

        /// <summary>Starts or extends floating movement for a gravity effect.</summary>
        /// <param name="owner">Field or pulse that will release the suspension.</param>
        /// <param name="configuration">Floating mass, damping, controls, and contact settings.</param>
        /// <param name="force">World impulse for zero duration, otherwise world acceleration.</param>
        /// <param name="duration">Sustained-force seconds; zero applies one impulse.</param>
        /// <returns>True when the motor added the suspension source.</returns>
        public bool SuspendGravity(Object owner, PlayerFloatSettings configuration, Vector3 force, float duration)
        {
            if (!initialized || !isActiveAndEnabled || controller == null || !controller.enabled || owner == null
                || configuration == null || !configuration.TryValidate(out _) || !float.IsFinite(duration) || duration < 0f
                || !float.IsFinite(force.x) || !float.IsFinite(force.y) || !float.IsFinite(force.z))
                return false;
            Vector3 initial = actualVelocity;
            if (IsGrounded)
                initial.y = 0f;
            jumpState.Reset();
            if (!floating.Active)
            {
                // Keep the walking step height so normal movement can restore it later.
                walkingStepOffset = controller.stepOffset;
                controller.stepOffset = 0f;
            }
            return floating.Acquire(owner, configuration, initial, force, duration);
        }

        /// <summary>Releases one field and resumes normal movement after the last source ends.</summary>
        /// <param name="owner">Source whose pulse has ended or been cancelled.</param>
        public void RestoreGravity(Object owner)
        {
            bool suspended = floating.Active;
            if (!floating.Release(owner, out Vector3 velocity))
                return;
            // Transfer the remaining velocity to walking and gravity, within their limits.
            if (suspended && controller != null)
                controller.stepOffset = Mathf.Min(walkingStepOffset, controller.height - controller.radius * 2f);
            requestedVelocity = new Vector3(velocity.x, 0f, velocity.z);
            verticalVelocity = settings.Gravity.Enabled ? Mathf.Max(-settings.Gravity.TerminalSpeed, velocity.y) : 0f;
            collisions = CollisionFlags.None;
            jumpState.Reset();
        }

        /// <summary>Puts back a valid walking step height before clearing floating state.</summary>
        private void RestoreStepOffset()
        {
            if (floating.Active && controller != null)
                controller.stepOffset = Mathf.Min(walkingStepOffset, controller.height - controller.radius * 2f);
        }

        /// <summary>Clears velocity, cached contacts, and jump input when movement resets.</summary>
        private void ResetMotion()
        {
            audio.ResetSteps();
            jumpState.Reset();
            input?.ConsumeJump();
            verticalVelocity = 0f;
            collisions = CollisionFlags.None;
            requestedVelocity = Vector3.zero;
            actualVelocity = Vector3.zero;
        }

        #endregion

        #endregion
    }
}
