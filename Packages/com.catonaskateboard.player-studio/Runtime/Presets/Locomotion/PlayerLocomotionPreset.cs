using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Sets player movement, gravity, jump, crouch, and movement audio.</summary>
    [CreateAssetMenu(fileName = "PlayerLocomotion", menuName = "Player Studio/Locomotion Preset")]
    public sealed class PlayerLocomotionPreset : ScriptableObject
    {
        #region Serialized Fields

        [Header("Planar Movement")]
        [Tooltip("Top movement speed in metres per second at full input.")]
        [SerializeField]
        [Range(0f, 20f)]
        private float speed = 5f;

        [Tooltip("How quickly speed and direction follow movement input, in metres per second squared.")]
        [SerializeField]
        [Range(0.1f, 100f)]
        private float acceleration = 20f;

        [Tooltip("How quickly movement slows after input stops, in metres per second squared.")]
        [SerializeField]
        [Range(0.1f, 100f)]
        private float deceleration = 30f;

        [Header("Gravity")]
        [Tooltip("Apply gravity and keep checking the ground when idle.")]
        [SerializeField]
        private bool useGravity = true;

        [Tooltip("Downward acceleration in metres per second squared.")]
        [SerializeField]
        [Range(0.1f, 50f)]
        private float gravityAcceleration = 20f;

        [Tooltip("Top fall speed in metres per second.")]
        [SerializeField]
        [Range(1f, 100f)]
        private float terminalSpeed = 50f;

        [Tooltip("Downward speed used to check ground contact after landing. Use a value at or below Terminal Speed.")]
        [SerializeField]
        [Range(0.01f, 10f)]
        private float groundSpeed = 2f;

        [Header("Jump")]
        [Tooltip("Enable jumping. Requires gravity and a Jump Button action.")]
        [SerializeField]
        private bool useJump = false;

        [Tooltip("Target jump height above takeoff, in metres, when the path is clear.")]
        [SerializeField]
        [Range(0.01f, 10f)]
        private float jumpHeight = 1.5f;

        [Tooltip("Seconds an early Jump press can wait for landing. Use 0 to turn off buffering.")]
        [SerializeField]
        [Range(0f, 0.5f)]
        private float jumpBufferTime = 0.1f;

        [Tooltip("Seconds the player can still jump after walking off an edge.")]
        [SerializeField]
        [Range(0f, 0.5f)]
        private float coyoteTime = 0.1f;

        [Header("Crouch")]
        [Tooltip("Crouch input mode, capsule size, and standing clearance.")]
        public PlayerCrouchSettings Crouch = new PlayerCrouchSettings();

        [Header("Audio")]
        [Tooltip("Footstep sounds by surface and sounds for body impacts.")]
        public PlayerAudioSettings Audio = new PlayerAudioSettings();

        #endregion

        #region Methods

        #region Configuration

        /// <summary>Checks movement settings for the motor or editor preview.</summary>
        /// <param name="settings">Checked movement rates, gravity, and jump speed.</param>
        /// <param name="warning">Explains the first movement setting that failed.</param>
        /// <returns>True when crouch, gravity, jump, and planar movement checks pass.</returns>
        public bool TryGetSettings(out PlayerLocomotionSettings settings, out string warning)
        {
            settings = default;
            warning = "Crouch settings are missing.";
            // Build gravity first because jump launch speed needs its acceleration.
            return Crouch != null && Crouch.TryValidate(out warning) && PlayerGravitySettings.TryCreate(useGravity, gravityAcceleration, terminalSpeed, groundSpeed,
                out PlayerGravitySettings gravity, out warning)
                && PlayerJumpSettings.TryCreate(useJump, jumpHeight, jumpBufferTime, coyoteTime, gravity,
                    out PlayerJumpSettings jump, out warning)
                && PlayerLocomotionSettings.TryCreate(speed, acceleration, deceleration, gravity, jump, out settings, out warning);
        }

        #endregion

        #region Unity Callbacks

        /// <summary>Reports movement and audio setup problems after an Inspector edit.</summary>
        private void OnValidate()
        {
            if (!TryGetSettings(out _, out string warning))
                Debug.LogWarning(warning, this);
            if (Audio != null && !Audio.TryValidate(out warning))
                Debug.LogWarning(warning, this);
        }

        #endregion

        #endregion
    }
}
