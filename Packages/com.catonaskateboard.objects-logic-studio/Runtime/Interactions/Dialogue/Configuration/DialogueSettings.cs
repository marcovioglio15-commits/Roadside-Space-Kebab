using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Events that can make a dialogue row available.</summary>
    public enum DialogueTrigger { Proximity, InputAction, Consumption, SpawnArrival, OnEnter, Ejection, Contact }
    /// <summary>Ways a dialogue block can choose among matching rows.</summary>
    public enum DialogueSelection { Sequence, Random, WeightedRandom, FirstMatching }
    /// <summary>Where the dialogue restarts after losing range, sight or availability.</summary>
    public enum DialogueInterruption { Resume, Restart, RestartTree }

    /// <summary>Stores the text and optional speaker for one page.</summary>
    [Serializable]
    public sealed class DialogueLine
    {
        #region Fields

        [Header("Page")]
        [Tooltip("Optional speaker shown above this page.")]
        public string Speaker = string.Empty;
        [Tooltip("Text shown on this page. Add another page in the entry for another press.")]
        [TextArea(3, 10)]
        public string Text = string.Empty;

        #endregion
    }

    /// <summary>Sets which dialogue tree a card uses and how its pages behave by default.</summary>
    [Serializable]
    public sealed class DialogueSettings : DialoguePolicy
    {
        #region Fields

        [Header("Dialogue Tree")]
        [Tooltip("Default dialogue tree for this object.")]
        public DialogueTree Tree;
        [Tooltip("Allow different dialogue trees at selected spawn counts.")]
        public bool UseSpawnTrees;
        [Tooltip("Use Exact for one spawn and From for that spawn onward. Exact wins over the latest matching From rule.")]
        public DialogueSpawnTree[] SpawnTrees = Array.Empty<DialogueSpawnTree>();
        #endregion

        #region Methods

        /// <summary>True when a tree can use the card's Start Action.</summary>
        public bool NeedsStartAction
        {
            get
            {
                // Show the field while no default tree has been assigned.
                if (Tree == null || NeedsAction(Tree))
                    return true;
                if (UseSpawnTrees && SpawnTrees != null)
                    foreach (DialogueSpawnTree rule in SpawnTrees)
                        if (rule?.Tree != null && NeedsAction(rule.Tree))
                            return true;
                return false;
            }
        }

        /// <summary>Looks for Input Action rows without a button of their own.</summary>
        /// <param name="tree">Dialogue tree to check.</param>
        /// <returns>True when a trigger relies on the local Start Action.</returns>
        private static bool NeedsAction(DialogueTree tree)
        {
            // Draft assets can contain empty blocks or rows until the tree is applied.
            if (tree.Nodes != null)
                foreach (DialogueNode block in tree.Nodes)
                    if (block is { End: false, Entries: not null })
                        foreach (DialogueRow row in block.Entries)
                            if (row?.Trigger != null && row.Trigger.Type == DialogueTrigger.InputAction && row.Trigger.Action == null)
                                return true;
            return false;
        }

        #region Validation

        /// <summary>Checks the card defaults and every tree it can use for this object.</summary>
        /// <param name="warning">First rule, policy or tree to fix.</param>
        /// <param name="orders">Available Orders settings on the destination, if present.</param>
        /// <param name="bound">True when checking a known destination object.</param>
        /// <param name="destination">Object that supplies the local interactions used by triggers.</param>
        /// <returns>True when the default tree and all enabled spawn rules are valid.</returns>
        public bool TryValidate(out string warning, OrderSettings orders = null, bool bound = false, GameObject destination = null)
        {
            if (!TryValidatePolicy(out warning))
                return false;
            warning = "Assign a complete Dialogue Tree preset.";
            if (Tree == null || !Tree.TryValidate(out warning, orders, bound, destination))
                return false;
            // Check spawn rules only when they can replace the default tree.
            if (UseSpawnTrees)
            {
                warning = "Add at least one complete spawn tree rule.";
                if (SpawnTrees == null || SpawnTrees.Length == 0)
                    return false;
                HashSet<(OrderSpawnMatch, int)> rules = new HashSet<(OrderSpawnMatch, int)>();
                foreach (DialogueSpawnTree rule in SpawnTrees)
                {
                    warning = "Spawn rules need a positive occurrence, a tree and a unique Exact/From pair.";
                    if (rule == null || rule.Spawn <= 0 || rule.Tree == null || !rules.Add((rule.Match, rule.Spawn))
                        || rule.Match is not (OrderSpawnMatch.Exact or OrderSpawnMatch.From))
                        return false;
                    if (!rule.Tree.TryValidate(out warning, orders, bound, destination))
                        return false;
                }
            }
            warning = string.Empty;
            return true;
        }

        /// <summary>Picks the dialogue tree used for this spawn.</summary>
        /// <param name="spawn">Prefab spawn number, starting at one.</param>
        /// <returns>The exact override, latest threshold or default tree.</returns>
        public DialogueTree ResolveTree(int spawn)
        {
            DialogueTree selected = Tree;
            int threshold = 0;
            // Return an exact match immediately and track the highest From match.
            if (UseSpawnTrees && SpawnTrees != null)
                foreach (DialogueSpawnTree rule in SpawnTrees)
                    if (rule?.Tree != null && rule.Spawn <= spawn)
                    {
                        if (rule.Match == OrderSpawnMatch.Exact && rule.Spawn == spawn)
                            return rule.Tree;
                        if (rule.Match == OrderSpawnMatch.From && rule.Spawn > threshold)
                        {
                            selected = rule.Tree;
                            threshold = rule.Spawn;
                        }
                    }
            return selected;
        }

        #endregion

        #endregion
    }
}
