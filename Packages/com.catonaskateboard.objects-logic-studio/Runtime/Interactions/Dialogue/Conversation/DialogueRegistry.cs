using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Keeps the list of enabled Dialogue cards for the input driver.</summary>
    internal static class DialogueRegistry
    {
        #region State

        private static readonly List<ObjectDialogue> items = new List<ObjectDialogue>();

        #endregion

        #region Properties

        /// <summary>Enabled Dialogue cards, including cards on the same object.</summary>
        internal static IReadOnlyList<ObjectDialogue> Items => items;
        /// <summary>Changes when the driver needs to update its input bindings.</summary>
        internal static int Revision { get; private set; }

        #endregion

        #region Methods

        #region Registration

        /// <summary>Asks the driver to rebuild trigger bindings after settings change.</summary>
        internal static void Invalidate()
        {
            Revision++;
        }

        /// <summary>Starts a new registry at Play entry, including when scene reload is off.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Rebuild()
        {
            // Find scene cards once. OnEnable tracks later changes.
            items.Clear();
            Revision++;
            foreach (ObjectDialogue item in Object.FindObjectsByType<ObjectDialogue>())
                if (item.isActiveAndEnabled)
                {
                    item.Initialize();
                    Register(item);
                }
        }

        /// <summary>Registers an activated component once.</summary>
        /// <param name="item">Dialogue becoming available.</param>
        internal static void Register(ObjectDialogue item)
        {
            // OnEnable and Play entry can both register the same card.
            if (items.Contains(item))
                return;
            items.Add(item);
            Revision++;
        }

        /// <summary>Stops the driver from considering a card that went away.</summary>
        /// <param name="item">Dialogue no longer available.</param>
        internal static void Unregister(ObjectDialogue item)
        {
            if (items.Remove(item))
                Revision++;
        }

        #endregion

        #endregion
    }
}
