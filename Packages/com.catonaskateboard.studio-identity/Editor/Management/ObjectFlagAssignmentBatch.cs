using System;
using System.Collections.Generic;
using System.Linq;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.StudioIdentity.Editor
{
    /// <summary>Builds one flag combination and stages it against selected assignment fields.</summary>
    internal sealed class ObjectFlagAssignmentBatch
    {
        #region Types

        /// <summary>Controls how the combination affects each field's existing flags.</summary>
        private enum Operation { Add, Remove, Replace }

        #endregion
        #region State

        private readonly List<ObjectFlag> flags = new List<ObjectFlag>();
        private readonly Dictionary<string, GUIContent> labels = new Dictionary<string, GUIContent>();
        private Operation operation;
        private int revision = -1;
        private string status = string.Empty;
        private GUIContent combination;
        private EditorWindow owner;

        #endregion
        #region Properties

        internal readonly StudioRowSelection<string> Selection = new StudioRowSelection<string>();
        internal bool Active { get; set; }

        #endregion
        #region Methods
        #region Drawing

        /// <summary>Draws the batch controls against the same fields as the filtered assignment tree.</summary>
        /// <param name="tree">Indexed tree supplying the filtered destinations.</param>
        /// <param name="draft">Shared flag proposal.</param>
        /// <param name="canStage">Whether scan results and filters are current.</param>
        internal void Draw(ObjectFlagTree tree, ObjectFlagDraftSession draft, bool canStage)
        {
            // Refresh labels only when staged values or definitions change.
            if (revision != draft.Revision)
            {
                revision = draft.Revision;
                labels.Clear();
                flags.RemoveAll(flag => flag == null || draft.IsDeleted(flag));
                combination = null;
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                operation = (Operation)EditorGUILayout.EnumPopup(new GUIContent("Operation",
                    "Add keeps other flags. Remove deletes matching flags. Replace uses only the chosen flags."), operation);
                Rect picker = EditorGUILayout.GetControlRect(false, GUILayout.MinWidth(180f));
                combination ??= new GUIContent(flags.Count + " flags selected",
                    flags.Count == 0 ? "Choose flags for the batch." : string.Join(", ", flags.Select(flag => draft.Definition(flag).DisplayName)));
                if (EditorGUI.DropdownButton(picker, combination, FocusType.Keyboard))
                {
                    owner = EditorWindow.focusedWindow;
                    PopupWindow.Show(picker, new ObjectFlagPopup(draft, flags, Choose));
                }
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(Selection.Count + " selected", EditorStyles.miniLabel);
                if (GUILayout.Button(new GUIContent("Select Filtered", "Include every matching field, including collapsed branches.")))
                    Selection.Include(tree.FilteredFields.Select(field => field.Key));
                if (GUILayout.Button(new GUIContent("Clear", "Deselect all destination fields.")))
                    Selection.Clear();
                bool clear = operation == Operation.Replace && flags.Count == 0;
                using (new EditorGUI.DisabledScope(!canStage || Selection.Count == 0 || flags.Count == 0 && operation != Operation.Replace))
                    if (GUILayout.Button(clear
                        ? new GUIContent("Stage Clear", "Stage removal of all flags from the selected fields.")
                        : new GUIContent("Stage Changes", "Stage the new flag selections for Apply or Discard.")))
                        Stage(tree, draft);
            }
            if (status.Length > 0)
                EditorGUILayout.LabelField(status, EditorStyles.wordWrappedMiniLabel);
        }

        /// <summary>Shows a checkbox and current membership while reserving the row click for batch selection.</summary>
        /// <param name="field">Stable assignment destination.</param>
        /// <param name="draft">Shared proposal supplying current values.</param>
        /// <param name="visible">Expanded filtered keys in display order.</param>
        internal void DrawField(ObjectFlagField field, ObjectFlagDraftSession draft, List<string> visible)
        {
            // Contextual links to shared settings resolve to the same selection key.
            string key = field.Key;
            if (!labels.TryGetValue(key, out GUIContent label))
            {
                string names = string.Join(", ", draft.Values(field).Where(flag => flag != null).Select(flag => draft.Definition(flag).DisplayName));
                label = new GUIContent(names.Length > 0 ? names : "None", field.Location + "\nShift selects a range. Ctrl or Command toggles this field.");
                labels.Add(key, label);
            }
            GUI.Label(Selection.DrawRow(EditorGUILayout.GetControlRect(false, GUILayout.MinWidth(110f)), key, visible), label);
        }

        #endregion
        #region Staging

        /// <summary>Resets destination state when a scan or scope is replaced.</summary>
        internal void ResetResults()
        {
            Selection.Clear();
            labels.Clear();
            status = string.Empty;
        }

        /// <summary>Updates the ordered combination received from the shared flag picker.</summary>
        /// <param name="flag">Toggled flag, or null to clear the combination.</param>
        /// <param name="include">Whether the flag was checked.</param>
        private void Choose(ObjectFlag flag, bool include)
        {
            // Preserve picker order for fields that present their flags in assignment order.
            if (flag == null)
                flags.Clear();
            else if (!include)
                flags.Remove(flag);
            else if (!flags.Contains(flag))
                flags.Add(flag);
            combination = null;
            owner?.Repaint();
        }

        /// <summary>Stages compatible destinations once and reports fields that cannot accept the combination.</summary>
        /// <param name="tree">Current filter supplying stable field locations.</param>
        /// <param name="draft">Proposal receiving one Undo operation.</param>
        private void Stage(ObjectFlagTree tree, ObjectFlagDraftSession draft)
        {
            // Replace explicitly owns the entire selection, including any unresolved references.
            List<(ObjectFlagField, ObjectFlag[], bool)> changes = new List<(ObjectFlagField, ObjectFlag[], bool)>();
            int skipped = 0;
            int missing = 0;
            foreach (ObjectFlagField field in tree.FilteredFields)
            {
                if (!Selection.Contains(field.Key))
                    continue;
                ObjectFlag[] current = draft.Values(field);
                if (!field.Multiple && (operation != Operation.Remove && flags.Count > 1
                    || operation == Operation.Add && current.FirstOrDefault() != null && !flags.Contains(current[0])))
                {
                    skipped++;
                    continue;
                }
                ObjectFlag[] next = operation switch
                {
                    Operation.Add => current.Where(flag => field.Multiple || flag != null).Concat(flags.Where(flag => !current.Contains(flag))).ToArray(),
                    Operation.Remove => current.Where(flag => !flags.Contains(flag)).ToArray(),
                    _ => flags.ToArray()
                };
                bool clean = operation == Operation.Replace && draft.Missing(field) > 0;
                if (!field.Multiple && next.Length == 0)
                    next = new ObjectFlag[] { null };
                if (!clean && current.SequenceEqual(next))
                    continue;
                if (operation != Operation.Replace && draft.Missing(field) > 0)
                {
                    missing++;
                    continue;
                }
                changes.Add((field, next, clean));
            }
            try
            {
                draft.SetSelections(changes, "Stage bulk flag assignments");
                status = changes.Count + " fields staged." + (skipped > 0 ? " Skipped " + skipped + " incompatible single-flag fields." : string.Empty)
                    + (missing > 0 ? " Skipped " + missing + " fields with missing flags." : string.Empty);
            }
            catch (InvalidOperationException exception)
            {
                status = exception.Message;
            }
        }

        #endregion
        #endregion
    }
}
