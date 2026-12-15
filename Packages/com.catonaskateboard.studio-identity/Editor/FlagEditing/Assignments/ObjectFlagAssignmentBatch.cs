using System;
using System.Collections.Generic;
using System.Linq;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.StudioIdentity.Editor
{
    /// <summary>Applies one add, remove, or replace operation to selected flag fields in the draft.</summary>
    internal sealed class ObjectFlagAssignmentBatch
    {
        #region Types

        /// <summary>Chooses what to do with the flags already in each field.</summary>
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

        /// <summary>Field keys selected for the batch.</summary>
        internal readonly StudioRowSelection<string> Selection = new StudioRowSelection<string>();
        /// <summary>Whether assignment rows select fields for a batch edit.</summary>
        internal bool Active { get; set; }

        #endregion
        #region Methods
        #region Drawing

        /// <summary>Shows the operation, flag picker, and field selection for the current search.</summary>
        /// <param name="tree">Assignment tree with the matching fields.</param>
        /// <param name="draft">Draft where the batch stages changes.</param>
        /// <param name="canStage">Whether the scan and filters are current enough to edit.</param>
        internal void Draw(ObjectFlagTree tree, ObjectFlagDraftSession draft, bool canStage)
        {
            // Update labels and drop deleted flags when the draft changes.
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
                        : new GUIContent("Stage Changes", "Add these changes to the draft for all selected fields.")))
                        Stage(tree, draft);
            }
            if (status.Length > 0)
                EditorGUILayout.LabelField(status, EditorStyles.wordWrappedMiniLabel);
        }

        /// <summary>Shows current flags and lets the user include this field in the batch.</summary>
        /// <param name="field">Flag field shown on this row.</param>
        /// <param name="draft">Draft supplying the current flag values.</param>
        /// <param name="visible">Visible field keys for Shift range selection.</param>
        internal void DrawField(ObjectFlagField field, ObjectFlagDraftSession draft, List<string> visible)
        {
            // Rows pointing to the same underlying field share a selection key.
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

        /// <summary>Clears field selections and labels when the scan results change.</summary>
        internal void ResetResults()
        {
            Selection.Clear();
            labels.Clear();
            status = string.Empty;
        }

        /// <summary>Updates the flags to use in the batch.</summary>
        /// <param name="flag">Flag toggled in the picker, or null to clear the list.</param>
        /// <param name="include">Whether the flag was checked.</param>
        private void Choose(ObjectFlag flag, bool include)
        {
            // Keep picker order for fields that show flags in assignment order.
            if (flag == null)
                flags.Clear();
            else if (!include)
                flags.Remove(flag);
            else if (!flags.Contains(flag))
                flags.Add(flag);
            combination = null;
            owner?.Repaint();
        }

        /// <summary>Stages compatible field edits together and reports the skipped fields.</summary>
        /// <param name="tree">Current filtered assignment fields.</param>
        /// <param name="draft">Draft that receives the batch in one Undo step.</param>
        private void Stage(ObjectFlagTree tree, ObjectFlagDraftSession draft)
        {
            List<(ObjectFlagField, ObjectFlag[], bool)> changes = new List<(ObjectFlagField, ObjectFlag[], bool)>();
            int skipped = 0;
            int missing = 0;
            foreach (ObjectFlagField field in tree.FilteredFields)
            {
                if (!Selection.Contains(field.Key))
                    continue;
                ObjectFlag[] current = draft.Values(field);
                // Skip a single-value field when the new selection would need more than one slot.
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
                // Replace can clear missing entries. Add and Remove leave them for Validation.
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
