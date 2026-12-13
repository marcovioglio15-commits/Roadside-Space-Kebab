using System;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Picks a prefab from the available entries in a spawn draw.</summary>
    internal static class SpawnDraw
    {
        #region Methods

        #region Selection

        /// <summary>Walks the saved sequence or uses the chosen random weights.</summary>
        /// <param name="settings">Prefab choices and selection mode.</param>
        /// <param name="random">Random generator for this spawn rule.</param>
        /// <param name="progress">Sequence position for the source that triggered the draw.</param>
        /// <param name="used">Entries already picked in this batch when drawing without replacement.</param>
        /// <returns>Chosen index, or minus one if no entry is left.</returns>
        internal static int Select(SpawnManagementSettings settings, Random random, SpawnProgress progress, bool[] used)
        {
            // Each source remembers its own place in the sequence.
            if (settings.Selection == SpawnSelection.Sequence)
            {
                for (int offset = 0; offset < settings.Choices.Length; offset++)
                {
                    int index = progress.Sequence;
                    progress.Sequence = (progress.Sequence + 1) % settings.Choices.Length;
                    if (!used[index])
                        return index;
                }
                return -1;
            }
            // Count only unused entries so the random range matches the choices still available.
            double total = 0d;
            for (int index = 0; index < settings.Choices.Length; index++)
                if (!used[index])
                    total += settings.Selection == SpawnSelection.WeightedRandom ? settings.Choices[index].Weight : 1d;
            if (total <= 0d)
                return -1;
            double draw = random.NextDouble() * total;
            for (int index = 0; index < settings.Choices.Length; index++)
            {
                if (used[index])
                    continue;
                draw -= settings.Selection == SpawnSelection.WeightedRandom ? settings.Choices[index].Weight : 1d;
                if (draw < 0d)
                    return index;
            }
            return -1;
        }

        #endregion

        #endregion
    }
}
