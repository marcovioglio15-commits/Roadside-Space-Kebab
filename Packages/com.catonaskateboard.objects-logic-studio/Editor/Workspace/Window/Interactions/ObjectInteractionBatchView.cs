using System;
using System.Collections.Generic;
using System.Linq;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Lets the user add, remove or import cards on several checked prefabs.</summary>
    internal sealed class ObjectInteractionBatchView
    {
        #region State

        private static readonly GUIContent[] types = Array.ConvertAll(ObjectInteractionCatalog.Entries, entry => new GUIContent(entry.Name));
        private readonly StudioRowSelection<ObjectInteractionBatch.Row> selection = new StudioRowSelection<ObjectInteractionBatch.Row>();
        private readonly List<ObjectInteractionBatch.Row> visible = new List<ObjectInteractionBatch.Row>();
        private List<ObjectInteractionBatch.Row> rows;
        private ObjectInteractionBatch.Operation operation;
        private ScriptableObject preset;
        private int typeIndex;
        private string query = string.Empty;
        private string status = string.Empty;
        private Vector2 scroll;
        private bool stale;

        #endregion
        #region Properties

        /// <summary>Card type chosen in the operation toolbar.</summary>
        private Type Type => ObjectInteractionCatalog.Entries[typeIndex].Type;

        #endregion
        #region Methods
        #region Drawing

        /// <summary>Requires a new scan after an asset change or Undo.</summary>
        internal void Invalidate()
        {
            stale = rows != null;
        }

        /// <summary>Draws the batch operation and the matching prefab rows in view.</summary>
        /// <param name="workspace">Main workspace checked for pending changes before writing.</param>
        internal void Draw(ObjectWorkspace workspace)
        {
            if (rows == null)
                Refresh();
            using (new ObjectStudioFieldLayout(103f))
                DrawOptions();
            if (stale)
                EditorGUILayout.LabelField("Prefab results may have changed. Refresh before applying.", EditorStyles.miniLabel);
            if (status.Length > 0)
                EditorGUILayout.LabelField(status, EditorStyles.wordWrappedMiniLabel);
            DrawActions(workspace);
            using ObjectWorkspaceGUI.RowsScope view = new ObjectWorkspaceGUI.RowsScope(visible.Count, ref scroll);
            for (int index = view.First; index < view.End; index++)
            {
                ObjectInteractionBatch.Row row = visible[index];
                GUI.Label(selection.DrawRow(view.Row(index), row, visible), row.Label);
            }
        }

        /// <summary>Shows the operation, card type, search and preset field when importing.</summary>
        private void DrawOptions()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUI.BeginChangeCheck();
                operation = (ObjectInteractionBatch.Operation)EditorGUILayout.EnumPopup(new GUIContent("Operation",
                    "Add disabled cards, remove selected cards or import settings into them."),
                    operation, GUILayout.MaxWidth(250f));
                typeIndex = EditorGUILayout.Popup(new GUIContent("Interaction", "Card type to find in the project."),
                    typeIndex, types, GUILayout.MaxWidth(255f));
                if (EditorGUI.EndChangeCheck() || GUILayout.Button(new GUIContent("Refresh", "Rebuild eligible prefab destinations."), EditorStyles.miniButton))
                {
                    Refresh();
                    GUIUtility.ExitGUI();
                }
                GUILayout.FlexibleSpace();
            }
            if (operation == ObjectInteractionBatch.Operation.ImportPreset)
                using (new EditorGUILayout.HorizontalScope())
                {
                    preset = (ScriptableObject)EditorGUILayout.ObjectField(new GUIContent("Preset", "Drag a compatible interaction or settings-group preset."),
                        preset, typeof(ScriptableObject), false, GUILayout.MaxWidth(430f));
                    if (GUILayout.Button(new GUIContent("Choose…", "List project presets matching this interaction type."), EditorStyles.miniButton))
                        PresetMenu();
                    GUILayout.FlexibleSpace();
                }
            EditorGUI.BeginChangeCheck();
            query = EditorGUILayout.TextField(new GUIContent("Prefab Search", "Filter by prefab path, hierarchy or interaction name."), query, GUILayout.MaxWidth(505f));
            if (EditorGUI.EndChangeCheck())
                Filter();
        }

        /// <summary>Lists compatible preset assets, including those saved inside a master.</summary>
        private void PresetMenu()
        {
            Type requested = Type;
            GenericMenu menu = new GenericMenu();
            foreach (string guid in AssetDatabase.FindAssets("t:ObjectInteractionPreset t:ObjectGroupPreset t:ObjectMasterPreset"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
                    if (asset is ScriptableObject candidate && ObjectInteractionBatchPreset.Matches(candidate, requested))
                    {
                        string name = System.IO.Path.GetFileNameWithoutExtension(path) + "/" + candidate.name.Replace("/", "∕");
                        menu.AddItem(new GUIContent(name, path), preset == candidate, () => { if (Type == requested) preset = candidate; });
                    }
            }
            if (menu.GetItemCount() == 0)
                menu.AddDisabledItem(new GUIContent("No compatible presets found"));
            menu.ShowAsContext();
        }

        /// <summary>Shows the selection controls and the action for the checked rows.</summary>
        /// <param name="workspace">Main workspace consulted before writing.</param>
        private void DrawActions(ObjectWorkspace workspace)
        {
            using EditorGUILayout.HorizontalScope row = new EditorGUILayout.HorizontalScope();
            EditorGUILayout.LabelField(new GUIContent(selection.Count + " selected · " + visible.Count + " matching",
                "Shift selects a range. Ctrl or Command toggles a row."), EditorStyles.miniLabel, GUILayout.ExpandWidth(false));
            if (GUILayout.Button(new GUIContent("Select Filtered", "Check every filtered destination."), EditorStyles.miniButton))
                selection.Include(visible);
            if (GUILayout.Button(new GUIContent("Clear", "Deselect the checked destinations."), EditorStyles.miniButton))
                selection.Clear();
            bool compatible = operation != ObjectInteractionBatch.Operation.ImportPreset || ObjectInteractionBatchPreset.Matches(preset, Type);
            using (new EditorGUI.DisabledScope(!compatible || selection.Count == 0 || stale))
                if (GUILayout.Button(ApplyLabel(), EditorStyles.miniButton))
                {
                    Apply(workspace);
                    GUIUtility.ExitGUI();
                }
            if (!compatible && preset != null)
                GUILayout.Label("This preset uses a different interaction type.", EditorStyles.miniLabel);
            GUILayout.FlexibleSpace();
        }

        /// <summary>Gets the button label and hint for the selected operation.</summary>
        /// <returns>Action caption and its scope.</returns>
        private GUIContent ApplyLabel()
        {
            return operation switch
            {
                ObjectInteractionBatch.Operation.Add => new GUIContent("Add to Selected", "Add one disabled interaction to each checked prefab root."),
                ObjectInteractionBatch.Operation.Remove => new GUIContent("Remove Selected", "Remove the exact checked interaction components."),
                _ => new GUIContent("Import to Selected", "Copy this asset's settings into each checked interaction.")
            };
        }

        #endregion
        #region Selection and Save

        /// <summary>Rescans when the operation or interaction type changes.</summary>
        private void Refresh()
        {
            rows = ObjectInteractionBatch.Scan(Type, operation);
            stale = false;
            selection.Clear();
            Filter();
        }

        /// <summary>Filters the scan results and drops selections hidden by the search.</summary>
        private void Filter()
        {
            visible.Clear();
            string filter = query.Trim();
            foreach (ObjectInteractionBatch.Row row in rows)
                if (row.Search.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)
                    visible.Add(row);
            selection.Retain(visible);
            scroll = Vector2.zero;
        }

        /// <summary>Runs the operation for checked prefabs and reports skipped assets.</summary>
        /// <param name="workspace">Live Studio workspace used to protect pending changes.</param>
        private void Apply(ObjectWorkspace workspace)
        {
            if (operation == ObjectInteractionBatch.Operation.Remove && !EditorUtility.DisplayDialog("Remove interactions",
                "Remove " + selection.Count + " selected cards from their prefabs?", "Remove", "Cancel"))
                return;
            List<string> warnings = new List<string>();
            int changed = ObjectInteractionBatch.Apply(visible.Where(selection.Contains), Type, operation, preset, workspace, warnings);
            status = changed + " interactions changed." + (warnings.Count > 0 ? " " + warnings.Count + " prefabs skipped. See Console." : string.Empty);
            if (warnings.Count > 0)
                Debug.LogWarning("Objects Logic Studio interaction batch\n" + string.Join("\n", warnings));
            if (changed > 0)
                Invalidate();
        }

        #endregion
        #endregion
    }
}
