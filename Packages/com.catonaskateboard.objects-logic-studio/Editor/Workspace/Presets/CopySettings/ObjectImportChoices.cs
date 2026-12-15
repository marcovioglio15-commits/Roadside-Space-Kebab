using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Stores how a master preset's cards, objects and links should be imported.</summary>
    internal static class ObjectImportChoices
    {
        #region Types

        /// <summary>Selects an interaction to update or add during import.</summary>
        [Serializable]
        internal sealed class Interaction
        {
            [Tooltip("Import this interaction.")]
            public bool Include = true;
            [Tooltip("Create a new card when on. Update the selected card when off.")]
            public bool Add;
            [Tooltip("Existing component to update.")]
            public ObjectInteraction Target;
            [Tooltip("Import only the selected groups when on. Import the whole card when off.")]
            public bool ChooseGroups;
            [Tooltip("Settings groups selected for import.")]
            public System.Collections.Generic.List<string> Groups = new System.Collections.Generic.List<string>();
        }

        /// <summary>Points a master preset's source path at a chosen destination object.</summary>
        [Serializable]
        internal sealed class Node
        {
            [Tooltip("Prefab path from the source master.")]
            public string Path;
            [Tooltip("Object to use for this slot.")]
            public Transform Target;
        }

        /// <summary>Supplies a replacement for a preset link that cannot be found automatically.</summary>
        [Serializable]
        internal sealed class Link
        {
            [Tooltip("ID of the source reference being replaced.")]
            public string Key;
            [Tooltip("Object or asset to use for this slot.")]
            public UnityEngine.Object Target;
        }

        #endregion
    }
}
