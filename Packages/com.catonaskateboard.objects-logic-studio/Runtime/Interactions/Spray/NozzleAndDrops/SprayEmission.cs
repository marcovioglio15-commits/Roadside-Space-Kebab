using System.Collections.Generic;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Keeps one spray's interruption history while any of its droplets are in flight.</summary>
    internal sealed class SprayEmission
    {
        #region State

        private HashSet<(ObjectItem item, int spawn)> interrupted;

        #endregion

        #region Methods

        /// <summary>Checks whether this spray can still interrupt the current receiver.</summary>
        /// <param name="item">Object reached by a droplet.</param>
        /// <returns>True until the receiver opens an interruption for this spray.</returns>
        internal bool CanInterrupt(ObjectItem item)
        {
            return interrupted == null || !interrupted.Contains((item, item.Spawn.Index));
        }

        /// <summary>Marks a receiver after its interruption accepts a droplet from this spray.</summary>
        /// <param name="item">Object whose dialogue accepted the interruption.</param>
        internal void AcceptInterruption(ObjectItem item)
        {
            (interrupted ??= new HashSet<(ObjectItem item, int spawn)>()).Add((item, item.Spawn.Index));
        }

        #endregion
    }
}
