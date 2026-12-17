using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Keeps independent block and color copies for the dialogue graph windows.</summary>
    internal static class DialogueGraphClipboard
    {
        #region State

        private static DialogueNode copiedBlock;
        internal static Color? Color { get; set; }
        internal static bool HasBlock => copiedBlock != null;

        #endregion

        #region Methods

        /// <summary>Copies the block settings and rows for a new, unconnected block.</summary>
        /// <param name="block">Block selected from the context menu.</param>
        internal static void CopyBlock(DialogueNode block)
        {
            copiedBlock = ObjectWorkspace.Copy(block);
            copiedBlock.Interruptions = Array.Empty<DialogueInterruptionLink>();
            foreach (DialogueRow row in copiedBlock.Entries ?? Array.Empty<DialogueRow>())
            {
                if (row == null)
                    continue;
                row.Next = string.Empty;
                row.Route = default;
                row.HasColor = false;
                row.Color = default;
            }
        }

        /// <summary>Pastes a separate block with fresh block and row IDs.</summary>
        /// <param name="tree">Graph draft that receives the new block.</param>
        /// <param name="position">Position where the copy should appear.</param>
        /// <returns>The pasted block, or null when the clipboard is empty.</returns>
        internal static DialogueNode PasteBlock(DialogueTree tree, Vector2 position)
        {
            if (copiedBlock == null)
                return null;
            DialogueNode block = ObjectWorkspace.Copy(copiedBlock);
            block.Id = Guid.NewGuid().ToString("N");
            block.Position = position;
            block.HasPosition = true;
            foreach (DialogueRow row in block.Entries ?? Array.Empty<DialogueRow>())
                if (row != null)
                    row.Id = Guid.NewGuid().ToString("N");
            Undo.RecordObject(tree, "Paste dialogue block");
            List<DialogueNode> blocks = new List<DialogueNode>(tree.Nodes) { block };
            tree.Nodes = blocks.ToArray();
            EditorUtility.SetDirty(tree);
            return block;
        }

        #endregion
    }
}
