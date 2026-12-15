using System.Collections.Generic;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Prepares the settings for each block when a dialogue tree becomes active.</summary>
    internal sealed class DialoguePolicyCache
    {
        #region State
        private readonly Dictionary<DialogueNode, DialoguePolicy> policies = new Dictionary<DialogueNode, DialoguePolicy>();
        private readonly List<DialogueNode> alwaysInterruptions = new List<DialogueNode>();
        private DialoguePolicy defaults;
        #endregion

        #region Properties

        /// <summary>Tree-wide interruption blocks in their saved graph order.</summary>
        internal IReadOnlyList<DialogueNode> AlwaysInterruptions => alwaysInterruptions;

        #endregion

        #region Methods
        #region Resolution
        /// <summary>Saves the card defaults and prepares settings for blocks that override them.</summary>
        /// <param name="tree">Tree chosen for this spawn, or null when unavailable.</param>
        /// <param name="settings">Default settings on the Dialogue card.</param>
        internal void Configure(DialogueTree tree, DialoguePolicy settings)
        {
            policies.Clear();
            alwaysInterruptions.Clear();
            defaults = settings;
            if (tree == null)
                return;
            foreach (DialogueNode node in tree.Nodes)
            {
                if (!node.End && node.Overrides != DialoguePolicySection.None)
                    policies.Add(node, Compose(settings, node.Policy, node.Overrides));
                if (node.IsGlobalInterruption)
                    alwaysInterruptions.Add(node);
            }
        }

        /// <summary>Gets the settings used when a block is checked or shown.</summary>
        /// <param name="node">Block being considered.</param>
        /// <returns>Block settings with its overrides applied, or the card defaults.</returns>
        internal DialoguePolicy Resolve(DialogueNode node)
        {
            // Returning the same policy keeps saved sight state for this block.
            return node != null && policies.TryGetValue(node, out DialoguePolicy policy) ? policy : defaults;
        }

        /// <summary>Copies the card settings and replaces the groups selected on the block.</summary>
        /// <param name="settings">Settings from the Dialogue card.</param>
        /// <param name="replacement">Settings from the block.</param>
        /// <param name="sections">Groups the block replaces.</param>
        /// <returns>Settings used when the conversation reaches the block.</returns>
        private static DialoguePolicy Compose(DialoguePolicy settings, DialoguePolicy replacement, DialoguePolicySection sections)
        {
            DialoguePolicy policy = settings.Copy();
            if ((sections & DialoguePolicySection.Range) != 0)
            {
                policy.Distance = replacement.Distance;
                policy.RangeMode = replacement.RangeMode;
                policy.ExitDistance = replacement.ExitDistance;
                policy.Priority = replacement.Priority;
                policy.PreferSingleActions = replacement.PreferSingleActions;
                policy.PreferredActions = replacement.PreferredActions;
            }
            if ((sections & DialoguePolicySection.Cursor) != 0)
            {
                policy.RequireSightToStart = replacement.RequireSightToStart;
                policy.RequireSightToContinue = replacement.RequireSightToContinue;
                policy.HideWhenSightLost = replacement.HideWhenSightLost;
                policy.ObstacleMask = replacement.ObstacleMask;
            }
            if ((sections & DialoguePolicySection.Replay) != 0)
            {
                policy.Interruption = replacement.Interruption;
                policy.ReplayOnReturn = replacement.ReplayOnReturn;
                policy.ReplayOnInput = replacement.ReplayOnInput;
            }
            if ((sections & DialoguePolicySection.Box) != 0)
                policy.Box = replacement.Box;
            if ((sections & DialoguePolicySection.Audio) != 0)
                policy.Audio = replacement.Audio;
            if ((sections & DialoguePolicySection.InterruptionBlock) != 0)
            {
                policy.AllowSelfInterruption = replacement.AllowSelfInterruption;
                policy.InterruptionCooldown = replacement.InterruptionCooldown;
            }
            return policy;
        }
        #endregion
        #endregion
    }
}
