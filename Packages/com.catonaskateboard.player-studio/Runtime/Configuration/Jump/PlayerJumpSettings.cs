namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Holds the jump speed and input windows used by the movement motor.</summary>
    public readonly struct PlayerJumpSettings
    {
        #region Properties

        /// <summary>Whether the motor can use the Jump action.</summary>
        public bool Enabled { get; }

        /// <summary>Upward launch speed calculated from height and downward acceleration.</summary>
        public float LaunchSpeed { get; }

        /// <summary>Seconds a press can wait for landing. Zero accepts it for the current tick only.</summary>
        public float BufferTime { get; }

        /// <summary>Seconds the player can still jump after leaving the ground.</summary>
        public float CoyoteTime { get; }

        #endregion

        #region Methods

        #region Construction

        /// <summary>Saves the launch speed and timing windows used when the motor receives a press.</summary>
        /// <param name="enabled">Whether jumping is active.</param>
        /// <param name="launchSpeed">Validated upward speed.</param>
        /// <param name="bufferTime">Seconds to keep an early press.</param>
        /// <param name="coyoteTime">Seconds to allow a jump after leaving the ground.</param>
        private PlayerJumpSettings(bool enabled, float launchSpeed, float bufferTime, float coyoteTime)
        {
            Enabled = enabled;
            LaunchSpeed = launchSpeed;
            BufferTime = bufferTime;
            CoyoteTime = coyoteTime;
        }

        #endregion

        #region Validation

        /// <summary>Checks the jump and calculates launch speed from height and gravity.</summary>
        /// <param name="enabled">Whether the jump configuration is used.</param>
        /// <param name="height">Target height above takeoff with no ceiling in the way.</param>
        /// <param name="bufferTime">Seconds to hold a press made before landing.</param>
        /// <param name="coyoteTime">Seconds the player can still jump after leaving an edge.</param>
        /// <param name="gravity">Checked gravity settings used to calculate the launch.</param>
        /// <param name="settings">Jump settings ready to use, or a disabled value.</param>
        /// <param name="warning">Explains why the jump cannot be used.</param>
        /// <returns>True for disabled jumping or valid jumping with active gravity.</returns>
        public static bool TryCreate(bool enabled, float height, float bufferTime, float coyoteTime,
            PlayerGravitySettings gravity, out PlayerJumpSettings settings, out string warning)
        {
            settings = default;
            warning = string.Empty;
            if (!enabled)
                return true;
            if (!gravity.Enabled || !float.IsFinite(height) || height <= 0f || !float.IsFinite(bufferTime)
                || bufferTime < 0f || !float.IsFinite(coyoteTime) || coyoteTime < 0f)
            {
                warning = "Jump requires active gravity, positive finite Height and nonnegative finite Buffer and Coyote times.";
                return false;
            }

            // Use double for the product so large inputs can reach the square root without overflowing a float.
            float launchSpeed = (float)System.Math.Sqrt(2d * gravity.Acceleration * height);
            if (!float.IsFinite(launchSpeed))
            {
                warning = "Jump Height and Gravity produce an unsupported launch speed. Reduce these values explicitly.";
                return false;
            }

            settings = new PlayerJumpSettings(true, launchSpeed, bufferTime, coyoteTime);
            return true;
        }

        #endregion

        #endregion
    }
}
