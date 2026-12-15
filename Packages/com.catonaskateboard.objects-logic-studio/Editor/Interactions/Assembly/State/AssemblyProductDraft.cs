using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Keeps recipe edits and local interaction links when Prefab Mode closes.</summary>
    [Serializable]
    internal sealed class AssemblyProductDraft
    {
        #region Fields

        [Header("Assembly Proposal")]
        [Tooltip("Recipe and magnet changes waiting for Apply. Local card links are saved by file ID.")]
        public AssemblyProductSettings Settings = new AssemblyProductSettings();
        [Tooltip("Prefab file ID of the card linked to each ingredient rule.")]
        public long[] TargetIds = Array.Empty<long>();

        #endregion

        #region Methods

        #region Snapshots

        /// <summary>Copies the recipe and stores file IDs for links to cards in the open prefab.</summary>
        /// <param name="source">Saved recipe settings.</param>
        /// <returns>Draft that remains usable after the prefab stage closes.</returns>
        internal static AssemblyProductDraft Capture(AssemblyProductSettings source)
        {
            // Keep asset references as they are. Store local card links by ID because the stage objects can go away.
            AssemblyProductDraft draft = new AssemblyProductDraft
            {
                Settings = ObjectWorkspace.Copy(source),
                TargetIds = new long[source.InteractionRules.Length]
            };
            for (int index = 0; index < source.InteractionRules.Length; index++)
            {
                ObjectInteraction target = source.InteractionRules[index].Target;
                draft.TargetIds[index] = target != null ? ObjectWorkspaceTarget.FileId(target) : 0;
                draft.Settings.InteractionRules[index].Target = null;
            }
            return draft;
        }

        /// <summary>Finds the linked cards in the open prefab before Apply.</summary>
        /// <param name="root">Product root that will receive the settings.</param>
        /// <returns>New settings with file IDs replaced by component references.</returns>
        internal AssemblyProductSettings Resolve(Transform root)
        {
            // Use saved IDs so renaming keeps a link and deletion leaves it missing.
            AssemblyProductSettings result = ObjectWorkspace.Copy(Settings);
            ObjectInteraction[] candidates = root.GetComponentsInChildren<ObjectInteraction>(true);
            for (int index = 0; index < result.InteractionRules.Length; index++)
            {
                result.InteractionRules[index].Target = null;
                if (index >= TargetIds.Length || TargetIds[index] == 0)
                    continue;
                foreach (ObjectInteraction candidate in candidates)
                    if (ObjectWorkspaceTarget.FileId(candidate) == TargetIds[index])
                    {
                        result.InteractionRules[index].Target = candidate;
                        break;
                    }
            }
            return result;
        }

        #endregion

        #endregion
    }
}
