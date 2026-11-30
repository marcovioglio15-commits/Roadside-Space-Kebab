using System.Collections.Generic;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Resolves branch overrides once per dialogue activation and keeps policy identities stable during selection.</summary>
    internal sealed class DialoguePolicyCache
    {
        #region State
        private readonly Dictionary<DialogueNode, DialoguePolicy> policies = new Dictionary<DialogueNode, DialoguePolicy>();
        private DialoguePolicy defaults;
        #endregion

        #region Methods
        #region Resolution
        /// <summary>Prepares only branches that replace settings; unchanged branches share the interaction policy.</summary>
        /// <param name="tree">Validated spawn-selected conversation, or null when unavailable.</param>
        /// <param name="settings">Interaction values inherited by unchecked sections.</param>
        internal void Configure(DialogueTree tree, DialoguePolicy settings)
        {
            // Build during activation, never during per-frame routing or page printing.
            policies.Clear();
            defaults = settings;
            if (tree == null)
                return;
            foreach (DialogueNode node in tree.Nodes)
                if (!node.End && node.Overrides != DialoguePolicySection.None)
                    policies.Add(node, Compose(settings, node.Policy, node.Overrides));
        }

        /// <summary>Returns the same resolved object whenever routing revisits a branch.</summary>
        /// <param name="node">Branch being considered or presented.</param>
        /// <returns>Its merged policy, or the interaction's unchanged defaults.</returns>
        internal DialoguePolicy Resolve(DialogueNode node)
        {
            // Stable references preserve cursor interruption state across repeated eligibility checks.
            return node != null && policies.TryGetValue(node, out DialoguePolicy policy) ? policy : defaults;
        }

        /// <summary>Combines complete sections without mutating either shared configuration.</summary>
        /// <param name="settings">Interaction values.</param>
        /// <param name="replacement">Branch values used by selected sections.</param>
        /// <param name="sections">Sections explicitly replaced by this branch.</param>
        /// <returns>A policy retaining inherited values for every unchecked section.</returns>
        private static DialoguePolicy Compose(DialoguePolicy settings, DialoguePolicy replacement, DialoguePolicySection sections)
        {
            // Copy once, then replace only selected sections. Playback never modifies nested settings.
            DialoguePolicy policy = settings.Copy();
            if ((sections & DialoguePolicySection.Range) != 0)
            {
                policy.Distance = replacement.Distance;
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
            return policy;
        }
        #endregion
        #endregion
    }
}
