namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Keeps each player's ammunition count for one tool.</summary>
    internal sealed class PlayerToolMagazine
    {
        #region State

        private readonly int capacity;

        #endregion

        #region Properties

        /// <summary>Whether this tool has limited ammunition.</summary>
        internal bool Limited => capacity > 0;
        /// <summary>Remaining rounds, or minus one for unlimited use.</summary>
        internal int Remaining { get; private set; }
        /// <summary>Whether at least one shot can be emitted.</summary>
        internal bool CanFire => !Limited || Remaining > 0;
        /// <summary>Whether a limited magazine has space for a refill.</summary>
        internal bool NeedsReload => Limited && Remaining < capacity;

        #endregion

        #region Methods

        #region Ammunition

        /// <summary>Sets the starting ammunition when the tool runtime is created.</summary>
        /// <param name="tool">Validated tool supplying the optional magazine size.</param>
        internal PlayerToolMagazine(PlayerTool tool)
        {
            capacity = tool.IsWeapon && tool.LimitedMagazine ? tool.MagazineSize : 0;
            Remaining = Limited ? capacity : -1;
        }

        /// <summary>Spends one round only after a shot has actually been emitted.</summary>
        internal void Spend()
        {
            if (Limited && Remaining > 0)
                Remaining--;
        }

        /// <summary>Fills the magazine when the reload sequence completes.</summary>
        internal void Refill()
        {
            Remaining = Limited ? capacity : -1;
        }

        #endregion

        #endregion
    }
}
