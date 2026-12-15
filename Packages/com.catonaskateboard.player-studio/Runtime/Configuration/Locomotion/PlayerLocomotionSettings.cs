namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Holds the checked rates and vertical settings used by the movement motor.</summary>
    public readonly struct PlayerLocomotionSettings
    {
        #region Properties

        /// <summary>Target speed at full movement input, in metres per second.</summary>
        public float Speed { get; }

        /// <summary>How quickly the motor changes speed or direction while input is held.</summary>
        public float Acceleration { get; }

        /// <summary>How quickly the motor brakes after movement input stops.</summary>
        public float Deceleration { get; }

        /// <summary>Fall and ground contact settings.</summary>
        public PlayerGravitySettings Gravity { get; }

        /// <summary>Jump launch and timing settings.</summary>
        public PlayerJumpSettings Jump { get; }

        #endregion

        #region Methods

        #region Construction

        /// <summary>Saves the values the motor uses each update after initialization.</summary>
        /// <param name="speed">Validated maximum speed.</param>
        /// <param name="acceleration">Rate for approaching the requested velocity.</param>
        /// <param name="deceleration">Rate for braking after release.</param>
        /// <param name="gravity">Checked gravity settings.</param>
        /// <param name="jump">Checked jump settings.</param>
        private PlayerLocomotionSettings(float speed, float acceleration, float deceleration, PlayerGravitySettings gravity, PlayerJumpSettings jump)
        {
            Speed = speed;
            Acceleration = acceleration;
            Deceleration = deceleration;
            Gravity = gravity;
            Jump = jump;
        }

        #endregion

        #region Validation

        /// <summary>Checks planar movement rates before storing the motor settings.</summary>
        /// <param name="speed">Maximum speed. Zero allows no planar movement.</param>
        /// <param name="acceleration">Positive velocity response rate.</param>
        /// <param name="deceleration">Positive braking rate.</param>
        /// <param name="gravity">Gravity settings checked by the caller.</param>
        /// <param name="jump">Jump settings checked by the caller.</param>
        /// <param name="settings">Movement settings ready to use.</param>
        /// <param name="warning">Explains an invalid speed or rate.</param>
        /// <returns>True when the planar speed is finite and non-negative and both rates are finite and positive.</returns>
        public static bool TryCreate(float speed, float acceleration, float deceleration, PlayerGravitySettings gravity, PlayerJumpSettings jump,
            out PlayerLocomotionSettings settings, out string warning)
        {
            settings = default;
            warning = string.Empty;
            // A positive rate lets the motor reach its target and brake when input stops.
            if (!float.IsFinite(speed) || !float.IsFinite(acceleration) || !float.IsFinite(deceleration)
                || speed < 0f || acceleration <= 0f || deceleration <= 0f)
            {
                warning = "Use finite locomotion values: Speed at least zero, Acceleration and Deceleration greater than zero.";
                return false;
            }

            settings = new PlayerLocomotionSettings(speed, acceleration, deceleration, gravity, jump);
            return true;
        }

        #endregion

        #endregion
    }
}
