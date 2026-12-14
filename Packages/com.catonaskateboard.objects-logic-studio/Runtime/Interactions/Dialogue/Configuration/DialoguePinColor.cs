using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Stores an optional color for one editable dialogue graph pin.</summary>
    [Serializable]
    public struct DialoguePinColor
    {
        [Tooltip("Use this pin's saved color in the graph.")]
        public bool Enabled;
        [Tooltip("Tint applied to this pin when a custom color is enabled.")]
        public Color Value;
    }
}
