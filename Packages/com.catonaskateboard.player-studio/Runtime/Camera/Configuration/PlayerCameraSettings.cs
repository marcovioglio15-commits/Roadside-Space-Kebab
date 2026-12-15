using System;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Stores the camera mode, look input, lens and player view settings.</summary>
    [Serializable]
    public struct PlayerCameraSettings
    {
        #region Serialized Fields

        [Header("View")]
        [Tooltip("First Person sits at the target. Third Person orbits it. Fixed uses a world position.")]
        [SerializeField]
        private PlayerCameraMode mode;

        [Tooltip("Direct follows the target at once. Damped smooths its movement. Use Damp Orbit to smooth third-person rotation too.")]
        [SerializeField]
        private PlayerCameraFollow follow;

        [Tooltip("How quickly the camera follows target movement. Higher values catch up faster.")]
        [SerializeField]
        [Range(0.1f, 50f)]
        private float followResponse;

        [Tooltip("Smooth third-person orbit rotation as well as movement of the target.")]
        [SerializeField]
        private bool dampOrbit;

        [Tooltip("Local offset from the assigned target. With no target, the offset starts at the player root.")]
        [SerializeField]
        private Vector3 targetOffset;

        [Tooltip("Third-person distance behind the target in metres.")]
        [SerializeField]
        [Range(0.1f, 20f)]
        private float distance;

        [Tooltip("Initial yaw relative to the player and pitch in degrees.")]
        [SerializeField]
        private Vector2 initialAngles;

        [Header("Look")]
        [Tooltip("Allow assigned Look Delta and Look Rate actions to rotate the view.")]
        [SerializeField]
        private bool lookEnabled;

        [Tooltip("Degrees to turn per unit of pointer movement on each axis.")]
        [SerializeField]
        private Vector2 deltaSensitivity;

        [Tooltip("Degrees per second on each axis when the stick is pushed all the way.")]
        [SerializeField]
        private Vector2 rateSensitivity;

        [Tooltip("Ease toward the requested look angle. Higher smoothing makes changes in direction feel slower.")]
        [SerializeField]
        private bool smoothLook;

        [Tooltip("Look smoothing time in seconds. Lower values follow the input more closely.")]
        [SerializeField]
        [Range(0.001f, 1f)]
        private float lookSmoothingTime;

        [Tooltip("Reduce smoothing during fast turns.")]
        [SerializeField]
        private bool adaptiveLookSmoothing;

        [Tooltip("Turn speed in degrees per second that halves the smoothing time. Lower values reduce smoothing sooner.")]
        [SerializeField]
        [Range(1f, 720f)]
        private float lookSmoothingSpeed;

        [Tooltip("Reverse vertical look without changing bindings.")]
        [SerializeField]
        private bool invertY;

        [Tooltip("Minimum and maximum pitch in degrees. Keep both between -90 and 90.")]
        [SerializeField]
        private Vector2 pitchLimits;

        [Tooltip("Restrict yaw around the initial player heading.")]
        [SerializeField]
        private bool limitYaw;

        [Tooltip("Minimum and maximum yaw relative to the initial player heading.")]
        [SerializeField]
        private Vector2 yawLimits;

        [Tooltip("Lock the pointer at the center when look starts. Cursor Toggle releases or locks it again.")]
        [SerializeField]
        private bool lockCursor;

        [Tooltip("Show a marker at the center of the camera while the cursor is locked.")]
        [SerializeField]
        private bool showCenteredCursor;

        [Tooltip("Texture for the centered marker. Leave empty to draw a crosshair.")]
        [SerializeField]
        private Texture2D cursorTexture;

        [Tooltip("Size multiplier for the texture or 14-pixel crosshair. One keeps the original size.")]
        [SerializeField]
        [Range(0.1f, 5f)]
        private float cursorScale;

        [Header("Lens")]
        [Tooltip("Vertical angle of the camera in degrees. Keep it between 1 and 179.")]
        [SerializeField]
        [Range(1.1f, 178.9f)]
        private float fieldOfView;

        [Tooltip("Nearest distance the camera draws, in metres.")]
        [SerializeField]
        [Range(0.001f, 1f)]
        private float nearClip;

        [Tooltip("Far clipping distance in metres.")]
        [SerializeField]
        [Range(1f, 5000f)]
        private float farClip;

        [Header("Obstacles")]
        [Tooltip("Shorten the third-person camera arm when geometry blocks it.")]
        [SerializeField]
        private bool avoidObstacles;

        [Tooltip("Layers that can block the camera arm. The player is ignored.")]
        [SerializeField]
        private LayerMask obstacleMask;

        [Tooltip("Radius of the sphere used to test camera clearance, in metres.")]
        [SerializeField]
        [Range(0.01f, 1f)]
        private float collisionRadius;

        [Tooltip("Extra distance to keep between the camera and a hit obstacle, in metres.")]
        [SerializeField]
        [Range(0f, 0.5f)]
        private float collisionPadding;

        [Tooltip("Time to move back out after an obstacle clears. Zero returns at once. Moving inward is always immediate.")]
        [SerializeField]
        [Range(0f, 3f)]
        private float obstacleReturnTime;

        [Header("Fixed View")]
        [Tooltip("World position used by Fixed mode.")]
        [SerializeField]
        private Vector3 fixedPosition;

        [Tooltip("World rotation used when a fixed camera does not track the target.")]
        [SerializeField]
        private Vector3 fixedEuler;

        [Tooltip("Rotate a fixed-position camera toward the player target.")]
        [SerializeField]
        private bool fixedTrackTarget;

        [Header("Player Presentation")]
        [Tooltip("Interpret movement on world axes, player axes or camera yaw.")]
        [SerializeField]
        private PlayerMovementFrame movementFrame;

        [Tooltip("Keep the model's starting direction, face actual movement or follow camera yaw.")]
        [SerializeField]
        private PlayerModelFacing modelFacing;

        [Tooltip("Maximum turn speed of the player model, in degrees per second.")]
        [SerializeField]
        [Range(1f, 720f)]
        private float turnSpeed;

        [Tooltip("Hide configured model renderers only for this first-person player camera.")]
        [SerializeField]
        private bool hideVisualInFirstPerson;

        [Header("First Person Head Tilt")]
        [Tooltip("First-person head motion driven by steps and movement.")]
        [SerializeField]
        private PlayerHeadTiltSettings headTilt;

        #endregion

        #region Properties

        /// <summary>View mode used to place the camera.</summary>
        public readonly PlayerCameraMode Mode => mode;

        /// <summary>Whether target movement is followed at once or eased.</summary>
        public readonly PlayerCameraFollow Follow => follow;

        /// <summary>Response per second when following is damped.</summary>
        public readonly float FollowResponse => followResponse;

        /// <summary>Whether positional following also softens orbit rotation.</summary>
        public readonly bool DampOrbit => dampOrbit;

        /// <summary>Local offset from the target or player root.</summary>
        public readonly Vector3 TargetOffset => targetOffset;

        /// <summary>Third-person distance behind the target in metres.</summary>
        public readonly float Distance => distance;

        /// <summary>Initial yaw relative to the player and pitch in degrees.</summary>
        public readonly Vector2 InitialAngles => initialAngles;

        /// <summary>Whether input can rotate the view.</summary>
        public readonly bool LookEnabled => lookEnabled;

        /// <summary>Degrees per input unit for Look Delta, typically pointer delta.</summary>
        public readonly Vector2 DeltaSensitivity => deltaSensitivity;

        /// <summary>Degrees per second per input unit for Look Rate, typically a stick.</summary>
        public readonly Vector2 RateSensitivity => rateSensitivity;

        /// <summary>Whether displayed look angles gradually approach accumulated input.</summary>
        public readonly bool SmoothLook => smoothLook;

        /// <summary>Time in seconds used to smooth look rotation.</summary>
        public readonly float LookSmoothingTime => lookSmoothingTime;

        /// <summary>Whether fast turns shorten the configured smoothing interval.</summary>
        public readonly bool AdaptiveLookSmoothing => adaptiveLookSmoothing;

        /// <summary>Angular speed that halves the smoothing interval.</summary>
        public readonly float LookSmoothingSpeed => lookSmoothingSpeed;

        /// <summary>Reverse vertical look without changing bindings.</summary>
        public readonly bool InvertY => invertY;

        /// <summary>Minimum and maximum pitch in degrees.</summary>
        public readonly Vector2 PitchLimits => pitchLimits;

        /// <summary>Restrict yaw around the initial player heading.</summary>
        public readonly bool LimitYaw => limitYaw;

        /// <summary>Minimum and maximum yaw relative to the initial player heading.</summary>
        public readonly Vector2 YawLimits => yawLimits;

        /// <summary>Whether look normally locks the pointer at the view center.</summary>
        public readonly bool LockCursor => lockCursor;

        /// <summary>Whether to show a marker while the pointer is locked.</summary>
        public readonly bool ShowCenteredCursor => showCenteredCursor;

        /// <summary>Optional graphic drawn at the camera viewport center.</summary>
        public readonly Texture2D CursorTexture => cursorTexture;

        /// <summary>Uniform size multiplier for the selected centered cursor graphic.</summary>
        public readonly float CursorScale => cursorScale;

        /// <summary>Vertical field of view in degrees.</summary>
        public readonly float FieldOfView => fieldOfView;

        /// <summary>Distance to the near plane, in metres.</summary>
        public readonly float NearClip => nearClip;

        /// <summary>Far clipping distance in metres.</summary>
        public readonly float FarClip => farClip;

        /// <summary>Shorten the third-person camera arm when geometry blocks it.</summary>
        public readonly bool AvoidObstacles => avoidObstacles;

        /// <summary>Layers checked by the camera arm.</summary>
        public readonly LayerMask ObstacleMask => obstacleMask;

        /// <summary>Radius of the camera clearance check in metres.</summary>
        public readonly float CollisionRadius => collisionRadius;

        /// <summary>Extra space between the camera and a hit obstacle.</summary>
        public readonly float CollisionPadding => collisionPadding;

        /// <summary>Time used to extend the camera arm again after an obstacle clears.</summary>
        public readonly float ObstacleReturnTime => obstacleReturnTime;

        /// <summary>World position used by Fixed mode.</summary>
        public readonly Vector3 FixedPosition => fixedPosition;

        /// <summary>World rotation used when a fixed camera does not track the target.</summary>
        public readonly Vector3 FixedEuler => fixedEuler;

        /// <summary>Rotate a fixed-position camera toward the player target.</summary>
        public readonly bool FixedTrackTarget => fixedTrackTarget;

        /// <summary>Interpret movement on world axes, player axes or camera yaw.</summary>
        public readonly PlayerMovementFrame MovementFrame => movementFrame;

        /// <summary>How the player model chooses its facing direction.</summary>
        public readonly PlayerModelFacing ModelFacing => modelFacing;

        /// <summary>Maximum model turn speed in degrees per second.</summary>
        public readonly float TurnSpeed => turnSpeed;

        /// <summary>Hide configured model renderers only for this first-person player camera.</summary>
        public readonly bool HideVisualInFirstPerson => hideVisualInFirstPerson;

        /// <summary>Optional first-person footsteps and directional lean.</summary>
        public readonly PlayerHeadTiltSettings HeadTilt => headTilt;

        /// <summary>Supplies a complete third-person configuration for new assets.</summary>
        public static PlayerCameraSettings Default => new PlayerCameraSettings
        {
            mode = PlayerCameraMode.ThirdPerson,
            follow = PlayerCameraFollow.Damped,
            followResponse = 12f,
            targetOffset = new Vector3(0f, 1.6f, 0f),
            distance = 4f,
            initialAngles = new Vector2(0f, 15f),
            lookEnabled = true,
            deltaSensitivity = new Vector2(0.12f, 0.12f),
            rateSensitivity = new Vector2(160f, 120f),
            smoothLook = false,
            lookSmoothingTime = 0.012f,
            lookSmoothingSpeed = 180f,
            invertY = false,
            pitchLimits = new Vector2(-80f, 80f),
            limitYaw = false,
            yawLimits = new Vector2(-180f, 180f),
            lockCursor = true,
            showCenteredCursor = false,
            cursorTexture = null,
            cursorScale = 1f,
            fieldOfView = 65f,
            nearClip = 0.05f,
            farClip = 500f,
            avoidObstacles = true,
            obstacleMask = ~0,
            collisionRadius = 0.15f,
            collisionPadding = 0.05f,
            obstacleReturnTime = 0.08f,
            fixedPosition = new Vector3(0f, 5f, -8f),
            fixedEuler = new Vector3(20f, 0f, 0f),
            fixedTrackTarget = true,
            movementFrame = PlayerMovementFrame.Camera,
            modelFacing = PlayerModelFacing.Movement,
            turnSpeed = 540f,
            hideVisualInFirstPerson = true,
            headTilt = PlayerHeadTiltSettings.Default
        };

        #endregion

        #region Methods

        #region Validation

        /// <summary>Checks the settings used by the active camera mode before Apply or startup.</summary>
        /// <param name="warning">First setting that needs a correction.</param>
        /// <returns>True if the active settings pass validation.</returns>
        public readonly bool TryValidate(out string warning)
        {
            warning = string.Empty;
            if (mode < PlayerCameraMode.FirstPerson || mode > PlayerCameraMode.Fixed
                || mode != PlayerCameraMode.Fixed && (follow < PlayerCameraFollow.Direct || follow > PlayerCameraFollow.Damped)
                || movementFrame < PlayerMovementFrame.World || movementFrame > PlayerMovementFrame.Camera
                || modelFacing < PlayerModelFacing.Authored || modelFacing > PlayerModelFacing.Camera)
                warning = "Choose supported camera, follow, movement and facing modes.";
            else if ((mode != PlayerCameraMode.Fixed || fixedTrackTarget) && !Finite(targetOffset)
                || !float.IsFinite(fieldOfView) || fieldOfView <= 1f || fieldOfView >= 179f
                || !Positive(nearClip) || !Positive(farClip) || farClip <= nearClip)
                warning = "Use finite camera target and lens values, 1 < FOV < 179 and 0 < Near < Far.";
            else if (mode != PlayerCameraMode.Fixed && follow == PlayerCameraFollow.Damped && !Positive(followResponse))
                warning = "Damped follow needs a finite positive response.";
            else if (mode == PlayerCameraMode.Fixed && (!Finite(fixedPosition) || !fixedTrackTarget && !Finite(fixedEuler)))
                warning = "Fixed camera position and rotation must be finite.";
            else if (mode != PlayerCameraMode.Fixed && (!Finite(initialAngles) || lookEnabled && (!Finite(pitchLimits)
                || pitchLimits.x <= -90f || pitchLimits.y >= 90f || pitchLimits.x > pitchLimits.y
                || initialAngles.y < pitchLimits.x || initialAngles.y > pitchLimits.y
                || (limitYaw && (!Finite(yawLimits) || yawLimits.x > yawLimits.y
                    || initialAngles.x < yawLimits.x || initialAngles.x > yawLimits.y)))))
                warning = "Starting angles must lie within ordered limits; pitch must stay inside -90 and 90 degrees.";
            else if (mode != PlayerCameraMode.Fixed && lookEnabled
                && (!Finite(deltaSensitivity) || !Finite(rateSensitivity) || deltaSensitivity.x < 0f || deltaSensitivity.y < 0f
                    || rateSensitivity.x < 0f || rateSensitivity.y < 0f))
                warning = "Look sensitivities must be finite and nonnegative.";
            else if (mode != PlayerCameraMode.Fixed && lookEnabled && smoothLook && !Positive(lookSmoothingTime))
                warning = "Smooth Look needs a finite positive response time in seconds.";
            else if (mode != PlayerCameraMode.Fixed && lookEnabled && smoothLook && adaptiveLookSmoothing && !Positive(lookSmoothingSpeed))
                warning = "Adaptive smoothing needs a finite positive angular speed.";
            else if (mode != PlayerCameraMode.Fixed && lookEnabled && lockCursor && showCenteredCursor && !Positive(cursorScale))
                warning = "Centered Cursor requires a finite positive Cursor Scale.";
            else if (mode == PlayerCameraMode.ThirdPerson && (!Positive(distance)
                || (avoidObstacles && (!Positive(collisionRadius) || !float.IsFinite(collisionPadding) || collisionPadding < 0f))))
                warning = "Distance and collision radius must be positive; clearance must be nonnegative.";
            else if (mode == PlayerCameraMode.ThirdPerson && avoidObstacles
                && (!float.IsFinite(obstacleReturnTime) || obstacleReturnTime < 0f))
                warning = "Obstacle return time must be finite and nonnegative.";
            else if (modelFacing != PlayerModelFacing.Authored && !Positive(turnSpeed))
                warning = "Visual turning speed must be finite and positive.";
            return warning.Length == 0 && (mode != PlayerCameraMode.FirstPerson || headTilt.TryValidate(out warning));
        }

        /// <summary>Checks distances and response values at initialization boundaries.</summary>
        /// <param name="value">Unmodified input value.</param>
        /// <returns>True for finite values greater than zero.</returns>
        private static bool Positive(float value)
        {
            return float.IsFinite(value) && value > 0f;
        }

        /// <summary>Checks that configured positions, offsets or angles contain finite numbers.</summary>
        /// <param name="value">Camera vector to inspect.</param>
        /// <returns>True when every component is finite.</returns>
        private static bool Finite(Vector3 value)
        {
            return float.IsFinite(value.x) && float.IsFinite(value.y) && float.IsFinite(value.z);
        }

        #endregion

        #endregion
    }
}
