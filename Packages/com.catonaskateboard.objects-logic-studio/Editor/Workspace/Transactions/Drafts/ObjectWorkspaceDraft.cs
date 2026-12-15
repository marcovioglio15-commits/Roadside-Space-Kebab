using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Stores a card draft and its saved copy while another card is selected.</summary>
    [Serializable]
    internal sealed class ObjectWorkspaceDraft
    {
        #region Fields

        [Header("Draft")]
        [Tooltip("Saved key used to find this draft again.")]
        public string Key;
        [Tooltip("Object and prefab linked to this draft.")]
        public ObjectWorkspaceTarget Target;
        [Tooltip("File ID of the selected card.")]
        public long SelectedId;
        [Tooltip("Whether this card has pending settings.")]
        public bool Changed;
        [Tooltip("Tool category used to show this card.")]
        public ObjectInteractionCategory Category;
        [Tooltip("Source preset version saved before editing.")]
        public string SourceBaseline;
        [Tooltip("Pending hover settings.")]
        public HoverConfiguration Hover;
        [Tooltip("Hover settings before editing.")]
        public HoverConfiguration HoverBaseline;
        [Tooltip("Pending hover binding.")]
        public HoverBindingDraft Binding;
        [Tooltip("Hover binding before editing.")]
        public HoverBindingDraft OriginalBinding;
        [Tooltip("Hierarchy before editing.")]
        public string Hierarchy;
        [Tooltip("Whether this draft belongs to an existing Hover card.")]
        public bool HasBinding;
        [Tooltip("Single-action draft and baseline.")]
        public SingleInteractionSession Single;
        [Tooltip("Extended-action draft and baseline.")]
        public ExtendedInteractionSession Extended;

        #endregion

        #region Methods

        #region Snapshots

        /// <summary>Copies the active card draft and its selection before switching to another card.</summary>
        /// <param name="state">Workspace to capture.</param>
        /// <returns>Snapshot of the draft, its saved settings and asset links.</returns>
        internal static ObjectWorkspaceDraft Capture(ObjectWorkspace state)
        {
            return new ObjectWorkspaceDraft
            {
                Key = state.DraftKey, Target = ObjectWorkspace.Copy(state.Target), SelectedId = state.Navigation.SelectedId,
                Changed = state.PrefabChanged, Category = state.Category,
                Hover = ObjectWorkspace.Copy(state.Draft), HoverBaseline = ObjectWorkspace.Copy(state.Baseline),
                Binding = ObjectWorkspace.Copy(state.Binding), OriginalBinding = ObjectWorkspace.Copy(state.OriginalBinding),
                Hierarchy = state.Hierarchy, HasBinding = state.HasBinding,
                Single = ObjectWorkspace.Copy(state.Single), Extended = ObjectWorkspace.Copy(state.Extended)
            };
        }

        /// <summary>Restores the selected prefab and card fields from this saved draft.</summary>
        /// <param name="state">Workspace receiving the draft.</param>
        internal void Restore(ObjectWorkspace state)
        {
            state.DraftKey = Key;
            state.Target = ObjectWorkspace.Copy(Target);
            state.Navigation.SelectedId = SelectedId;
            state.Category = Category;
            state.Prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(UnityEditor.AssetDatabase.GUIDToAssetPath(Target.PrefabGuid));
            state.Draft = ObjectWorkspace.Copy(Hover);
            state.Baseline = ObjectWorkspace.Copy(HoverBaseline);
            state.Binding = ObjectWorkspace.Copy(Binding);
            state.OriginalBinding = ObjectWorkspace.Copy(OriginalBinding);
            state.Hierarchy = Hierarchy;
            state.HasBinding = HasBinding;
            state.Single = ObjectWorkspace.Copy(Single);
            state.Extended = ObjectWorkspace.Copy(Extended);
        }

        #endregion

        #endregion
    }
}
