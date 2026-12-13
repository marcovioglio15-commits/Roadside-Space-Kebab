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
            if (!hasEnd || string.IsNullOrEmpty(tree.Start) || !nodes.ContainsKey(tree.Start))
                return false;
            if (!string.IsNullOrEmpty(tree.ArrivalBlock) && (!nodes.TryGetValue(tree.ArrivalBlock, out DialogueNode arrival) || arrival.End || arrival.Routing))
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
                warning = node.Name + ": configure the selected dialogue override sections.";
                if (node.Overrides != DialoguePolicySection.None
                    && (node.Policy == null || !node.Policy.TryValidatePolicy(out warning, node.Overrides)))
                    return false;
                warning = node.Name + ": add at least one entry and choose a supported selection mode.";
                if (node.Entries == null || node.Entries.Length == 0
                    || node.Selection is not (DialogueSelection.FirstMatching or DialogueSelection.Sequence or DialogueSelection.Random or DialogueSelection.WeightedRandom))
                    return false;
                foreach (DialogueRow row in node.Entries)
                {
                    warning = node.Name + (node.Routing
                        ? ": each routing row needs a unique ID, a trigger and a destination."
                        : ": each row needs a unique ID, text, a trigger and a destination.");
                    if (row == null || string.IsNullOrEmpty(row.Id) || !rows.Add(row.Id) || !node.Routing && row.Entry == null || row.Trigger == null
                        || string.IsNullOrEmpty(row.Next) || !nodes.TryGetValue(row.Next, out DialogueNode next))
                        return false;
                    if (node.Routing && (next.End || next.Routing))
                    {
                        warning = node.Name + ": routing entries must lead to conversation blocks.";
                        return false;
                    }
                    if (!node.Routing && !row.Entry.TryValidate(out warning) || !row.Trigger.TryValidate(orders, bound, out warning))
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

        /// <summary>Looks for a loop that can repeat through On Enter rows alone.</summary>
        /// <param name="node">Block being checked.</param>
        /// <param name="nodes">Blocks by ID.</param>
        /// <param name="path">Blocks on the current chain of On Enter links.</param>
        /// <param name="complete">Blocks already checked for a loop.</param>
        /// <returns>True if an On Enter link returns to a block on the current path.</returns>
        private static bool AutomaticLoop(DialogueNode node, Dictionary<string, DialogueNode> nodes, HashSet<string> path, HashSet<string> complete)
        {
            if (node.End || complete.Contains(node.Id))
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
