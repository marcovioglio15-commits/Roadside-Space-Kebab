using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Stores a conversation graph that Dialogue cards can reuse.</summary>
    [CreateAssetMenu(menuName = "Objects Logic Studio/Dialogue Tree Preset")]
    public sealed class DialogueTree : ScriptableObject
    {
        #region Fields

        [Header("Dialogue Tree")]
        [Tooltip("First block reached when a conversation starts.")]
        [HideInInspector]
        public string Start = string.Empty;
        [Tooltip("Block used when a visitor arrives. Leave empty to use Start.")]
        [HideInInspector]
        public string ArrivalBlock = string.Empty;
        [Tooltip("Position saved when the Start marker is dragged in the graph.")]
        [HideInInspector]
        public Vector2 StartPosition;
        [Tooltip("Use the saved position for Start instead of the default position.")]
        [HideInInspector]
        public bool HasStartPosition;
        [Tooltip("Use the saved Start arrow color in the tree editor.")]
        [HideInInspector]
        public bool HasStartColor;
        [Tooltip("Color of the Start arrow in the tree editor.")]
        [HideInInspector]
        public Color StartColor;
        [Tooltip("Optional tint for the output pin on the Start marker.")]
        [HideInInspector]
        public DialoguePinColor StartPin;
        [Tooltip("Use a custom color on the Start marker.")]
        [HideInInspector]
        public bool HasStartBlockColor;
        [Tooltip("Custom color of the Start marker.")]
        [HideInInspector]
        public Color StartBlockColor;
        [Tooltip("Fixed points on the Start arrow in the tree editor.")]
        [HideInInspector]
        public DialogueWaypoints StartRoute;
        [Tooltip("Blocks and their rows in the conversation graph.")]
        public DialogueNode[] Nodes = Array.Empty<DialogueNode>();

        #endregion

        #region Methods

        #region Validation

        /// <summary>Checks graph connections and entry triggers before Apply or Play.</summary>
        /// <param name="warning">First block, row or connection to fix.</param>
        /// <param name="orders">Available Orders settings on the destination, if present.</param>
        /// <param name="bound">True when triggers must work on a known destination.</param>
        /// <param name="destination">Object with any local interactions needed by a trigger.</param>
        /// <returns>True if the tree can run with these references.</returns>
        public bool TryValidate(out string warning, OrderSettings orders = null, bool bound = false, GameObject destination = null)
        {
            return DialogueTreeValidation.Validate(this, orders, bound, destination, out warning);
        }

        #endregion

        #endregion
    }
}
