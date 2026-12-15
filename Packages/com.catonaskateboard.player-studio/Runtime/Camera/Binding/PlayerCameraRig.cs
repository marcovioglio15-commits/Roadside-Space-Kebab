using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Moves the assigned camera, reads its look input and applies the player's view settings.</summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-100)]
    [AddComponentMenu("Player Studio/Player Camera Rig")]
    public sealed class PlayerCameraRig : MonoBehaviour
    {
        #region Serialized Fields

        [Header("Connection")]
        [Tooltip("Player Host on this object. Its master preset supplies the camera settings.")]
        [SerializeField]
        private PlayerHost host;

        [Tooltip("Camera moved by the rig. Keep it outside the parent chain of the player root and focus target.")]
        [SerializeField]
        private Camera view;

        [Tooltip("PlayerInput that supplies the look and cursor actions.")]
        [SerializeField]
        private PlayerInput input;

        [Header("Targets")]
        [Tooltip("Camera focus anchor. Leave empty to apply the target offset from the player root.")]
        [SerializeField]
        private Transform target;

        [Tooltip("Player model to turn with movement or hide from its first-person view.")]
        [SerializeField]
        private Transform model;

        [Tooltip("Motor that supplies actual movement for model facing, crouch offset and first-person steps.")]
        [SerializeField]
        private PlayerCharacterControllerMotor motor;

        #endregion

        #region State

        private readonly PlayerCameraInput commands = new PlayerCameraInput();
        private readonly PlayerCameraObstacle obstacles = new PlayerCameraObstacle();
        private readonly PlayerCameraVisibility visibility = new PlayerCameraVisibility();
        private PlayerCameraSettings settings;
        private Quaternion authoredModelRotation;
        private Transform capturedModel;
        private float initialHeading;
        private Vector2 angles;
        private PlayerCameraLookState look;
        private PlayerCameraFollowState follow;
        private PlayerHeadTiltMotion headTilt;
        private Quaternion orbit;
        private bool initialized;
        private bool hasStarted;
        private bool capturesCursor;
        private bool ownsCursor;
        private bool inputFocused = true;
        private bool previousVisible;
        private CursorLockMode previousLock;
        private string initializationWarning = string.Empty;

        #endregion

        #region Properties

        /// <summary>Player model used for visual facing and first-person hiding.</summary>
        public Transform Model => model;


        /// <summary>Player that owns this camera configuration.</summary>
        public PlayerHost Host => host;
        /// <summary>Camera moved during Play and updated when the editor applies a preset.</summary>
        public Camera View => view;
        /// <summary>Whether this camera currently supplies grounded footstep cadence.</summary>
        public bool HeadTiltActive => initialized && isActiveAndEnabled && view != null && view.isActiveAndEnabled
            && settings.Mode == PlayerCameraMode.FirstPerson && settings.HeadTilt.Enabled;
        /// <summary>Focus anchor, or null to use the player root.</summary>
        public Transform Target => target;
        /// <summary>The movement frame captured at activation.</summary>
        public PlayerMovementFrame MovementFrame => initialized ? settings.MovementFrame : PlayerMovementFrame.World;
        /// <summary>Camera yaw used for view-relative movement and model facing.</summary>
        public Quaternion Heading => Quaternion.Euler(0f, settings.Mode == PlayerCameraMode.Fixed && view != null
            ? view.transform.eulerAngles.y : settings.Mode == PlayerCameraMode.ThirdPerson
                && settings.Follow == PlayerCameraFollow.Damped && settings.DampOrbit ? orbit.eulerAngles.y : initialHeading + angles.x, 0f);
        /// <summary>Whether the configured scene cursor should be visible for this rig.</summary>
        public bool CenteredCursorVisible => initialized && isActiveAndEnabled && capturesCursor && settings.ShowCenteredCursor
            && Application.isFocused && Cursor.lockState == CursorLockMode.Locked && view != null && view.isActiveAndEnabled
            && view.targetTexture == null && view.targetDisplay == 0;
        /// <summary>Optional texture displayed by the existing centered cursor graphic.</summary>
        public Texture2D CenteredCursorTexture => settings.CursorTexture;
        /// <summary>Size multiplier applied to the cursor in screen pixels.</summary>
        public float CenteredCursorScale => settings.CursorScale;
        /// <summary>Last initialization warning, suitable for Inspector diagnostics.</summary>
        public string InitializationWarning => initializationWarning;

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Initializes once PlayerInput and the host have enabled.</summary>
        private void Start()
        {
            hasStarted = true;
            InitializeAndReport();
        }

        /// <summary>Reinitializes a rig explicitly re-enabled during Play.</summary>
        private void OnEnable()
        {
            // Start handles the first setup after PlayerInput is ready.
            if (hasStarted)
                InitializeAndReport();
        }

        /// <summary>Releases this rig's subscriptions and restores cursor and renderer state.</summary>
        private void OnDisable()
        {
            PlayerCameraImpact.Stop(view);
            initialized = false;
            commands.Dispose();
            visibility.Dispose();
            RestoreCursor();
            RestoreModel();
        }

        /// <summary>Consumes look before movement so the motor uses this frame's camera heading.</summary>
        private void Update()
        {
            if (!initialized || host == null)
                return;
            if (!inputFocused)
            {
                DiscardLook();
                return;
            }
            if (Time.deltaTime <= 0f)
            {
                DiscardLook();
                return;
            }
            if (view == null || !view.isActiveAndEnabled)
            {
                DiscardLook();
                RestoreCursor();
                return;
            }
            // Fixed views follow their configured pose or target without reading look input.
            if (settings.LookEnabled && settings.Mode != PlayerCameraMode.Fixed)
            {
                Vector2 change = commands.Read(settings, Time.deltaTime, out bool toggle, out bool interrupted);
                if (interrupted)
                    look.DiscardPending();
                if (toggle && settings.LockCursor)
                {
                    SetCursor(!capturesCursor);
                    look.DiscardPending();
                    return;
                }
                if ((!settings.LockCursor || capturesCursor && Cursor.lockState == CursorLockMode.Locked)
                    && float.IsFinite(change.x) && float.IsFinite(change.y))
                    angles = look.Advance(change, settings, Time.deltaTime);
                else
                    look.DiscardPending();
            }
        }

        /// <summary>Clears pending motion when the application loses or regains pointer focus.</summary>
        /// <param name="hasFocus">Current application focus, supplied by Unity.</param>
        private void OnApplicationFocus(bool hasFocus)
        {
            // Discard both the raw turn and any unfinished smooth turn after a focus change.
            DiscardLook();
        }

        /// <summary>Clears unread look input and cancels the rest of the smooth turn.</summary>
        private void DiscardLook()
        {
            commands.DiscardPending();
            look.DiscardPending();
        }

        /// <summary>Lets an interaction check whether this camera can play a directed strike.</summary>
        /// <param name="camera">View used by the requesting interaction.</param>
        /// <returns>True when this rig is actively following that view.</returns>
        public bool Drives(Camera camera)
        {
            return initialized && isActiveAndEnabled && camera != null && camera == view && camera.isActiveAndEnabled;
        }

        /// <summary>Builds and applies the camera pose after the motor has moved the player.</summary>
        private void LateUpdate()
        {
            if (!initialized || host == null || view == null || !view.isActiveAndEnabled || Time.deltaTime <= 0f)
                return;
            UpdateVisualFacing();
            Vector3 focus = (target != null ? target : host.transform).TransformPoint(settings.TargetOffset);
            if (motor != null && settings.Mode != PlayerCameraMode.Fixed)
                focus += host.transform.TransformVector(Vector3.up * motor.CrouchCameraOffset);
            Vector3 followedFocus = settings.Mode != PlayerCameraMode.Fixed && settings.Follow == PlayerCameraFollow.Damped
                ? follow.Advance(focus, settings.FollowResponse, Time.deltaTime) : focus;
            CalculatePose(settings, followedFocus, initialHeading, angles, out Vector3 position, out Quaternion rotation);
            // Smooth orbit rotation only when the preset asks for it.
            if (settings.Mode == PlayerCameraMode.ThirdPerson && settings.Follow == PlayerCameraFollow.Damped && settings.DampOrbit)
            {
                orbit = Quaternion.Slerp(orbit, rotation, 1f - Mathf.Exp(-settings.FollowResponse * Time.deltaTime));
                rotation = orbit;
                position = followedFocus - rotation * Vector3.forward * settings.Distance;
            }
            else
                orbit = rotation;
            // Start clearance at the real focus so the smoothed target cannot pull the camera through a wall.
            if (settings.Mode == PlayerCameraMode.ThirdPerson && settings.AvoidObstacles)
                position = obstacles.Resolve(host, settings, focus, position, Time.deltaTime);
            if (HeadTiltActive && headTilt.Apply(settings.HeadTilt, motor != null && motor.isActiveAndEnabled ? motor.ActualVelocity : Vector3.zero,
                    motor != null && motor.isActiveAndEnabled && motor.IsGrounded, Time.deltaTime, ref position, ref rotation))
                motor?.PlayFootstep();
            // Layer camera effects over follow. Deliver the strike after reaching its pose.
            PlayerCameraRumble.Apply(ref position, ref rotation);
            Action<bool> strike = PlayerCameraImpact.Apply(view, ref position, ref rotation);
            view.transform.SetPositionAndRotation(position, rotation);
            strike?.Invoke(true);
        }

        #endregion

        #region Configuration

        /// <summary>Reports one configuration warning when activation cannot complete.</summary>
        private void InitializeAndReport()
        {
            if (!TryInitialize(out string warning))
                Debug.LogWarning(warning, this);
        }

        /// <summary>Loads the current preset and reconnects input and camera effects in Play.</summary>
        /// <param name="warning">Receives invalid references or camera settings.</param>
        /// <returns>True when this rig is ready to follow its player.</returns>
        public bool TryInitialize(out string warning)
        {
            // Release old input, render hooks and cursor state before configuring a new view.
            initialized = false;
            commands.Dispose();
            visibility.Dispose();
            RestoreCursor();
            if (!TryValidateSetup(out warning) || host.MasterPreset.CameraPreset == null
                || !host.MasterPreset.CameraPreset.TryGetSettings(out settings, out warning))
            {
                initializationWarning = warning.Length > 0 ? warning : "Assign a Camera preset to the player master.";
                warning = initializationWarning;
                return false;
            }
            if (!Application.isPlaying || !isActiveAndEnabled)
            {
                warning = initializationWarning = "Camera runtime initialization requires an active rig in Play mode.";
                return false;
            }
            if (settings.LookEnabled && settings.Mode != PlayerCameraMode.Fixed
                && !commands.Connect(input, host.MasterPreset.InputPreset, out warning))
            {
                initializationWarning = warning;
                return false;
            }

            // First-person steps need the actual movement from the motor on this player.
            if (settings.Mode == PlayerCameraMode.FirstPerson && settings.HeadTilt.Enabled
                && (motor == null || motor.gameObject != gameObject))
            {
                warning = initializationWarning = "First-person Head Tilt requires this player's Character Controller Motor on the Camera Rig.";
                commands.Dispose();
                return false;
            }
            headTilt = default;
            ApplyConfiguration(settings);
            initialHeading = host.transform.eulerAngles.y;
            angles = settings.InitialAngles;
            look.Reset(angles);
            if (capturedModel != model || settings.ModelFacing == PlayerModelFacing.Authored)
                RestoreModel();
            if (model != null && capturedModel == null && settings.ModelFacing != PlayerModelFacing.Authored)
            {
                capturedModel = model;
                authoredModelRotation = Quaternion.Inverse(host.transform.rotation) * model.rotation;
            }
            if (settings.Mode == PlayerCameraMode.FirstPerson && settings.HideVisualInFirstPerson)
                visibility.Connect(view, model);
            if (inputFocused && settings.Mode != PlayerCameraMode.Fixed && settings.LookEnabled && settings.LockCursor)
                SetCursor(true);
            initialized = true;
            initializationWarning = warning = string.Empty;
            return true;
        }

        /// <summary>Checks that the rig has a host, camera and safe target and model references.</summary>
        /// <param name="warning">Receives an unsafe hierarchy or missing dependency.</param>
        /// <returns>True when moving this camera cannot move the player's root or target.</returns>
        public bool TryValidateSetup(out string warning)
        {
            warning = string.Empty;
            if (host == null || host.gameObject != gameObject || host.MasterPreset == null || view == null)
                warning = "Connect this root's Player Host, its master and an existing camera.";
            else if (host.transform.IsChildOf(view.transform) || (target != null && target.IsChildOf(view.transform)))
                warning = "The camera must not contain the player or the focus target in its hierarchy.";
            else if (model != null && host.MasterPreset.CameraPreset != null
                && host.MasterPreset.CameraPreset.TryGetSettings(out PlayerCameraSettings configuration, out _)
                && (configuration.ModelFacing != PlayerModelFacing.Authored
                    || configuration.Mode == PlayerCameraMode.FirstPerson && configuration.HideVisualInFirstPerson)
                && (model == transform || !model.IsChildOf(transform)
                || view.transform.IsChildOf(model)))
                warning = "Select a player child that does not contain its camera for model presentation.";
            return warning.Length == 0;
        }

        /// <summary>Applies the lens and starting pose in Play or the editor. Editor callers register Undo first.</summary>
        /// <param name="configuration">Validated camera settings.</param>
        public void ApplyConfiguration(PlayerCameraSettings configuration)
        {
            view.fieldOfView = configuration.FieldOfView;
            view.nearClipPlane = configuration.NearClip;
            view.farClipPlane = configuration.FarClip;
            view.orthographic = false;
            Vector3 focus = (target != null ? target : host.transform).TransformPoint(configuration.TargetOffset);
            CalculatePose(configuration, focus, host.transform.eulerAngles.y, configuration.InitialAngles,
                out Vector3 position, out Quaternion rotation);
            follow.Reset(focus);
            obstacles.Reset();
            orbit = rotation;
            PlayerCameraRumble.Apply(ref position, ref rotation);
            view.transform.SetPositionAndRotation(position, rotation);
        }

        /// <summary>Calculates the camera pose used by the rig and the editor preview.</summary>
        /// <param name="configuration">Validated mode, offset and distance values.</param>
        /// <param name="focus">World target after applying the configured target offset.</param>
        /// <param name="heading">Starting player yaw in degrees.</param>
        /// <param name="look">Current yaw offset and pitch.</param>
        /// <param name="position">Receives the desired camera world position.</param>
        /// <param name="rotation">Receives the desired world rotation.</param>
        public static void CalculatePose(PlayerCameraSettings configuration, Vector3 focus, float heading, Vector2 look,
            out Vector3 position, out Quaternion rotation)
        {
            rotation = Quaternion.Euler(look.y, heading + look.x, 0f);
            position = configuration.Mode switch
            {
                PlayerCameraMode.FirstPerson => focus,
                PlayerCameraMode.ThirdPerson => focus - rotation * Vector3.forward * configuration.Distance,
                _ => configuration.FixedPosition
            };
            if (configuration.Mode == PlayerCameraMode.Fixed)
                rotation = configuration.FixedTrackTarget && (focus - position).sqrMagnitude > 0.000001f
                    ? Quaternion.LookRotation(focus - position, Vector3.up) : Quaternion.Euler(configuration.FixedEuler);
        }

        #endregion

        #region Focus, Model and Cursor

        /// <summary>Stops look input and releases the cursor when this viewport loses focus.</summary>
        /// <param name="focused">Whether this player's viewport currently accepts input.</param>
        public void SetInputFocus(bool focused)
        {
            inputFocused = focused;
            DiscardLook();
            if (!focused)
                RestoreCursor();
            else if (initialized && settings.Mode != PlayerCameraMode.Fixed && settings.LookEnabled && settings.LockCursor)
                SetCursor(true);
        }

        /// <summary>Restores the model's original rotation relative to the player.</summary>
        private void RestoreModel()
        {
            if (capturedModel != null && host != null)
                capturedModel.rotation = host.transform.rotation * authoredModelRotation;
            capturedModel = null;
        }

        /// <summary>Turns the model toward movement or the view and keeps its starting rotation offset.</summary>
        private void UpdateVisualFacing()
        {
            if (model == null || settings.ModelFacing == PlayerModelFacing.Authored)
                return;
            Vector3 forward = settings.ModelFacing == PlayerModelFacing.Camera ? Heading * Vector3.forward
                : motor != null ? motor.ActualVelocity : Vector3.zero;
            forward.y = 0f;
            if (forward.sqrMagnitude <= 0.000001f)
                return;
            model.rotation = Quaternion.RotateTowards(model.rotation,
                Quaternion.LookRotation(forward, Vector3.up) * authoredModelRotation, settings.TurnSpeed * Time.deltaTime);
        }

        /// <summary>Locks or releases the cursor and saves the previous state the first time it locks.</summary>
        /// <param name="capture">Whether this camera should capture pointer movement.</param>
        private void SetCursor(bool capture)
        {
            if (capture && !ownsCursor)
            {
                previousLock = Cursor.lockState;
                previousVisible = Cursor.visible;
                ownsCursor = true;
            }
            capturesCursor = capture;
            if (!capture)
                look.DiscardPending();
            Cursor.lockState = capture ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !capture;
        }

        /// <summary>Restores the cursor state that existed before this rig activated.</summary>
        private void RestoreCursor()
        {
            // Only restore the cursor if this rig saved its previous state.
            if (!ownsCursor)
                return;
            Cursor.lockState = previousLock;
            Cursor.visible = previousVisible;
            ownsCursor = false;
            capturesCursor = false;
        }

        #endregion

        #endregion
    }
}
