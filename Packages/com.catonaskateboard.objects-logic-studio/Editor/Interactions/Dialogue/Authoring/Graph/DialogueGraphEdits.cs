using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Edits dialogue blocks, rows and links with Unity Undo.</summary>
    internal static class DialogueGraphEdits
    {
        #region Methods

        #region Graph Changes

        /// <summary>Creates the first conversation block and an End block.</summary>
        /// <param name="tree">New unsaved tree.</param>
        internal static void Initialize(DialogueTree tree)
        {
            DialogueNode start = new DialogueNode { Id = Guid.NewGuid().ToString("N"), Name = "Dialogue" };
            DialogueNode end = new DialogueNode { Id = Guid.NewGuid().ToString("N"), Name = "End", End = true };
            tree.Nodes = new[] { start, end };
            tree.Start = start.Id;
        }

        /// <summary>Adds a block with its own ID so later links survive renaming.</summary>
        /// <param name="tree">Dialogue tree draft.</param>
        /// <param name="position">Optional position in the graph canvas.</param>
        /// <returns>The newly added block.</returns>
        internal static DialogueNode Add(DialogueTree tree, Vector2? position = null)
        {
            Undo.RecordObject(tree, "Add dialogue block");
            DialogueNode block = new DialogueNode { Id = Guid.NewGuid().ToString("N"), Name = "New Block" };
            if (position.HasValue)
            {
                block.Position = position.Value;
                block.HasPosition = true;
            }
            List<DialogueNode> nodes = new List<DialogueNode>(tree.Nodes) { block };
            tree.Nodes = nodes.ToArray();
            EditorUtility.SetDirty(tree);
            return block;
        }

        /// <summary>Adds a trigger to a routing block or an entry to a block that shows text.</summary>
        /// <param name="tree">Dialogue tree draft.</param>
        /// <param name="block">Block receiving the row.</param>
        /// <returns>New row ready for a trigger and, where applicable, an entry preset.</returns>
        internal static DialogueRow AddEntry(DialogueTree tree, DialogueNode block)
        {
            bool routing = block.Type == DialogueBlockType.Routing;
            Undo.RecordObject(tree, routing ? "Add routing trigger" : "Add dialogue entry");
            DialogueNode end = block.Type == DialogueBlockType.Dialogue ? Array.Find(tree.Nodes, candidate => candidate is { End: true }) : null;
            DialogueRow row = new DialogueRow { Id = Guid.NewGuid().ToString("N"), Name = routing ? "New Trigger" : "New Entry",
                Next = end?.Id ?? string.Empty };
            List<DialogueRow> entries = new List<DialogueRow>(block.Entries ?? Array.Empty<DialogueRow>()) { row };
            block.Entries = entries.ToArray();
            EditorUtility.SetDirty(tree);
            return row;
        }

        /// <summary>Changes or clears a row's destination and resets the previous route.</summary>
        /// <param name="tree">Dialogue tree draft.</param>
        /// <param name="row">Source entry.</param>
        /// <param name="destination">ID of the target block, or empty to disconnect.</param>
        internal static void Connect(DialogueTree tree, DialogueRow row, string destination)
        {
            if (row.Next == destination)
                return;
            Undo.RecordObject(tree, string.IsNullOrEmpty(destination) ? "Disconnect dialogue row" : "Connect dialogue row");
            row.Next = destination;
            row.Route = default;
            EditorUtility.SetDirty(tree);
        }

        /// <summary>Adds a distinct interruption target to the block's output pin.</summary>
        /// <param name="tree">Dialogue tree draft.</param>
        /// <param name="block">Block that can be interrupted.</param>
        /// <param name="destination">ID of the interruption block.</param>
        internal static void Connect(DialogueTree tree, DialogueNode block, string destination)
        {
            DialogueInterruptionLink[] links = block.Interruptions ?? Array.Empty<DialogueInterruptionLink>();
            if (Array.Exists(links, link => link?.Target == destination))
                return;
            Undo.RecordObject(tree, "Connect interruption block");
            List<DialogueInterruptionLink> updated = new List<DialogueInterruptionLink>(links) { new DialogueInterruptionLink { Target = destination } };
            block.Interruptions = updated.ToArray();
            EditorUtility.SetDirty(tree);
        }

        /// <summary>Removes the selected alternative link from its block.</summary>
        /// <param name="tree">Dialogue tree draft.</param>
        /// <param name="block">Block that owns the link.</param>
        /// <param name="link">Link being removed.</param>
        internal static void Disconnect(DialogueTree tree, DialogueNode block, DialogueInterruptionLink link)
        {
            Undo.RecordObject(tree, "Disconnect interruption block");
            block.Interruptions = Array.FindAll(block.Interruptions, candidate => candidate != link);
            EditorUtility.SetDirty(tree);
        }

        /// <summary>Removes the selection and leaves any broken links visible for repair.</summary>
        /// <param name="tree">Dialogue tree draft.</param>
        /// <param name="blockId">ID of the selected block.</param>
        /// <param name="rowId">ID of the selected row, if one is selected.</param>
        internal static void Remove(DialogueTree tree, string blockId, string rowId)
        {
            DialogueNode block = Array.Find(tree.Nodes, candidate => candidate?.Id == blockId);
            if (block == null)
                return;
            Undo.RecordObject(tree, "Remove dialogue selection");
            if (!string.IsNullOrEmpty(rowId))
                block.Entries = Array.FindAll(block.Entries, row => row?.Id != rowId);
            else
            {
                tree.Nodes = Array.FindAll(tree.Nodes, node => node != block);
                foreach (DialogueNode remaining in tree.Nodes)
                    if (remaining?.Interruptions != null && Array.Exists(remaining.Interruptions, link => link?.Target == blockId))
                        remaining.Interruptions = Array.FindAll(remaining.Interruptions, link => link?.Target != blockId);
            }
            EditorUtility.SetDirty(tree);
        }

        #endregion

        #endregion
    }
}
