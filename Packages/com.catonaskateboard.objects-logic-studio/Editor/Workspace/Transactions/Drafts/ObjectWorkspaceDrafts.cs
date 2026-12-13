using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Saves and restores card drafts when the user changes selection.</summary>
    internal static class ObjectWorkspaceDrafts
    {
        #region Methods

        #region Navigation

        /// <summary>Copies the active draft before the workspace opens something else.</summary>
        /// <param name="state">Workspace whose current selection is being left.</param>
        internal static void Park(ObjectWorkspace state)
        {
            if (string.IsNullOrEmpty(state.DraftKey))
            {
                if (!state.PrefabChanged)
                    return;
                state.DraftKey = state.Target.PrefabGuid + ":" + state.Target.ObjectPath + ":" + state.Navigation.SelectedId;
            }
            state.SavedDrafts.RemoveAll(draft => draft.Key == state.DraftKey);
            state.SavedDrafts.Add(ObjectWorkspaceDraft.Capture(state));
        }

        /// <summary>Opens a card and restores any pending draft saved for it.</summary>
        /// <param name="state">Persistent workspace.</param>
        /// <param name="feature">Existing component to open.</param>
        /// <param name="warning">Reason the selected card cannot be opened, if any.</param>
        /// <param name="requireWritable">Whether this selection will be used to edit the prefab.</param>
        /// <returns>True when the interaction was selected.</returns>
        internal static bool Select(ObjectWorkspace state, ObjectInteraction feature, out string warning, bool requireWritable = true)
        {
            warning = string.Empty;
            if (feature == null || !ObjectAuthoringSave.TryValidate(feature.gameObject, out warning, requireWritable))
                return false;
            long id = ObjectWorkspaceTarget.FileId(feature);
            ObjectWorkspaceTarget target = new ObjectWorkspaceTarget();
            int index = feature is ObjectHover hover ? Array.IndexOf(feature.GetComponents<ObjectHover>(), hover) : 0;
            target.Capture(feature.gameObject, index, requireWritable);
            GameObject browsing = state.BrowseTarget.Resolve();
            if (browsing == null || state.BrowseTarget.PrefabGuid != target.PrefabGuid || !feature.transform.IsChildOf(browsing.transform))
                state.BrowseTarget.Capture(feature.gameObject, 0, requireWritable);
            string key = target.PrefabGuid + ":" + target.ObjectPath + ":" + id;
            bool navigating = state.DraftKey != key;
            // Selecting the current card again keeps its pending changes in place.
            if (!navigating && state.PrefabChanged)
                return true;
            Park(state);
            ObjectWorkspaceDraft saved = state.SavedDrafts.Find(draft => draft.Key == key);
            // Read clean cards again so the editor shows any recent outside edits.
            if (saved != null && !saved.Changed)
            {
                state.SavedDrafts.Remove(saved);
                saved = null;
            }
            if (saved != null)
            {
                saved.Restore(state);
                state.SavedDrafts.Remove(saved);
            }
            else
            {
                ClearActive(state);
                if (!ObjectWorkspaceSession.Select(state, feature.gameObject, index, out warning, requireWritable))
                    return false;
                switch (feature)
                {
                    case ObjectHover:
                        state.Category = ObjectInteractionCategory.Hover;
                        break;
                    case ObjectSingleInteraction single:
                        state.Category = ObjectInteractionCategory.SingleInteraction;
                        state.Single.Select(single);
                        break;
                    case ObjectExtendedInteraction extended:
                        state.Category = ObjectInteractionCategory.MultipleInteraction;
                        state.Extended.Select(extended);
                        break;
                }
                state.DraftKey = key;
                state.Navigation.SelectedId = id;
            }
            if (navigating)
                ObjectNavigationHistory.Record(state, feature);
            state.Persist();
            return true;
        }

        /// <summary>Browses an object and opens its first card when it has one.</summary>
        /// <param name="state">Persistent workspace.</param>
        /// <param name="target">Prefab branch to browse.</param>
        /// <param name="warning">Receives an unavailable-target message.</param>
        /// <returns>True when the object was selected.</returns>
        internal static bool SelectObject(ObjectWorkspace state, GameObject target, out string warning)
        {
            warning = string.Empty;
            if (target != null && !ObjectAuthoringSave.TryValidate(target, out warning))
                return false;
            state.BrowseTarget.Capture(target, 0);
            if (target != null && target.GetComponent<ObjectInteraction>() is ObjectInteraction first)
                return Select(state, first, out warning);
            Park(state);
            ClearActive(state);
            state.DraftKey = string.Empty;
            state.Navigation.SelectedId = 0;
            return ObjectWorkspaceSession.Select(state, target, 0, out warning);
        }

        /// <summary>Runs a group-window edit on its original card and restores the current selection afterward.</summary>
        /// <param name="state">Persistent workspace.</param>
        /// <param name="key">Interaction receiving the operation.</param>
        /// <param name="operation">Operation on that interaction's draft.</param>
        /// <returns>True when the target draft still exists.</returns>
        internal static bool Edit(ObjectWorkspace state, string key, Action operation)
        {
            if (state.DraftKey == key)
            {
                operation();
                state.Persist();
                return true;
            }
            ObjectWorkspaceDraft target = state.SavedDrafts.Find(draft => draft.Key == key);
            if (target == null)
                return false;
            ObjectWorkspaceDraft selected = ObjectWorkspaceDraft.Capture(state);
            // Use the parked draft only for this operation.
            target.Restore(state);
            try
            {
                operation();
                Park(state);
            }
            finally
            {
                selected.Restore(state);
                state.Persist();
            }
            return true;
        }

        /// <summary>Finds the selected card by prefab file ID.</summary>
        /// <param name="state">Workspace holding a stable component ID.</param>
        /// <returns>The selected component or null.</returns>
        internal static ObjectInteraction Selected(ObjectWorkspace state)
        {
            GameObject target = state.Target.Resolve();
            // Older drafts can recover their file ID from the selected category.
            if (target != null && state.Navigation.SelectedId == 0)
            {
                ObjectInteraction initial = state.Category switch
                {
                    ObjectInteractionCategory.Hover => ObjectWorkspaceSession.Resolve(state),
                    ObjectInteractionCategory.SingleInteraction => state.Single.Resolve(target),
                    _ => state.Extended.Resolve(target)
                };
                if (initial != null)
                {
                    state.Navigation.SelectedId = ObjectWorkspaceTarget.FileId(initial);
                    state.DraftKey = state.Target.PrefabGuid + ":" + state.Target.ObjectPath + ":" + state.Navigation.SelectedId;
                    return initial;
                }
            }
            if (target != null)
                foreach (ObjectInteraction feature in target.GetComponents<ObjectInteraction>())
                    if (ObjectWorkspaceTarget.FileId(feature) == state.Navigation.SelectedId)
                        return feature;
            return null;
        }

        /// <summary>Clears the active card fields before opening another draft.</summary>
        /// <param name="state">Workspace preparing a fresh selection.</param>
        private static void ClearActive(ObjectWorkspace state)
        {
            state.HasBinding = false;
            state.Single = new SingleInteractionSession();
            state.Extended = new ExtendedInteractionSession();
            state.Draft = new HoverConfiguration();
            state.Baseline = ObjectWorkspace.Copy(state.Draft);
        }

        #endregion

        #region Transactions

        /// <summary>Counts pending card drafts on the currently selected prefab.</summary>
        /// <param name="state">Workspace containing the active draft and drafts from other selections.</param>
        /// <returns>The number of interactions with pending edits.</returns>
        internal static int Count(ObjectWorkspace state)
        {
            int count = state.PrefabChanged ? 1 : 0;
            foreach (ObjectWorkspaceDraft draft in state.SavedDrafts)
                if (draft.Changed && draft.Key != state.DraftKey && draft.Target.PrefabGuid == state.Target.PrefabGuid)
                    count++;
            return count;
        }

        #endregion

        #endregion
    }
}
