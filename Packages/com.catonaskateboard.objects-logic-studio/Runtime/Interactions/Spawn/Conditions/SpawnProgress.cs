using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Tracks the completion counts, planned cycle and draw order for one source instance.</summary>
    internal sealed class SpawnProgress
    {
        #region Fields

        internal readonly int[] Counts;
        internal readonly Transform Source;
        internal int Cycles;
        internal int Sequence;
        internal float Due;
        internal bool Pending;

        #endregion

        #region Methods

        #region Progress

        /// <summary>Starts tracking this instance on its first matching completion.</summary>
        /// <param name="source">Root of the source object in the scene.</param>
        /// <param name="count">Number of configured conditions.</param>
        internal SpawnProgress(Transform source, int count)
        {
            Source = source;
            Counts = new int[count];
        }

        /// <summary>Checks whether this source has met enough conditions to start another cycle.</summary>
        /// <param name="settings">Conditions, match mode and cycle limit.</param>
        /// <returns>True if the source can schedule its next batch.</returns>
        internal bool Ready(SpawnManagementSettings settings)
        {
            // A pending cycle or reached limit blocks a new batch.
            if (Pending || Cycles >= (settings.Repeat ? settings.CyclesPerInstance : 1))
                return false;
            // A single match is enough in Any mode. All mode needs every count.
            for (int index = 0; index < Counts.Length; index++)
                if (Counts[index] >= settings.Conditions[index].Count)
                {
                    if (!settings.RequireAll)
                        return true;
                }
                else if (settings.RequireAll)
                    return false;
            return settings.RequireAll;
        }

        #endregion

        #endregion
    }
}
