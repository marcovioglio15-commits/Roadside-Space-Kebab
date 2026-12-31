using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Finds, applies and discards pending card, component and scene changes.</summary>
    internal static class ObjectPendingChanges
    {
        #region Methods

        #region Interaction drafts

        /// <summary>Lists all pending card drafts, including those from previous selections.</summary>
        /// <param name="state">Persistent workspace.</param>
        /// <returns>Drafts requiring an explicit resolution.</returns>
        internal static List<ObjectWorkspaceDraft> Drafts(ObjectWorkspace state)
        {
            List<ObjectWorkspaceDraft> pending = state.SavedDrafts.FindAll(draft => draft.Key != state.DraftKey && draft.Changed);
            if (state.PrefabChanged)
                pending.Insert(0, ObjectWorkspaceDraft.Capture(state));
            return pending;
        }

        /// <summary>Applies the changed fields from one pending card draft.</summary>
        /// <param name="state">Workspace that owns the draft.</param>
        /// <param name="key">Saved key for the card draft.</param>
        /// <param name="warning">Reason the draft could not be saved, if any.</param>
        /// <returns>True if the card changes were saved.</returns>
        internal static bool ApplyDraft(ObjectWorkspace state, string key, out string warning)
        {
            string detail = "The interaction draft is no longer available.";
            bool saved = false;
            bool found = ObjectWorkspaceDrafts.Edit(state, key,
                () => saved = ObjectSectionChanges.Apply(state, state, ObjectSectionChanges.Pending(state), out detail));
            warning = detail;
            return found && saved;
        }

        /// <summary>Discards one card draft, including a draft whose component was removed.</summary>
        /// <param name="state">Workspace retaining the proposal.</param>
        /// <param name="key">Stable interaction key.</param>
        internal static void DiscardDraft(ObjectWorkspace state, string key)
        {
            if (state.DraftKey == key)
                ObjectWorkspaceSession.Discard(state, includeScene: false);
            state.SavedDrafts.RemoveAll(draft => draft.Key == key);
            state.Persist();
        }

        #endregion

        #region Main window sections

        /// <summary>Checks for pending component and card edits before changing a whole prefab.</summary>
        /// <param name="state">Persistent workspace.</param>
        /// <param name="prefabGuid">Exact destination prefab.</param>
        /// <returns>True when the prefab still has unresolved object changes.</returns>
        internal static bool HasForPrefab(ObjectWorkspace state, string prefabGuid)
        {
            return state.Structure.Exists(change => change.Target.PrefabGuid == prefabGuid)
                || HasInteractionChanges(state, prefabGuid, 0);
        }

        /// <summary>Checks the main workspace and open group or preview windows for pending edits.</summary>
        /// <param name="state">Persistent workspace.</param>
        /// <param name="prefabGuid">Prefab about to be modified.</param>
        /// <param name="componentId">Exact component, or zero for the whole prefab.</param>
        /// <returns>True when any affected editor still owns a proposal.</returns>
        internal static bool HasInteractionChanges(ObjectWorkspace state, string prefabGuid, long componentId)
        {
            return state.Target.PrefabGuid == prefabGuid && state.PrefabChanged
                    && (componentId == 0 || state.Navigation.SelectedId == componentId)
                || state.SavedDrafts.Exists(draft => draft.Changed && draft.Key != state.DraftKey
                    && draft.Target.PrefabGuid == prefabGuid && (componentId == 0 || draft.SelectedId == componentId))
                || ObjectGroupWindow.HasPendingFor(prefabGuid, componentId)
                || AssemblyPreviewWindow.HasPendingFor(prefabGuid, componentId)
                || AssemblyFinishedLayoutWindow.HasPendingFor(prefabGuid, componentId)
                || OutletLayoutWindow.HasPendingFor(prefabGuid, componentId);
        }

        /// <summary>Applies the queued additions and removals for one prefab.</summary>
        /// <param name="state">Workspace retaining staged additions and removals.</param>
        /// <param name="prefabGuid">Prefab owning those operations.</param>
        /// <param name="warning">Receives a validation or save issue.</param>
        /// <returns>True when that prefab's changes were applied.</returns>
        internal static bool ApplyStructure(ObjectWorkspace state, string prefabGuid, out string warning)
        {
            warning = "Exit Play Mode before applying object structure.";
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return false;
            ObjectWorkspace scope = ScriptableObject.CreateInstance<ObjectWorkspace>();
            Undo.IncrementCurrentGroup();
            int undo = Undo.GetCurrentGroup();
            bool writing = false;
            try
            {
                scope.Structure.AddRange(state.Structure.FindAll(change => change.Target.PrefabGuid == prefabGuid));
                warning = string.Empty;
                if (scope.Structure.Count == 0)
                    return true;
                scope.Target = scope.Structure[0].Target;
                // Resolve pending card edits before removing their source component.
                foreach (ObjectStructureChange change in scope.Structure)
                    if (!change.Add && HasInteractionChanges(state, prefabGuid, change.ComponentId))
                    {
                        warning = "Apply or discard the settings for this interaction before removing it.";
                        return false;
                    }
                if (!ObjectStructureChanges.Validate(scope, out warning))
                    return false;
                ObjectAuthoringSave.CheckSectionStage(scope.Target.Resolve());
                Undo.SetCurrentGroupName("Apply interaction structure");
                writing = true;
                ObjectInteraction added = ObjectStructureChanges.Apply(scope);
                DiscardStructure(state, prefabGuid);
                if (added != null && state.Target.PrefabGuid == prefabGuid)
                    ObjectWorkspaceDrafts.Select(state, added, out _);
                Undo.CollapseUndoOperations(undo);
                return true;
            }
            catch (Exception exception)
            {
                Undo.RevertAllDownToGroup(undo);
                warning = exception.Message;
                try
                {
                    if (writing && scope.Target.Resolve() is GameObject target)
                        ObjectAuthoringSave.Save(target);
                }
                catch (Exception rollback)
                {
                    warning += " Restoring the prefab also failed: " + rollback.Message;
                }
                return false;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(scope);
            }
        }

        /// <summary>Discards staged additions and removals for a single prefab.</summary>
        /// <param name="state">Workspace retaining the structure list.</param>
        /// <param name="prefabGuid">Prefab whose staged changes should be removed.</param>
        internal static void DiscardStructure(ObjectWorkspace state, string prefabGuid)
        {
            state.Structure.RemoveAll(change => change.Target.PrefabGuid == prefabGuid);
            state.Persist();
        }

        /// <summary>Applies the observer changes in Scene Setup.</summary>
        /// <param name="state">Workspace retaining observer references.</param>
        /// <param name="warning">Receives a validation or save issue.</param>
        /// <returns>True when observer changes were applied.</returns>
        internal static bool ApplyScene(ObjectWorkspace state, out string warning)
        {
            warning = "Exit Play Mode before applying Scene Setup.";
            if (!state.Observer.HasChanges)
            {
                warning = string.Empty;
                return true;
            }
            if (EditorApplication.isPlayingOrWillChangePlaymode || !state.Observer.TryValidate(out warning))
                return false;
            Undo.IncrementCurrentGroup();
            int undo = Undo.GetCurrentGroup();
            try
            {
                Undo.SetCurrentGroupName("Apply scene setup");
                Undo.RecordObject(state, "Apply scene setup");
                state.Observer.Apply();
                state.Persist();
                Undo.CollapseUndoOperations(undo);
                return true;
            }
            catch (Exception exception)
            {
                Undo.RevertAllDownToGroup(undo);
                warning = exception.Message;
                return false;
            }
        }

        /// <summary>Saves pending cards, then additions and removals, then Scene Setup when closing the tool.</summary>
        /// <param name="state">Workspace owning the changes.</param>
        /// <param name="warning">Receives the first unresolved scope.</param>
        /// <returns>True when all main-window changes were applied.</returns>
        internal static bool ApplyAll(ObjectWorkspace state, out string warning)
        {
            // Stop at the first failed save. Earlier successful changes are already applied.
            foreach (ObjectWorkspaceDraft draft in Drafts(state))
                if (!ApplyDraft(state, draft.Key, out warning))
                    return false;
            while (state.Structure.Count > 0)
                if (!ApplyStructure(state, state.Structure[0].Target.PrefabGuid, out warning))
                    return false;
            return ApplyScene(state, out warning);
        }

        #endregion

        #endregion
    }
}
