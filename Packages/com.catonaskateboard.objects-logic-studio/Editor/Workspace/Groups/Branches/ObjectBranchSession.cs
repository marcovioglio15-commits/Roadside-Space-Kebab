using System;
using System.Collections.Generic;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Keeps the draft for one interaction in a branch window.</summary>
    [Serializable]
    internal sealed class ObjectBranchSession : IDisposable
    {
        #region Fields

        [Header("Interaction")]
        [Tooltip("Draft edited by this branch window.")]
        public ObjectWorkspace Document;
        [Tooltip("Shared draft from the last open or save. Used to check for conflicts.")]
        [SerializeReference]
        private ObjectWorkspaceDraft opening;

        #endregion
        #region State

        private SerializedObject data;
        private List<ObjectGroupInfo> groups = new List<ObjectGroupInfo>();
        private ObjectInteraction feature;
        private bool pending;

        #endregion
        #region Properties

        /// <summary>Component this branch edits.</summary>
        internal ObjectInteraction Feature => feature;
        /// <summary>One entry per reusable preset group.</summary>
        internal IReadOnlyList<ObjectGroupInfo> Groups => groups;
        /// <summary>Serialized draft used to build the settings tree.</summary>
        internal SerializedObject Data => data;
        /// <summary>Whether the draft differs from the prefab.</summary>
        internal bool HasChanges => pending;

        #endregion
        #region Methods
        #region Lifetime

        /// <summary>Opens a draft for an interaction while keeping the main window on its current selection.</summary>
        /// <param name="state">Workspace with active and parked drafts.</param>
        /// <param name="interaction">Component to open.</param>
        /// <param name="warning">Reason the interaction could not be opened.</param>
        /// <param name="requireWritable">Require prefab write access for an editing window.</param>
        /// <returns>The branch, or null if the component could not be opened.</returns>
        internal static ObjectBranchSession Create(ObjectWorkspace state, ObjectInteraction interaction, out string warning, bool requireWritable = true)
        {
            // Read the prefab first, then restore any draft already open for this component.
            ObjectBranchSession session = new ObjectBranchSession { Document = ScriptableObject.CreateInstance<ObjectWorkspace>() };
            if (!ObjectWorkspaceDrafts.Select(session.Document, interaction, out warning, requireWritable))
            {
                session.Dispose();
                return null;
            }
            string key = session.Document.DraftKey;
            ObjectWorkspaceDraft available = state.DraftKey == key ? ObjectWorkspaceDraft.Capture(state)
                : state.SavedDrafts.Find(draft => draft.Key == key);
            if (available != null)
                available.Restore(session.Document);
            session.Document.GroupPresets = ObjectWorkspace.Copy(state.GroupPresets);
            session.opening = ObjectWorkspaceDraft.Capture(session.Document);
            session.Refresh();
            // Start the full interaction view with its sections closed.
            foreach (ObjectGroupInfo group in session.groups)
                foreach (ObjectGroupInfo section in group.Segments)
                {
                    string sectionKey = ObjectFieldFocus.SectionKey(section.Parent, section.Section);
                    if (!session.Document.Navigation.Collapsed.Contains(sectionKey))
                        session.Document.Navigation.Collapsed.Add(sectionKey);
                }
            return session;
        }

        /// <summary>Updates the group list and pending flag after an edit or reload.</summary>
        internal void Refresh()
        {
            data ??= new SerializedObject(Document);
            data.Update();
            feature = ObjectWorkspaceDrafts.Selected(Document);
            groups = ObjectInteractionPanel.Groups(Document, data);
            pending = Document.PrefabChanged;
        }

        /// <summary>Releases the view and destroys the branch draft.</summary>
        public void Dispose()
        {
            ReleaseView();
            if (Document != null)
                UnityEngine.Object.DestroyImmediate(Document);
            Document = null;
        }

        /// <summary>Releases property handles before a script reload.</summary>
        internal void ReleaseView()
        {
            data?.Dispose();
            data = null;
        }

        #endregion
        #region Drawing

        /// <summary>Draws groups that apply to the current settings and shows their preset links.</summary>
        internal void Draw()
        {
            // Rebuild the list after drawing if a field changes which groups apply.
            EditorGUI.BeginChangeCheck();
            foreach (ObjectGroupInfo group in groups)
            {
                if (!string.IsNullOrEmpty(ObjectGroupAvailability.Requirement(data, group, out _)))
                    continue;
                ObjectGroupPreset preset = ObjectGroupPresetStore.Assignment(Document, group)?.Preset;
                string title = preset != null ? group.Title + " · " + preset.name : group.Title;
                if (!ObjectWorkspaceGUI.Foldout(Document, "Preset." + group.Key, title, group.Tooltip))
                    continue;
                using StudioIndentScope indent = new StudioIndentScope();
                if (GUILayout.Button(new GUIContent("Preset options", "Load, save or compare a preset for this group."), EditorStyles.miniButton))
                {
                    RegisterDraft();
                    ObjectGroupWindow.Open(Document, group, optionsOnly: true);
                }
                using (ObjectGroupScope scope = new ObjectGroupScope(group))
                    ObjectInteractionPanel.Draw(Document, data);
            }
            ObjectInteractionActions.Draw(Document, feature);
            if (EditorGUI.EndChangeCheck())
                Refresh();
        }

        #endregion
        #region Transactions

        /// <summary>Registers a parked draft so child windows can find this interaction.</summary>
        internal void RegisterDraft()
        {
            ObjectWorkspace state = ObjectWorkspace.instance;
            if (state.DraftKey != Document.DraftKey && !state.SavedDrafts.Exists(draft => draft.Key == Document.DraftKey))
            {
                state.SavedDrafts.Add(opening);
                state.Persist();
            }
        }

        /// <summary>Merges the branch with the shared draft and saves its changed fields.</summary>
        /// <param name="warning">Message about a merge conflict or save failure.</param>
        /// <returns>True when the complete branch was saved.</returns>
        internal bool Apply(out string warning)
        {
            warning = string.Empty;
            RegisterDraft();
            ObjectWorkspace combined = ScriptableObject.CreateInstance<ObjectWorkspace>();
            try
            {
                bool applied = false;
                string result = string.Empty;
                if (!ObjectWorkspaceDrafts.Edit(ObjectWorkspace.instance, Document.DraftKey, () =>
                {
                    ObjectWorkspace available = ObjectWorkspace.instance;
                    ObjectWorkspaceDraft.Capture(available).Restore(combined);
                    string[] paths = ObjectSectionChanges.Pending(Document);
                    ObjectSectionChanges.Combine(opening, Document, combined, paths);
                    applied = ObjectSectionChanges.Apply(combined, available, paths, out result);
                    if (applied)
                        ReadOpening(available);
                }))
                    result = "The original interaction is no longer available.";
                warning = result;
                Refresh();
                ObjectsLogicStudioWindow.RefreshOpen();
                return applied;
            }
            catch (Exception exception)
            {
                warning = exception.Message;
                return false;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(combined);
            }
        }

        /// <summary>Restores the edited fields of this interaction from the prefab.</summary>
        internal void Reload()
        {
            // If the component is gone, clear the branch draft locally.
            if (ObjectWorkspaceDrafts.Selected(Document) == null)
            {
                ObjectWorkspaceSession.Discard(Document, includeScene: false);
                Refresh();
                return;
            }
            RegisterDraft();
            ObjectWorkspaceDrafts.Edit(ObjectWorkspace.instance, Document.DraftKey, () =>
            {
                ObjectWorkspace available = ObjectWorkspace.instance;
                ObjectSectionChanges.Reload(available, ObjectSectionChanges.Pending(Document));
                ReadOpening(available);
            });
            Refresh();
            ObjectsLogicStudioWindow.RefreshOpen();
        }

        /// <summary>Refreshes the branch from the shared draft after saving or discarding.</summary>
        /// <param name="available">Updated shared draft.</param>
        internal void ReadOpening(ObjectWorkspace available)
        {
            opening = ObjectWorkspaceDraft.Capture(available);
            opening.Restore(Document);
            Document.GroupPresets = ObjectWorkspace.Copy(available.GroupPresets);
        }

        /// <summary>Updates the comparison copy after a layout window saves its fields.</summary>
        /// <param name="available">Updated shared draft.</param>
        internal void Rebase(ObjectWorkspace available)
        {
            // The layout transaction has already copied its saved fields and baselines into Document.
            opening = ObjectWorkspaceDraft.Capture(available);
        }

        #endregion
        #endregion
    }
}
