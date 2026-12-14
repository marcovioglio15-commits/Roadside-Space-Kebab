using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Checks dialogue blocks, row triggers and links before a graph can run.</summary>
    internal static class DialogueTreeValidation
    {
        #region Methods

        #region Validation

        /// <summary>Checks that the graph has valid pages, triggers and destinations and can wait between loops.</summary>
        /// <param name="tree">Dialogue tree to check.</param>
        /// <param name="orders">Available Orders settings for checking consumption triggers.</param>
        /// <param name="bound">True when the tree is checked for a specific object.</param>
        /// <param name="destination">Object that supplies local interactions.</param>
        /// <param name="warning">First issue to fix, or an empty string when valid.</param>
        /// <returns>True when the graph can run.</returns>
        internal static bool Validate(DialogueTree tree, OrderSettings orders, bool bound, GameObject destination, out string warning)
        {
            warning = "Assign a tree with a Start block and at least one End block.";
            if (tree == null || tree.Nodes == null || tree.Nodes.Length == 0)
                return false;
            Dictionary<string, DialogueNode> nodes = new Dictionary<string, DialogueNode>();
            HashSet<string> rows = new HashSet<string>();
            bool hasEnd = false;
            // Index block IDs before checking where the rows point.
            foreach (DialogueNode node in tree.Nodes)
            {
                warning = "Every block needs a unique key and a title.";
                if (node == null || string.IsNullOrEmpty(node.Id) || string.IsNullOrWhiteSpace(node.Name) || !nodes.TryAdd(node.Id, node))
                    return false;
                hasEnd |= node.End;
            }
            warning = "Choose an existing Start block and include an End block.";
            if (!hasEnd || string.IsNullOrEmpty(tree.Start) || !nodes.TryGetValue(tree.Start, out DialogueNode start)
                || start.End || start.Type == DialogueBlockType.Interruption)
                return false;
            if (!string.IsNullOrEmpty(tree.ArrivalBlock) && (!nodes.TryGetValue(tree.ArrivalBlock, out DialogueNode arrival)
                || arrival.End || arrival.Type != DialogueBlockType.Dialogue))
            {
                warning = "Choose a conversation block for spawn arrival.";
                return false;
            }
            bool ejectionChecked = destination == null;
            // End blocks close the graph and need no rows.
            foreach (DialogueNode node in tree.Nodes)
            {
                if (node.End)
                    continue;
                bool interruption = node.Type == DialogueBlockType.Interruption;
                bool routing = node.Type == DialogueBlockType.Routing;
                warning = node.Name + ": choose a supported block type.";
                if (node.Type is not (DialogueBlockType.Dialogue or DialogueBlockType.Routing or DialogueBlockType.Interruption))
                    return false;
                if (!ValidateInterruptions(node, nodes, out warning))
                    return false;
                DialoguePolicySection sections = interruption ? node.Overrides : node.Overrides & ~DialoguePolicySection.InterruptionBlock;
                warning = node.Name + ": configure the selected dialogue override sections.";
                if (sections != DialoguePolicySection.None
                    && (node.Policy == null || !node.Policy.TryValidatePolicy(out warning, sections)))
                    return false;
                warning = node.Name + ": add at least one entry and choose a supported selection mode.";
                if (node.Entries == null || node.Entries.Length == 0
                    || node.Selection is not (DialogueSelection.FirstMatching or DialogueSelection.Sequence or DialogueSelection.Random or DialogueSelection.WeightedRandom))
                    return false;
                foreach (DialogueRow row in node.Entries)
                {
                    warning = node.Name + (routing
                        ? ": each routing row needs a unique ID, a trigger and a destination."
                        : ": each entry needs a unique ID, a dialogue entry and a trigger.");
                    if (row == null || string.IsNullOrEmpty(row.Id) || !rows.Add(row.Id) || !routing && row.Entry == null || row.Trigger == null)
                        return false;
                    DialogueNode next = null;
                    if ((!interruption || !string.IsNullOrEmpty(row.Next)) && (string.IsNullOrEmpty(row.Next) || !nodes.TryGetValue(row.Next, out next)))
                    {
                        warning = node.Name + " / " + row.Name + ": choose an existing destination block.";
                        return false;
                    }
                    if (routing && (next.End || next.Type != DialogueBlockType.Dialogue))
                    {
                        warning = node.Name + ": routing entries must lead to conversation blocks.";
                        return false;
                    }
                    if (!interruption && next.Type == DialogueBlockType.Interruption && !next.End)
                    {
                        warning = node.Name + ": use an interruption pin to link to an Interruption block.";
                        return false;
                    }
                    if (interruption && next == node)
                    {
                        warning = node.Name + " / " + row.Name + ": return to the source or choose a different block.";
                        return false;
                    }
                    if (!routing && !row.Entry.TryValidate(out warning) || !row.Trigger.TryValidate(orders, bound, out warning))
                    {
                        warning = node.Name + " / " + row.Name + ": " + warning;
                        return false;
                    }
                    // Check the shared Self-Ejection card only once.
                    if (!ejectionChecked && row.Trigger.Type == DialogueTrigger.Ejection)
                    {
                        if (!row.Trigger.TryValidateDestination(destination, out warning))
                            return false;
                        ejectionChecked = true;
                    }
                    warning = node.Name + ": weights must be finite and non-negative.";
                    if (node.Selection == DialogueSelection.WeightedRandom && (!float.IsFinite(row.Weight) || row.Weight < 0f))
                        return false;
                }
                if (!routing && node.Selection == DialogueSelection.WeightedRandom
                    && !System.Array.Exists(node.Entries, row => row.Weight > 0f))
                {
                    warning = node.Name + ": Weighted Random needs at least one entry with a positive weight.";
                    return false;
                }
            }
            HashSet<string> path = new HashSet<string>();
            HashSet<string> complete = new HashSet<string>();
            // Check every block, including branches reached by arrivals.
            foreach (DialogueNode node in tree.Nodes)
                if (AutomaticLoop(node, nodes, path, complete))
                {
                    warning = "An On Enter loop needs a trigger that waits for a new event.";
                    return false;
                }
            warning = string.Empty;
            return true;
        }

        /// <summary>Checks that the alternative pin leads to distinct interruption blocks.</summary>
        /// <param name="node">Block that can be interrupted.</param>
        /// <param name="nodes">Blocks by ID.</param>
        /// <param name="warning">First invalid interruption link.</param>
        /// <returns>True when all linked blocks can receive an interruption.</returns>
        private static bool ValidateInterruptions(DialogueNode node, Dictionary<string, DialogueNode> nodes, out string warning)
        {
            warning = string.Empty;
            if (node.Interruptions == null || node.Interruptions.Length == 0)
                return true;
            HashSet<string> targets = new HashSet<string>();
            foreach (DialogueInterruptionLink link in node.Interruptions)
                if (string.IsNullOrEmpty(link?.Target) || !nodes.TryGetValue(link.Target, out DialogueNode target)
                    || target.End || target.Type != DialogueBlockType.Interruption || !targets.Add(link.Target))
                {
                    warning = node.Name + ": interruption links need distinct Interruption blocks as destinations.";
                    return false;
                }
            return true;
        }

        /// <summary>Looks for a loop that can repeat through On Enter rows alone.</summary>
        /// <param name="node">Block being checked.</param>
        /// <param name="nodes">Blocks by ID.</param>
        /// <param name="path">Blocks on the current chain of On Enter links.</param>
        /// <param name="complete">Blocks already checked for a loop.</param>
        /// <returns>True if an On Enter link returns to a block on the current path.</returns>
        private static bool AutomaticLoop(DialogueNode node, Dictionary<string, DialogueNode> nodes, HashSet<string> path, HashSet<string> complete)
        {
            if (node.End || node.Type == DialogueBlockType.Interruption || complete.Contains(node.Id))
                return false;
            // Visiting a block again on the same path closes a loop.
            if (!path.Add(node.Id))
                return true;
            foreach (DialogueRow row in node.Entries)
                if (row.Trigger.Type == DialogueTrigger.OnEnter && AutomaticLoop(nodes[row.Next], nodes, path, complete))
                    return true;
            path.Remove(node.Id);
            complete.Add(node.Id);
            return false;
        }

        #endregion

        #endregion
    }
}
