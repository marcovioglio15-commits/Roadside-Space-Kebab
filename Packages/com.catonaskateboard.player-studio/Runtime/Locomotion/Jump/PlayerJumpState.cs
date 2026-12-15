namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Tracks a Jump press and when the player was last on the ground.</summary>
    public struct PlayerJumpState
    {
        #region State

        private double pressTime;
        private double supportTime;
        private bool hasPress;
        private bool hasSupport;

        #endregion

        #region Methods

        #region Decision

        /// <summary>Decides whether to launch before the motor calculates vertical movement.</summary>
        /// <param name="pressed">Whether the input bridge received a new Jump press.</param>
        /// <param name="grounded">Support reported by the preceding movement while not ascending.</param>
        /// <param name="time">Current scaled gameplay time in seconds.</param>
        /// <param name="settings">Jump speed, buffer time, and coyote time.</param>
        /// <returns>True when the motor should spend the press and launch this tick.</returns>
        public bool TryStart(bool pressed, bool grounded, double time, PlayerJumpSettings settings)
        {
            // Drop old presses when jumping is disabled.
            if (!settings.Enabled)
            {
                Reset();
                return false;
            }

            // Ground contact makes another jump available.
            if (grounded)
            {
                supportTime = time;
                hasSupport = true;
            }
            if (pressed)
            {
                pressTime = time;
                hasPress = true;
            }

            // Keep a press for this tick and for the configured buffer window.
            if (hasPress && time - pressTime > settings.BufferTime)
                hasPress = false;
            if (!hasPress || !hasSupport || (!grounded && time - supportTime > settings.CoyoteTime))
                return false;

            // Spend the press and the ground contact together.
            hasPress = false;
            hasSupport = false;
            return true;
        }

        #endregion

        #region Reset

        /// <summary>Clears the saved press and ground contact when movement is reset.</summary>
        public void Reset()
        {
            hasPress = false;
            hasSupport = false;
        }

        #endregion

        #endregion
    }
}
