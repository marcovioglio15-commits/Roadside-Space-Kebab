using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Gives dialogue, orders, and other spawn-based rules the same occurrence number for an item.</summary>
    internal sealed class ObjectSpawnLifetime
    {
        #region State
        private GameObject source;
        private int generation = -1;
        private bool held;
        /// <summary>Current occurrence number, or zero before one is assigned.</summary>
        internal int Index { get; private set; }
        /// <summary>Whether storage or spawn animation is keeping the current occurrence.</summary>
        internal bool Isavailable => held;
        #endregion
        #region Methods
        #region Lifetime
        /// <summary>Assigns the occurrence once so component startup order cannot change it.</summary>
        /// <param name="owner">Item root used for scene objects with no source prefab.</param>
        /// <param name="prefab">Prefab reported by the spawn code, if known.</param>
        /// <param name="occurrence">Occurrence already assigned by the spawn code, or zero to take the next one.</param>
        internal void Prepare(GameObject owner, GameObject prefab, int occurrence)
        {
            if (generation != ObjectSpawnHistory.Generation)
            {
                // A new history starts a separate count even if Unity kept this object loaded.
                Index = 0;
                held = false;
                generation = ObjectSpawnHistory.Generation;
            }
            if (Index > 0)
                return;
            if (prefab != null)
                source = prefab;
            Index = occurrence > 0 ? occurrence : ObjectSpawnHistory.Next(source != null ? source : owner);
        }

        /// <summary>Keeps the occurrence while storage or animation temporarily disables the object.</summary>
        /// <param name="value">Whether to keep the occurrence on the next disable.</param>
        internal void Hold(bool value)
        {
            held = value;
        }

        /// <summary>Clears the occurrence when the whole item becomes inactive and nothing is keeping it.</summary>
        /// <param name="owner">Item leaving the active hierarchy.</param>
        internal void Disable(GameObject owner)
        {
            if (!held && !owner.activeInHierarchy)
                Index = 0;
        }
        #endregion
        #endregion
    }
}
