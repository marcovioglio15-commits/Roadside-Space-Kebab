namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Passes a button's press, release and held state to the motor.</summary>
    public readonly struct PlayerButtonSignal
    {
        #region Properties

        /// <summary>Whether the action was active when the motor read it.</summary>
        public bool IsActive { get; }

        /// <summary>Whether the action was disabled or reconnected. The motor drops older buffered requests.</summary>
        public bool Interrupted { get; }

        /// <summary>Whether at least one press arrived since the last read.</summary>
        public bool Pressed { get; }

        /// <summary>Whether at least one release arrived since the last read.</summary>
        public bool Released { get; }

        /// <summary>Whether the button is currently down. A new jump needs a press.</summary>
        public bool Held { get; }

        #endregion

        #region Methods

        #region Construction

        /// <summary>Copies the pending button changes before the bridge clears them.</summary>
        /// <param name="pressed">Whether a press occurred.</param>
        /// <param name="released">Whether a release occurred.</param>
        /// <param name="held">Current held state.</param>
        /// <param name="interrupted">Whether a disconnect or disabled action made old requests stale.</param>
        public PlayerButtonSignal(bool pressed, bool released, bool held, bool interrupted)
        {
            // A quick tap can set both Pressed and Released while Held is false.
            IsActive = true;
            Interrupted = interrupted;
            Pressed = pressed;
            Released = released;
            Held = held;
        }

        #endregion

        #endregion
    }
}
