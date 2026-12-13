using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Stores the prefab object and card that Back or Forward can reopen.</summary>
    [Serializable]
    internal sealed class ObjectNavigationStep
    {
        #region Fields

        [Header("History")]
        [Tooltip("Prefab object selected in this history step.")]
        public ObjectWorkspaceTarget Target;
        [Tooltip("File ID of the interaction card to reopen.")]
        public long ComponentId;
        [Tooltip("Card name shown in the navigation history.")]
        public string Name;

        #endregion
    }
}
