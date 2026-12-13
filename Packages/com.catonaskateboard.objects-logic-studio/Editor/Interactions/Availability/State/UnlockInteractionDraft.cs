using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Keeps unlock settings and their prefab links while Prefab Mode closes or reopens.</summary>
    [Serializable]
    internal sealed class UnlockInteractionDraft
    {
        #region Fields

        [Header("Unlock Proposal")]
        [Tooltip("Draft rules with their component links stored as prefab file IDs.")]
        public InteractionUnlockSettings Settings = new InteractionUnlockSettings();
        [Tooltip("Prefab file ID of the interaction affected by this rule.")]
        public long TargetId;
        [Tooltip("Prefab file ID of the interaction used by Replace.")]
        public long ReplacementId;
        [Tooltip("Prefab file ID for each condition's source interaction.")]
        public long[] SourceIds = Array.Empty<long>();

        #endregion

        #region Methods

        #region Snapshots

        /// <summary>Copies the rule and saves file IDs for its prefab component references.</summary>
        /// <param name="source">Unlock settings opened in the prefab.</param>
        /// <returns>A draft that can be reopened after the prefab stage closes.</returns>
        internal static UnlockInteractionDraft Capture(InteractionUnlockSettings source)
        {
            // Store IDs in place of references to the temporary objects in Prefab Mode.
            UnlockInteractionDraft draft = new UnlockInteractionDraft
            {
                Settings = ObjectWorkspace.Copy(source),
                TargetId = source.Target != null ? ObjectWorkspaceTarget.FileId(source.Target) : 0,
                ReplacementId = source.Replacement != null ? ObjectWorkspaceTarget.FileId(source.Replacement) : 0,
                SourceIds = new long[source.Conditions.Length]
            };
            draft.Settings.Target = null;
            draft.Settings.Replacement = null;
            for (int index = 0; index < source.Conditions.Length; index++)
            {
                draft.SourceIds[index] = source.Conditions[index].Source != null ? ObjectWorkspaceTarget.FileId(source.Conditions[index].Source) : 0;
                draft.Settings.Conditions[index].Source = null;
            }
            return draft;
        }

        /// <summary>Rebuilds the saved component references on the current prefab for validation or Apply.</summary>
        /// <param name="root">Root of the prefab being edited or saved.</param>
        /// <returns>Copied settings with component references where the IDs resolve.</returns>
        internal InteractionUnlockSettings Resolve(Transform root)
        {
            // Match file IDs so deleting a component leaves its draft reference missing.
            InteractionUnlockSettings result = ObjectWorkspace.Copy(Settings);
            ObjectInteraction[] candidates = root.GetComponentsInChildren<ObjectInteraction>(true);
            result.Target = Find(candidates, TargetId);
            result.Replacement = Find(candidates, ReplacementId);
            for (int index = 0; index < result.Conditions.Length; index++)
                result.Conditions[index].Source = index < SourceIds.Length ? Find(candidates, SourceIds[index]) : null;
            return result;
        }

        /// <summary>Finds the component with the requested prefab file ID.</summary>
        /// <param name="candidates">Existing components in the prefab.</param>
        /// <param name="identity">Saved component file ID.</param>
        /// <returns>The same component or null after removal.</returns>
        private static ObjectInteraction Find(ObjectInteraction[] candidates, long identity)
        {
            // Only ordinary interactions can be a condition source or target.
            foreach (ObjectInteraction candidate in candidates)
                if (candidate is not ObjectInteractionUnlock && identity != 0 && ObjectWorkspaceTarget.FileId(candidate) == identity)
                    return candidate;
            return null;
        }

        #endregion

        #endregion
    }
}
