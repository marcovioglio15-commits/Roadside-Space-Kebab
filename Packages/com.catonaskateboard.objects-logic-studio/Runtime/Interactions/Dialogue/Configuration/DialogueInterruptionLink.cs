using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Lets another block interrupt the source when one of its entries receives a trigger.</summary>
    [Serializable]
    public sealed class DialogueInterruptionLink
    {
        #region Fields

        [Tooltip("Interruption block allowed to take over this block.")]
        [HideInInspector]
        public string Target = string.Empty;
        [Tooltip("Use the saved arrow color in the tree editor.")]
        [HideInInspector]
        public bool HasColor;
        [Tooltip("Color of this interruption arrow in the tree editor.")]
        [HideInInspector]
        public Color Color;
        [Tooltip("Fixed points on this interruption arrow in the tree editor.")]
        [HideInInspector]
        public DialogueWaypoints Route;

        #endregion
    }
}
