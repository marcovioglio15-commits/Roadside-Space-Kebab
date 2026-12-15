namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Gives the movement motor its fall rates and ground contact speed.</summary>
    public readonly struct PlayerGravitySettings
    {
        #region Properties

        /// <summary>Whether the motor applies gravity and checks the ground while idle.</summary>
        public bool Enabled { get; }

        /// <summary>Downward acceleration in metres per second squared.</summary>
        public float Acceleration { get; }

        /// <summary>Maximum downward speed in metres per second.</summary>
        public float TerminalSpeed { get; }

        /// <summary>Downward speed used to keep checking ground contact after landing.</summary>
        public float GroundSpeed { get; }

        #endregion

        #region Methods

        #region Construction

        /// <summary>Saves the gravity values the motor uses during movement.</summary>
        /// <param name="enabled">Whether the motor applies gravity.</param>
        /// <param name="acceleration">Positive downward acceleration.</param>
        /// <param name="terminalSpeed">Positive fall speed limit.</param>
        /// <param name="groundSpeed">Downward speed used on the ground.</param>
        private PlayerGravitySettings(bool enabled, float acceleration, float terminalSpeed, float groundSpeed)
        {
            Enabled = enabled;
            Acceleration = acceleration;
            TerminalSpeed = terminalSpeed;
            GroundSpeed = groundSpeed;
        }

        #endregion

        #region Validation

        /// <summary>Checks gravity values before the motor starts using them.</summary>
        /// <param name="enabled">Whether the numeric gravity fields will be used.</param>
        /// <param name="acceleration">Requested downward acceleration.</param>
        /// <param name="terminalSpeed">Requested fall speed limit.</param>
        /// <param name="groundSpeed">Requested downward contact refresh speed.</param>
        /// <param name="settings">Gravity settings ready for the motor.</param>
        /// <param name="warning">Explains invalid acceleration or speed.</param>
        /// <returns>True when gravity is disabled or all active rates are valid.</returns>
        public static bool TryCreate(bool enabled, float acceleration, float terminalSpeed, float groundSpeed,
            out PlayerGravitySettings settings, out string warning)
        {
            settings = default;
            warning = string.Empty;
            // Check the fall rates only when the motor will use them.
            if (enabled && (!float.IsFinite(acceleration) || !float.IsFinite(terminalSpeed) || !float.IsFinite(groundSpeed)
                || acceleration <= 0f || terminalSpeed <= 0f || groundSpeed <= 0f || groundSpeed > terminalSpeed))
            {
                warning = "Use positive finite gravity values, with Ground Speed no greater than Terminal Speed.";
                return false;
            }

            settings = new PlayerGravitySettings(enabled, acceleration, terminalSpeed, groundSpeed);
            return true;
        }

        #endregion

        #endregion
    }
}
