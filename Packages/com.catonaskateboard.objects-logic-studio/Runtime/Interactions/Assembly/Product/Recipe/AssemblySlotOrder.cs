namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Chooses when numbered and unordered magnets can receive an ingredient.</summary>
    internal static class AssemblySlotOrder
    {
        #region Methods

        #region Selection

        /// <summary>Checks whether the next insertion is due for a numbered magnet or can use an unordered one.</summary>
        /// <param name="magnets">Configured placement slots.</param>
        /// <param name="occupied">Current occupancy, or null before initialization.</param>
        /// <param name="index">Candidate slot.</param>
        /// <param name="ordinal">Next physical insertion number.</param>
        /// <returns>True for the required pending magnet or an available unnumbered position.</returns>
        internal static bool Allows(AssemblyMagnet[] magnets, bool[] occupied, int index, int ordinal)
        {
            // Pick the earliest due slot that is still empty. A detached numbered part can make it due again.
            int required = -1;
            for (int candidate = 0; candidate < magnets.Length; candidate++)
                if ((occupied == null || !occupied[candidate]) && magnets[candidate].Order > 0
                    && magnets[candidate].Order <= ordinal
                    && (required < 0 || magnets[candidate].Order < magnets[required].Order))
                    required = candidate;
            return required >= 0 ? required == index : magnets[index].Order == 0;
        }

        #endregion

        #endregion
    }
}
