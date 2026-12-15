using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Chooses full completion or a dialogue block and optional entry.</summary>
    [Serializable]
    public sealed class DialogueStepReference
    {
        #region Fields

        [Header("Dialogue Step")]
        [Tooltip("Block to watch. Leave empty to wait for full dialogue completion.")]
        [HideInInspector]
        public string Block = string.Empty;
        [Tooltip("Entry to watch. Leave empty to accept any completed entry in the block.")]
        [HideInInspector]
        public string Entry = string.Empty;

        #endregion

        #region Methods

        #region Matching

        /// <summary>Checks that the chosen step still exists in the dialogue or one of its spawn trees.</summary>
        /// <param name="source">Resolved completion source.</param>
        /// <param name="warning">Receives a warning when the block or entry is missing.</param>
        /// <returns>True when full completion is selected or an applicable tree contains the step.</returns>
        public bool TryValidate(ObjectInteraction source, out string warning)
        {
            warning = string.Empty;
            if (string.IsNullOrEmpty(Block))
                return true;
            // A step can belong to the default tree or an enabled spawn tree.
            if (source is ObjectDialogue dialogue)
            {
                if (Contains(dialogue.Settings.Tree))
                    return true;
                if (dialogue.Settings.UseSpawnTrees && dialogue.Settings.SpawnTrees != null)
                    foreach (DialogueSpawnTree rule in dialogue.Settings.SpawnTrees)
                        if (rule != null && Contains(rule.Tree))
                            return true;
            }
            warning = "Choose a dialogue block or entry that shows a page.";
            return false;
        }

        /// <summary>Checks one tree for the selected block and entry.</summary>
        /// <param name="tree">Tree to search, if present.</param>
        /// <returns>True when the selected block contains a matching entry.</returns>
        private bool Contains(DialogueTree tree)
        {
            if (tree?.Nodes == null)
                return false;
            foreach (DialogueNode block in tree.Nodes)
                if (block is { End: false, Type: not DialogueBlockType.Routing, Entries: not null } && block.Id == Block)
                    foreach (DialogueRow row in block.Entries)
                        if (row != null && (string.IsNullOrEmpty(Entry) || row.Id == Entry))
                            return true;
            return false;
        }

        /// <summary>Checks whether a signal is the chosen completion or dialogue step.</summary>
        /// <param name="source">Interaction that sent the signal.</param>
        /// <param name="moment">Moment the interaction reported.</param>
        /// <returns>True when the signal matches this choice.</returns>
        public bool Matches(ObjectInteraction source, InteractionMoment moment)
        {
            // A specific block uses Progressed. An empty block waits for Completed.
            if (string.IsNullOrEmpty(Block))
                return moment == InteractionMoment.Completed;
            return moment == InteractionMoment.Progressed && source is ObjectDialogue dialogue && dialogue.CompletedBlock == Block
                && (string.IsNullOrEmpty(Entry) || dialogue.CompletedEntry == Entry);
        }

        #endregion

        #endregion
    }
}
