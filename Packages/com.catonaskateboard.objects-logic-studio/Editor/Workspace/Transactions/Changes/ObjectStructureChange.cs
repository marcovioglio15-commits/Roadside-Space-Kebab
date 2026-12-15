using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Stores a card to add or remove when the prefab draft is applied.</summary>
    [Serializable]
    internal sealed class ObjectStructureChange
    {
        #region Fields

        [Header("Operation")]
        [Tooltip("Prefab object receiving the component change.")]
        public ObjectWorkspaceTarget Target;
        [Tooltip("Type of interaction component affected by this change.")]
        public string TypeName;
        [Tooltip("Prefab file ID of the component to remove.")]
        public long ComponentId;
        [Tooltip("Add the card when on. Remove it when off.")]
        public bool Add;

        #endregion
    }
}
