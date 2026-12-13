using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Lists enabled Slice cards for the observer's input driver.</summary>
    internal static class SliceRegistry
    {
        #region State

        private static readonly List<ObjectSlice> items = new List<ObjectSlice>();

        #endregion

        #region Properties

        /// <summary>Enabled Slice cards, including several on the same item.</summary>
        internal static IReadOnlyList<ObjectSlice> Items => items;
        /// <summary>Tells the driver when it needs to rebuild bindings.</summary>
        internal static int Revision { get; private set; }

        #endregion

        #region Methods

        #region Registration

        /// <summary>Resets Slice progress and registrations at Play Mode entry.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Rebuild()
        {
            // The one-time scan also finds cards whose scene did not reload.
            items.Clear();
            Revision++;
            foreach (ObjectSlice item in Object.FindObjectsByType<ObjectSlice>())
                if (item.isActiveAndEnabled)
                {
                    item.Initialize();
                    Register(item);
                }
        }

        /// <summary>Adds the Slice if it is missing from the list.</summary>
        /// <param name="item">Card becoming available for input.</param>
        internal static void Register(ObjectSlice item)
        {
            // OnEnable and the startup scan can both find the same card.
            if (items.Contains(item))
                return;
            items.Add(item);
            Revision++;
        }

        /// <summary>Removes a Slice and marks bindings for a rebuild if the list changed.</summary>
        /// <param name="item">Card no longer available for input.</param>
        internal static void Unregister(ObjectSlice item)
        {
            if (items.Remove(item))
                Revision++;
        }

        #endregion

        #endregion
    }
}
