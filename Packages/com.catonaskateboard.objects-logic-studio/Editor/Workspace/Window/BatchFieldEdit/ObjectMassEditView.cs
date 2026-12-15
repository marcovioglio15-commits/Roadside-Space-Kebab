using System;
using System.Collections.Generic;
using System.Linq;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Lets the user filter prefab fields and save one new value to the checked rows.</summary>
    internal sealed class ObjectMassEditView : IDisposable
    {
        #region State

        private readonly ObjectFieldTarget source;
        private readonly GUIContent label;
        private readonly StudioRowSelection<ObjectMassEditIndex.Row> selected = new StudioRowSelection<ObjectMassEditIndex.Row>();
        private readonly List<ObjectMassEditIndex.Row> visible = new List<ObjectMassEditIndex.Row>();
        private List<ObjectMassEditIndex.Row> rows;
        private SerializedObject proposal;
        private string prefabSearch = string.Empty;
        private string valueSearch = string.Empty;
        private string status = string.Empty;
        private bool stale;
        private Vector2 scroll;
        private Vector2 proposalScroll;

        #endregion
        #region Methods
        #region Lifecycle

        /// <summary>Starts the view with the field captured by the context menu.</summary>
        /// <param name="source">Selected field and its starting value.</param>
        /// <param name="tooltip">Tooltip from the original field.</param>
        internal ObjectMassEditView(ObjectFieldTarget source, string tooltip)
        {
            this.source = source;
            label = new GUIContent(ObjectMassEditIndex.Name(source.Type) + "  ·  " + ObjectMassEditIndex.DisplayPath(source.Path), tooltip);
        }

        /// <summary>Requires a new scan after an asset change.</summary>
        internal void Invalidate()
        {
            stale = rows != null;
        }

        /// <summary>Releases the buffer that holds the new value.</summary>
        public void Dispose()
        {
            proposal?.Dispose();
            proposal = null;
        }

        #endregion
        #region Drawing

        /// <summary>Draws the new value, filters and matching prefab fields.</summary>
        /// <param name="workspace">Single Prefab workspace used to check for pending drafts.</param>
        internal void Draw(ObjectWorkspace workspace)
        {
            // Scan once when the window opens. Later scans use Refresh Prefabs.
            if (rows == null)
                Scan();
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label(label, EditorStyles.boldLabel);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button(new GUIContent("Refresh Prefabs", "Read the current values from matching prefabs."), EditorStyles.miniButton))
                {
                    Scan();
                    GUIUtility.ExitGUI();
                }
            }
            if (stale)
                EditorGUILayout.LabelField("Prefab results may have changed. Refresh before applying.", EditorStyles.miniLabel);
            if (status.Length > 0)
                EditorGUILayout.LabelField(status, EditorStyles.wordWrappedMiniLabel);
            if (rows.Count == 0)
            {
                EditorGUILayout.LabelField("No prefabs expose this property.", EditorStyles.miniLabel);
                return;
            }
            using ObjectStudioFieldLayout layout = new ObjectStudioFieldLayout(104f);
            DrawFilters();
            using (new EditorGUI.DisabledScope(stale))
                DrawProposal(workspace);
            DrawResults();
        }

        /// <summary>Filters the scan by prefab path, interaction name or saved value.</summary>
        private void DrawFilters()
        {
            using EditorGUILayout.HorizontalScope row = new EditorGUILayout.HorizontalScope();
            EditorGUI.BeginChangeCheck();
            prefabSearch = EditorGUILayout.TextField(new GUIContent("Prefab Search", "Filter by prefab path, hierarchy or interaction name."),
                prefabSearch, GUILayout.MaxWidth(350f));
            valueSearch = EditorGUILayout.TextField(new GUIContent("Current Value", "Filter by the value currently saved on the prefab."),
                valueSearch, GUILayout.MaxWidth(350f));
            GUILayout.FlexibleSpace();
            if (EditorGUI.EndChangeCheck())
                FilterRows();
        }

        /// <summary>Edits the new value in a buffer and offers Apply for the checked rows.</summary>
        /// <param name="workspace">Workspace used to detect conflicts when applying.</param>
        private void DrawProposal(ObjectWorkspace workspace)
        {
            // Keep the new value in the buffer until the user applies it to checked rows.
            using SerializedProperty property = proposal?.targetObject != null ? proposal.FindProperty(source.Path) : null;
            if (property != null)
                DrawValue(property);
            else
                EditorGUILayout.LabelField("Value unavailable. Use a matching row or refresh the prefabs.", EditorStyles.miniLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(new GUIContent(selected.Count + " selected · " + visible.Count + " matching",
                    "Shift selects a range. Ctrl or Command toggles a row."), EditorStyles.miniLabel, GUILayout.ExpandWidth(false));
                if (GUILayout.Button(new GUIContent("Select Filtered", "Check every row that matches the filters."),
                    EditorStyles.miniButton, GUILayout.ExpandWidth(false)))
                    selected.Include(visible);
                if (GUILayout.Button(new GUIContent("Clear", "Uncheck all rows."),
                    EditorStyles.miniButton, GUILayout.ExpandWidth(false)))
                    selected.Clear();
                using (new EditorGUI.DisabledScope(selected.Count == 0 || property == null))
                    if (GUILayout.Button(new GUIContent("Apply to Selected", "Save New Value to the checked components in one Undo step."),
                        EditorStyles.miniButton, GUILayout.ExpandWidth(false)))
                    {
                        Apply(workspace, property);
                        GUIUtility.ExitGUI();
                    }
                GUILayout.FlexibleSpace();
            }
        }

        /// <summary>Draws New Value and puts expanded settings or arrays in a scroll view.</summary>
        /// <param name="property">Field in the new value buffer.</param>
        private void DrawValue(SerializedProperty property)
        {
            using EditorGUILayout.VerticalScope value = new EditorGUILayout.VerticalScope(GUILayout.MaxWidth(700f));
            GUIContent valueLabel = new GUIContent("New Value", label.tooltip);
            // Give single controls their full height and scroll longer arrays and groups.
            if (property.propertyType != SerializedPropertyType.Generic)
            {
                ObjectMassEditValue.Draw(property, valueLabel);
                return;
            }
            if (!ObjectMassEditValue.Foldout(property, valueLabel))
                return;
            using EditorGUILayout.ScrollViewScope scrollView = new EditorGUILayout.ScrollViewScope(proposalScroll, GUILayout.MinHeight(120f), GUILayout.MaxHeight(180f));
            using EditorGUI.IndentLevelScope indent = new EditorGUI.IndentLevelScope();
            proposalScroll = scrollView.scrollPosition;
            ObjectMassEditValue.DrawChildren(property, valueLabel);
        }

        /// <summary>Draws only the rows inside the visible scroll area.</summary>
        private void DrawResults()
        {
            // Range selection can still reach filtered rows outside the viewport.
            using ObjectWorkspaceGUI.RowsScope rows = new ObjectWorkspaceGUI.RowsScope(visible.Count, ref scroll);
            for (int position = rows.First; position < rows.End; position++)
                DrawRow(visible[position], rows.Row(position));
        }

        /// <summary>Draws a component row with its saved value and a button to copy that value.</summary>
        /// <param name="result">Indexed component and saved field.</param>
        /// <param name="row">Visible row rectangle.</param>
        private void DrawRow(ObjectMassEditIndex.Row result, Rect row)
        {
            const float buttonWidth = 45f;
            Rect use = new Rect(row.xMax - buttonWidth, row.y, buttonWidth, EditorGUIUtility.singleLineHeight);
            Rect content = selected.DrawRow(row, result, visible, use);
            float nameWidth = Mathf.Max(0f, content.width * 0.56f);
            GUI.Label(new Rect(content.x, row.y, nameWidth, row.height), result.Label);
            GUI.Label(new Rect(content.x + nameWidth, row.y, Mathf.Max(0f, content.width - nameWidth - buttonWidth), row.height), result.Value);
            using (new EditorGUI.DisabledScope(stale || result.Owner == null))
                if (GUI.Button(use, new GUIContent("Use", "Load this row's saved value into New Value."), EditorStyles.miniButton))
                    SetProposal(result.Owner);
        }

        #endregion
        #region Filters and Apply

        /// <summary>Refreshes the result list and keeps the new value if its buffer is still valid.</summary>
        private void Scan()
        {
            rows = ObjectMassEditIndex.Scan(source);
            stale = false;
            selected.Clear();
            FilterRows();
            if (proposal?.targetObject != null || rows.Count == 0)
                return;
            // Start with the clicked draft value. Use a matching prefab as the buffer if needed.
            Component owner = source.Source;
            if (owner != null && EditorUtility.IsPersistent(owner))
            {
                using SerializedObject sourceData = new SerializedObject(owner);
                using SerializedProperty saved = sourceData.FindProperty(source.Path);
                if (!source.Value.Accepts(saved))
                    owner = null;
            }
            else
                owner = null;
            if (owner == null)
                owner = rows[0].Owner;
            SetProposal(owner);
            try
            {
                using SerializedProperty property = proposal.FindProperty(source.Path);
                source.Value.Apply(property, reference => ObjectFieldBatch.MapReference(reference, source.Source, owner));
            }
            catch (InvalidOperationException exception)
            {
                Dispose();
                status = exception.Message + " Use a matching row as the value template.";
            }
        }

        /// <summary>Keeps rows matching both filters and clears checks on hidden rows.</summary>
        private void FilterRows()
        {
            visible.Clear();
            string prefab = prefabSearch.Trim();
            string value = valueSearch.Trim();
            foreach (ObjectMassEditIndex.Row row in rows)
                if (Matches(row.Search, prefab) && Matches(row.Value, value))
                    visible.Add(row);
            selected.Retain(visible);
            scroll = Vector2.zero;
        }

        /// <summary>Checks whether a row contains the search text.</summary>
        /// <param name="text">Cached searchable text.</param>
        /// <param name="query">Trimmed search text.</param>
        /// <returns>True when the query occurs in the text, ignoring case.</returns>
        private static bool Matches(string text, string query)
        {
            return text.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>Starts a fresh value buffer from the chosen component.</summary>
        /// <param name="owner">Saved component supplying an editable template.</param>
        private void SetProposal(Component owner)
        {
            Dispose();
            proposalScroll = Vector2.zero;
            if (owner != null)
                proposal = new SerializedObject(owner);
        }

        /// <summary>Saves New Value to the checked components and reports any skips.</summary>
        /// <param name="workspace">Single Prefab workspace used to check for pending edits.</param>
        /// <param name="property">Field containing New Value.</param>
        private void Apply(ObjectWorkspace workspace, SerializedProperty property)
        {
            try
            {
                ObjectFieldTarget target = new ObjectFieldTarget(source.Type, null, (Component)proposal.targetObject, source.Path, new StudioPropertyValue(property));
                List<string> warnings = new List<string>();
                int count = ObjectMassEditTransaction.Apply(target, visible.Where(selected.Contains), workspace, warnings);
                status = count + " fields updated." + (warnings.Count > 0 ? " Skipped " + warnings.Count + " entries. See Console." : string.Empty);
                if (warnings.Count > 0)
                    Debug.LogWarning("Objects Logic Studio bulk edit\n" + string.Join("\n", warnings));
                if (count > 0)
                    Invalidate();
            }
            catch (Exception exception)
            {
                status = "Bulk edit failed: " + exception.Message;
            }
        }

        #endregion
        #endregion
    }
}
