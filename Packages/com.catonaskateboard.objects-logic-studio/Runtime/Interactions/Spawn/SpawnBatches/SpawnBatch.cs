namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Waits for every object in one spawn batch to finish arriving.</summary>
    internal sealed class SpawnBatch
    {
        #region State

        private readonly ObjectSpawnManager owner;
        private int remaining;
        private bool cancelled;

        #endregion

        #region Methods

        #region Completion

        /// <summary>Sets up a batch for one spawn cycle.</summary>
        /// <param name="owner">Spawn rule that waits for the batch result.</param>
        /// <param name="count">Number of arrivals the batch must hear from.</param>
        internal SpawnBatch(ObjectSpawnManager owner, int count)
        {
            this.owner = owner;
            remaining = count;
        }

        /// <summary>Records finished arrivals or missing outputs, then reports the batch result if none remain.</summary>
        /// <param name="completed">True if this object reached its final pose.</param>
        /// <param name="count">Number of outputs reported. A cancelled draw can skip more than one.</param>
        internal void Finish(bool completed, int count = 1)
        {
            // A cancelled arrival still counts down. It prevents the batch's completion signal.
            cancelled |= !completed;
            remaining -= count;
            if (remaining == 0 && owner != null)
                owner.CompleteAnimation(!cancelled);
        }

        #endregion

        #endregion
    }
}
