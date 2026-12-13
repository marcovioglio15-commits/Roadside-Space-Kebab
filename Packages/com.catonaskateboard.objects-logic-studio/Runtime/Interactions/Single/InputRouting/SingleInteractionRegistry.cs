using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Keeps a list of active single interactions for the input driver.</summary>
    internal static class SingleInteractionRegistry
    {
        #region State

        private static readonly List<ObjectSingleInteraction> items = new List<ObjectSingleInteraction>();

        #endregion

        #region Properties

        /// <summary>Currently enabled features in registration order.</summary>
        internal static IReadOnlyList<ObjectSingleInteraction> Items => items;
        /// <summary>Tells the driver when it needs to rebuild bindings.</summary>
        internal static int Revision { get; private set; }

        #endregion

        #region Methods

        #region Registration

        /// <summary>Marks bindings for a new check after assembly changes an object's colliders.</summary>
        internal static void Invalidate()
        {
            // A product with new colliders can become grabbable.
            Revision++;
        }

        /// <summary>Rebuilds the list at Play Mode entry, including when scene or domain reload is off.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Rebuild()
        {
            items.Clear();
            Revision++;
            // Reset pickup history for active Grab cards before adding their new session bindings.
            foreach (ObjectSingleInteraction item in Object.FindObjectsByType<ObjectSingleInteraction>())
                if (item.isActiveAndEnabled)
                {
                    if (item is ObjectGrab grab)
                        grab.ResetSessionState();
                    Register(item);
                }
        }

        /// <summary>Adds an input card or dispenser to the observer's list.</summary>
        /// <param name="item">Newly active component.</param>
        internal static void Register(ObjectSingleInteraction item)
        {
            // OnEnable and the startup scan can both find the same card.
            if (!item.UsesInput && item is not ObjectDispenser || items.Contains(item))
                return;
            items.Add(item);
            Revision++;
        }

        /// <summary>Removes a card and marks bindings for a rebuild if the list changed.</summary>
        /// <param name="item">Disabled or destroyed component.</param>
        internal static void Unregister(ObjectSingleInteraction item)
        {
            if (items.Remove(item))
                Revision++;
        }

        #endregion

        #endregion
    }
}
