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

        /// <summary>Copies the block and its outgoing links at their current graph positions.</summary>
        /// <param name="block">Block selected from the context menu.</param>
        /// <param name="position">Current block position, including automatic layout.</param>
        internal static void CopyBlock(DialogueNode block, Vector2 position)
        {
            copiedBlock = ObjectWorkspace.Copy(block);
            copiedBlock.Position = position;
        }

        /// <summary>Pastes a separate block with fresh IDs and any outgoing destinations available in the draft.</summary>
        /// <param name="tree">Graph draft that receives the new block.</param>
        /// <param name="position">Position where the copy should appear.</param>
        /// <returns>The pasted block, or null when the clipboard is empty.</returns>
        internal static DialogueNode PasteBlock(DialogueTree tree, Vector2 position)
        {
            if (copiedBlock == null)
                return null;
            DialogueNode block = ObjectWorkspace.Copy(copiedBlock);
            string originalId = block.Id;
            Vector2 offset = position - block.Position;
            block.Id = Guid.NewGuid().ToString("N");
            block.Position = position;
            block.HasPosition = true;
            foreach (DialogueRow row in block.Entries ?? Array.Empty<DialogueRow>())
            {
                if (row == null)
                    continue;
                row.Id = Guid.NewGuid().ToString("N");
                DialogueNode target = FindTarget(tree, block, originalId, row.Next);
                if (target != null && (block.Type == DialogueBlockType.Routing && (target.End || target.Type != DialogueBlockType.Dialogue)
                    || block.Type == DialogueBlockType.Dialogue && !target.End && target.Type == DialogueBlockType.Interruption
                    || block.Type == DialogueBlockType.Interruption && target == block))
                    target = null;
                bool lostTarget = target == null && !string.IsNullOrEmpty(row.Next);
                row.Next = target?.Id ?? string.Empty;
                if (target != null)
                    Translate(ref row.Route, offset);
                else if (lostTarget)
                    row.Route = default;
            }
            List<DialogueInterruptionLink> links = new List<DialogueInterruptionLink>();
            foreach (DialogueInterruptionLink link in block.Interruptions ?? Array.Empty<DialogueInterruptionLink>())
            {
                DialogueNode target = link != null ? FindTarget(tree, block, originalId, link.Target) : null;
                if (target == null || target.End || target.Type != DialogueBlockType.Interruption || target.IsGlobalInterruption)
                    continue;
                link.Target = target.Id;
                Translate(ref link.Route, offset);
                links.Add(link);
            }
            block.Interruptions = links.ToArray();
            Undo.RecordObject(tree, "Paste dialogue block");
            List<DialogueNode> blocks = new List<DialogueNode>(tree.Nodes) { block };
            tree.Nodes = blocks.ToArray();
            EditorUtility.SetDirty(tree);
            return block;
        }

        /// <summary>Resolves an outgoing connection, including a link back to the copied block itself.</summary>
        /// <param name="tree">Destination tree.</param>
        /// <param name="copy">Block being pasted.</param>
        /// <param name="originalId">ID of the block that was copied.</param>
        /// <param name="targetId">Original target of the connection.</param>
        /// <returns>Target available in the pasted tree, or null.</returns>
        private static DialogueNode FindTarget(DialogueTree tree, DialogueNode copy, string originalId, string targetId)
        {
            if (string.IsNullOrEmpty(targetId))
                return null;
            return originalId == targetId ? copy : Array.Find(tree.Nodes, node => node?.Id == targetId);
        }

        /// <summary>Moves fixed points by the same amount as the pasted block.</summary>
        /// <param name="route">Outgoing route on the copied block.</param>
        /// <param name="offset">Distance between the original and the pasted block positions.</param>
        private static void Translate(ref DialogueWaypoints route, Vector2 offset)
        {
            if (route.Points == null)
                return;
            for (int index = 0; index < route.Points.Length; index++)
                route.Points[index] += offset;
        }

        #endregion
    }
}
