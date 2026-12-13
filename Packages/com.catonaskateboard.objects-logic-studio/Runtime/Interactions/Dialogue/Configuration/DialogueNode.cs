using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Links a trigger, optional pages and a destination in one graph row.</summary>
    [Serializable]
    public sealed class DialogueRow
    {
        #region Fields

        [Header("Entry")]
        [Tooltip("Row ID saved by the graph. Reordering the rows keeps this ID.")]
        [HideInInspector]
        public string Id = string.Empty;
        [Tooltip("Label shown on this row in the graph.")]
        public string Name = "Entry";
        [Tooltip("Speaker and pages shown by this row.")]
        public DialogueEntry Entry;
        [Tooltip("Event that makes this row eligible while its block is active.")]
        public DialogueTriggerPreset Trigger;
        [Tooltip("Block reached after the final page. Routing rows go there immediately.")]
        [HideInInspector]
        public string Next = string.Empty;
        [Tooltip("Relative chance when the block uses Weighted Random. Zero excludes this row.")]
        [Range(0f, 10f)]
        public float Weight = 1f;

        #endregion
    }

    /// <summary>Groups alternative rows at one point in a dialogue tree.</summary>
    [Serializable]
    public sealed class DialogueNode
    {
        #region Fields

        [Header("Block")]
        [Tooltip("Block ID used by connections. Renaming or moving the block keeps this ID.")]
        [HideInInspector]
        public string Id = string.Empty;
        [Tooltip("Title shown on this block in the graph.")]
        public string Name = "Dialogue";
        [Tooltip("Position saved when the block is dragged in the graph.")]
        [HideInInspector]
        public Vector2 Position;
        [Tooltip("Use the saved position instead of the default graph layout.")]
        [HideInInspector]
        public bool HasPosition;
        [Tooltip("Finish this tree when the flow reaches this block.")]
        public bool End;
        [Tooltip("Use this block's triggers to choose the next block without showing a page.")]
        public bool Routing;
        [Tooltip("Groups of settings this block uses in place of the card's defaults.")]
        public DialoguePolicySection Overrides;
        [Tooltip("Settings used by the selected override groups.")]
        public DialoguePolicy Policy = new DialoguePolicy();
        [Tooltip("Choose the first matching row, cycle eligible rows, or select randomly.")]
        public DialogueSelection Selection = DialogueSelection.FirstMatching;
        [Tooltip("Rows the block can choose from. Each row has its own trigger and destination.")]
        public DialogueRow[] Entries = Array.Empty<DialogueRow>();

        #endregion
    }
}
