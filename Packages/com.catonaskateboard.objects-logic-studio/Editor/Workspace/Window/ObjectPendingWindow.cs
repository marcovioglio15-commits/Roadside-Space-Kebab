using System;
using System.Collections.Generic;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Lists pending changes and applies or discards the selected row.</summary>
    internal sealed class ObjectPendingWindow : EditorWindow
    {
        #region Types

        /// <summary>Applies one row and reports why a save failed.</summary>
        /// <param name="warning">Reason the row could not be applied.</param>
        /// <returns>True if the row was applied.</returns>
        private delegate bool ApplyScope(out string warning);

        #endregion

        #region State

        private string status = string.Empty;
        private Vector2 scroll;
        private string selectedKey;
        private ApplyScope selectedApply;
        private Action selectedDiscard;

        #endregion

        #region Methods

        #region Drawing

        /// <summary>Opens the Pending Changes window.</summary>
        internal static void Open()
        {
            GetWindow<ObjectPendingWindow>("Pending Changes").Show();
        }

        /// <summary>Lists pending scene, prefab and card changes above the save controls.</summary>
        private void OnGUI()
        {
            ObjectWorkspace state = ObjectWorkspace.instance;
            using EditorGUI.DisabledScope locked = new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode);
            selectedApply = null;
            selectedDiscard = null;
            using (EditorGUILayout.ScrollViewScope page = new EditorGUILayout.ScrollViewScope(scroll))
            {
                scroll = page.scrollPosition;
                if (state.Observer.HasChanges)
                    DrawScope("SceneSetup", "Scene Setup", (out string warning) => ObjectPendingChanges.ApplyScene(state, out warning), () =>
                    {
                        state.Observer.Discard();
                        state.Persist();
                    });
                HashSet<string> prefabs = new HashSet<string>();
                foreach (ObjectStructureChange change in state.Structure)
                {
                    string guid = change.Target.PrefabGuid;
                    if (prefabs.Add(guid))
                        DrawScope(guid, change.Target.ObjectName + " · Add / Remove",
                            (out string warning) => ObjectPendingChanges.ApplyStructure(state, guid, out warning),
                            () => ObjectPendingChanges.DiscardStructure(state, guid));
                }
                if (state.PrefabChanged)
                    DrawDraft(state, state.DraftKey, state.Target.ObjectName, state.Category, state.Binding, state.Single, state.Extended);
                foreach (ObjectWorkspaceDraft draft in state.SavedDrafts)
                    if (draft.Changed && draft.Key != state.DraftKey)
                        DrawDraft(state, draft.Key, draft.Target.ObjectName, draft.Category, draft.Binding, draft.Single, draft.Extended);
            }
            if (status.Length > 0)
                EditorGUILayout.LabelField(status, EditorStyles.wordWrappedMiniLabel);
            DrawFooter();
        }

        /// <summary>Adds a row for an active or saved card draft.</summary>
        /// <param name="state">Persistent workspace.</param>
        /// <param name="key">Stable draft identity.</param>
        /// <param name="owner">Object name captured with the proposal.</param>
        /// <param name="category">Active interaction family.</param>
        /// <param name="binding">Hover settings when this is a Hover draft.</param>
        /// <param name="single">Single interaction settings.</param>
        /// <param name="extended">Extended interaction settings.</param>
        private void DrawDraft(ObjectWorkspace state, string key, string owner, ObjectInteractionCategory category,
            HoverBindingDraft binding, SingleInteractionSession single, ExtendedInteractionSession extended)
        {
            string name = category switch
            {
                ObjectInteractionCategory.Hover => binding.Name,
                ObjectInteractionCategory.SingleInteraction => single.Draft.Name,
                _ => extended.Draft.Name
            };
            DrawScope(key, owner + " · " + name, (out string warning) => ObjectPendingChanges.ApplyDraft(state, key, out warning),
                () => ObjectPendingChanges.DiscardDraft(state, key));
        }

        /// <summary>Draws a row and gives its Apply and Discard actions to the footer when selected.</summary>
        /// <param name="key">Stable scope identity.</param>
        /// <param name="label">Object and scope name.</param>
        /// <param name="apply">Validated transaction for this row.</param>
        /// <param name="discard">Reset for this row.</param>
        private void DrawScope(string key, string label, ApplyScope apply, Action discard)
        {
            // Keep selection by key when rows above this one change.
            if (GUILayout.Toggle(selectedKey == key, label, EditorStyles.miniButton))
                selectedKey = key;
            if (selectedKey == key)
            {
                selectedApply = apply;
                selectedDiscard = discard;
            }
        }

        /// <summary>Applies or discards the selected row and refreshes the workspace.</summary>
        private void DrawFooter()
        {
            using EditorGUI.DisabledScope nothingSelected = new EditorGUI.DisabledScope(selectedApply == null);
            using StudioButton.RowScope row = new StudioButton.RowScope();
            if (StudioButton.Footer(new GUIContent("Apply", "Save the selected draft.")))
            {
                if (selectedApply(out status))
                {
                    status = "Changes applied.";
                    selectedKey = null;
                }
                ObjectsLogicStudioWindow.RefreshOpen();
                GUIUtility.ExitGUI();
            }
            if (StudioButton.Footer(new GUIContent("Discard", "Reload the selected draft's saved values.")))
            {
                selectedDiscard();
                selectedKey = null;
                status = string.Empty;
                ObjectsLogicStudioWindow.RefreshOpen();
                GUIUtility.ExitGUI();
            }
        }

        #endregion

        #endregion
    }
}
