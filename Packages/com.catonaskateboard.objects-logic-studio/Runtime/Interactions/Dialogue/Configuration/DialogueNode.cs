using System;
using UnityEngine;
using UnityEngine.Serialization;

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
        [Tooltip("Block reached after the final page. An empty interruption return resumes its source.")]
        [HideInInspector]
        public string Next = string.Empty;
        [Tooltip("Open the specified return block or restart the interrupted page on the closing click. Waiting and routing blocks keep checking their own triggers.")]
        public bool OpenReturnImmediately = true;
        [Tooltip("Use the saved arrow color in the tree editor.")]
        [HideInInspector]
        public bool HasColor;
        [Tooltip("Color of this entry's arrow in the tree editor.")]
        [HideInInspector]
        public Color Color;
        [Tooltip("Fixed points on this row's arrow in the tree editor.")]
        [HideInInspector]
        public DialogueWaypoints Route;
        [Tooltip("Optional tint for this row's output or return pin.")]
        [HideInInspector]
        public DialoguePinColor OutputPin;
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
        [Tooltip("Choose a dialogue, a trigger-only route, or a block that can interrupt linked blocks.")]
        [FormerlySerializedAs("Routing")]
        public DialogueBlockType Type;
        [Tooltip("Check this interruption from every other active block. Enabling this removes its explicit interruption inputs.")]
        public bool AlwaysInterrupt;
        [Tooltip("Interruption blocks whose triggers are checked while this block is active, in link order when priorities tie.")]
        [HideInInspector]
        public DialogueInterruptionLink[] Interruptions = Array.Empty<DialogueInterruptionLink>();
        [Tooltip("Optional tint for the regular input pin.")]
        [HideInInspector]
        public DialoguePinColor InputPin;
        [Tooltip("Optional tint for the interruption input pin.")]
        [HideInInspector]
        public DialoguePinColor InterruptionInputPin;
        [Tooltip("Optional tint for the interruption output pin.")]
        [HideInInspector]
        public DialoguePinColor InterruptionOutputPin;
        [Tooltip("Use the saved block color in the tree editor.")]
        [HideInInspector]
        public bool HasColor;
        [Tooltip("Color of this block in the tree editor.")]
        [HideInInspector]
        public Color Color;
        [Tooltip("Groups of settings this block uses in place of the card's defaults.")]
        public DialoguePolicySection Overrides;
        [Tooltip("Settings used by the selected override groups.")]
        public DialoguePolicy Policy = new DialoguePolicy();
        [Tooltip("Choose the first matching row, cycle eligible rows, or select randomly.")]
        public DialogueSelection Selection = DialogueSelection.FirstMatching;
        [Tooltip("Rows the block can choose from. Each row has its own trigger and destination.")]
        public DialogueRow[] Entries = Array.Empty<DialogueRow>();

        #endregion

        #region Properties

        /// <summary>Whether this block can interrupt other blocks without explicit interruption links.</summary>
        public bool IsGlobalInterruption => !End && Type == DialogueBlockType.Interruption && AlwaysInterrupt;

        #endregion
    }
}
