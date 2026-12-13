using StudioGUI = CatOnASkateboard.StudioColors.Editor.StudioFieldGUI;
using CatOnASkateboard.StudioColors.Editor;
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.StudioIdentity.Editor
{
    /// <summary>Searches and selects flags for one field or a batch edit.</summary>
    internal sealed class ObjectFlagPopup : PopupWindowContent
    {
        #region State

        private readonly UnityEngine.Object owner;
        private readonly string path;
        private readonly HashSet<ObjectFlag> selected;
        private readonly bool multiple;
        private readonly Func<bool> current;
        private readonly ObjectFlagAssignment assignment;
        private readonly ObjectFlagDraftSession session;
        private readonly Action<ObjectFlag, bool> choose;
        private string search = string.Empty;
        private string[] groups;
        private int group;
        private bool selectedOnly;
        private bool missing;
        private Vector2 scroll;

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Opens the picker for a field in an Inspector or tool.</summary>
        /// <param name="target">Object that contains the flag field.</param>
        /// <param name="propertyPath">Serialized path used to reopen the field.</param>
        /// <param name="isCurrent">Checks whether the field still belongs to the active editor selection.</param>
        internal ObjectFlagPopup(UnityEngine.Object target, string propertyPath, Func<bool> isCurrent)
        {
            owner = target;
            path = propertyPath;
            current = isCurrent;
            selected = ObjectFlagSelector.Read(owner, path, out multiple, out missing);
            RefreshGroups();
        }

        /// <summary>Opens the picker for a field found by the project scan.</summary>
        /// <param name="field">Scanned field that may live in a closed scene or preset.</param>
        /// <param name="changed">Callback that refreshes the caller after an edit.</param>
        /// <param name="draft">Draft where changes are staged, if open.</param>
        internal ObjectFlagPopup(ObjectFlagField field, Action changed, ObjectFlagDraftSession draft = null)
        {
            session = draft;
            assignment = new ObjectFlagAssignment(field, changed, draft);
            current = () => assignment.Valid;
            selected = new HashSet<ObjectFlag>(draft != null ? draft.Values(field) : field.Flags);
            selected.Remove(null);
            multiple = field.Multiple;
            missing = (draft != null ? draft.Missing(field) : field.Missing) > 0;
            RefreshGroups();
        }

        /// <summary>Edits the set of flags to use in a batch.</summary>
        /// <param name="draft">Draft that supplies the current flag definitions.</param>
        /// <param name="flags">Flags already selected for the batch.</param>
        /// <param name="onChoose">Callback for toggles and clearing the selection.</param>
        internal ObjectFlagPopup(ObjectFlagDraftSession draft, IEnumerable<ObjectFlag> flags, Action<ObjectFlag, bool> onChoose)
        {
            // Close this picker if Apply or Discard replaces its draft.
            int generation = draft.Generation;
            session = draft;
            selected = new HashSet<ObjectFlag>(flags);
            choose = onChoose;
            current = () => !draft.Released && draft.Generation == generation;
            multiple = true;
            RefreshGroups();
        }

        /// <summary>Reads available groups from the draft or saved catalog and resets the filter.</summary>
        private void RefreshGroups()
        {
            // Include new groups after importing tags while the picker is open.
            List<string> names = new List<string> { "All Groups" };
            foreach (ObjectFlag flag in session != null ? session.Flags : ObjectFlagCatalog.Flags)
            {
                ObjectFlag definition = session != null ? session.Definition(flag) : flag;
                if (!string.IsNullOrEmpty(definition.Group) && !names.Contains(definition.Group))
                    names.Add(definition.Group);
            }
            groups = names.ToArray();
            group = 0;
        }

        /// <summary>Sets a fixed picker size so long lists scroll.</summary>
        /// <returns>The preferred popup size.</returns>
        public override Vector2 GetWindowSize()
        {
            return new Vector2(370f, 420f);
        }

        #endregion

        #region Drawing

        /// <summary>Shows search, matching flags, and the catalog actions available to this picker.</summary>
        /// <param name="rect">Popup content rectangle.</param>
        public override void OnGUI(Rect rect)
        {
            // Close if the owning field or draft has changed.
            if (!current())
            {
                editorWindow.Close();
                return;
            }
            // Filter what the menu shows while keeping all selected flags.
            search = StudioGUI.TextField(new GUIContent("Search", "Filter by flag name or group."), search);
            group = StudioGUI.Popup(new GUIContent("Group", "Show flags from one group."), group, groups);
            if (multiple)
                selectedOnly = StudioGUI.Toggle(new GUIContent("Selected Only", "Show only the flags already selected."), selectedOnly);
            if (StudioButton.Draw(new GUIContent("Clear Selection", "Clear all selected flags."), EditorStyles.miniButton))
            {
                Assign(null, false);
                selected.Clear();
                missing = false;
                if (!multiple)
                    editorWindow.Close();
            }
            if (missing && StudioButton.Draw(new GUIContent("Remove Missing Flags", "Remove empty slots and references to deleted flags."), EditorStyles.miniButton))
            {
                if (assignment != null)
                    assignment.RemoveMissing();
                else
                    ObjectFlagSelector.RemoveMissing(owner, path);
                missing = false;
            }
            scroll = EditorGUILayout.BeginScrollView(scroll);
            // Draft names and group edits appear before the assets are saved.
            foreach (ObjectFlag flag in session != null ? session.Flags : ObjectFlagCatalog.Flags)
            {
                ObjectFlag definition = session != null ? session.Definition(flag) : flag;
                if (selectedOnly && !selected.Contains(flag) || group > 0 && definition.Group != groups[group]
                    || search.Length > 0 && (definition.DisplayName?.IndexOf(search, StringComparison.OrdinalIgnoreCase) ?? -1) < 0
                    && (definition.Group?.IndexOf(search, StringComparison.OrdinalIgnoreCase) ?? -1) < 0)
                    continue;
                GUIContent label = new GUIContent(definition.DisplayName + (!string.IsNullOrEmpty(definition.Group) ? " · " + definition.Group : string.Empty), definition.Description);
                bool wasSelected = selected.Contains(flag);
                bool chosen = GUILayout.Toggle(wasSelected, label, multiple ? EditorStyles.toggle : EditorStyles.miniButton);
                if (chosen == wasSelected)
                    continue;
                Assign(flag, chosen);
                if (chosen)
                    selected.Add(flag);
                else
                    selected.Remove(flag);
                if (!multiple)
                    editorWindow.Close();
            }
            EditorGUILayout.EndScrollView();
            // The batch picker edits only its own combination.
            if (choose != null)
                return;
            if (StudioButton.Draw(new GUIContent("Manage Flags", "Open Identity Flags to edit flag definitions.")))
            {
                ObjectFlagCatalogWindow.Open();
                editorWindow.Close();
            }
            if (StudioButton.Draw(new GUIContent("+ Create Object Flag", "Create a flag and select it for this field.")))
            {
                if (assignment != null)
                    ObjectFlagCreateWindow.Open(flag => assignment.Assign(flag, true), search, string.Empty, session);
                else
                    ObjectFlagSelector.Create(owner, path, current, search);
                editorWindow.Close();
            }
            if (StudioButton.Draw(new GUIContent("Create Missing Flags from Unity Tags", "Create a flag for each Unity tag whose name is still available.")))
            {
                if (session != null)
                    session.ImportTags();
                else
                    ObjectFlagCatalog.ImportProjectTags();
                RefreshGroups();
                editorWindow.Repaint();
            }
        }

        #endregion

        #region Assignment

        /// <summary>Sends the choice to the batch, project field, or Inspector field that opened the picker.</summary>
        /// <param name="flag">Selected flag, or null to clear.</param>
        /// <param name="include">Whether this flag is selected.</param>
        private void Assign(ObjectFlag flag, bool include)
        {
            if (choose != null)
                choose(flag, include);
            else if (assignment != null)
                assignment.Assign(flag, include);
            else
                ObjectFlagSelector.Assign(owner, path, flag, include);
        }

        #endregion

        #endregion
    }
}
