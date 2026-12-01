using System;
using System.Collections.Generic;
using System.Linq;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Filters a saved property across prefabs, edits one proposed value and applies it to checked rows.</summary>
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

        /// <summary>Keeps the clicked field and value independent of later Single Prefab navigation.</summary>
        /// <param name="source">Property and proposed value captured by the context menu.</param>
        /// <param name="tooltip">Explanation from the original field.</param>
        internal ObjectMassEditView(ObjectFieldTarget source, string tooltip)
        {
            this.source = source;
            label = new GUIContent(ObjectMassEditIndex.Name(source.Type) + "  ·  " + ObjectMassEditIndex.DisplayPath(source.Path), tooltip);
        }

        /// <summary>Marks cached prefab values stale after a project edit or Undo event.</summary>
        internal void Invalidate()
        {
            stale = rows != null;
        }

        /// <summary>Releases the unapplied value buffer when the window closes.</summary>
        public void Dispose()
        {
            proposal?.Dispose();
            proposal = null;
        }

        #endregion
        #region Drawing

        /// <summary>Draws the selected property and only its compatible prefab destinations.</summary>
        /// <param name="workspace">Retained single-prefab state used to protect pending drafts.</param>
        internal void Draw(ObjectWorkspace workspace)
        {
            // Opening the field window is the user's explicit request to index matching assets.
            if (rows == null)
                Scan();
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label(label, EditorStyles.boldLabel);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button(new GUIContent("Refresh Prefabs", "Rebuild the saved values for this property."), EditorStyles.miniButton))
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

        /// <summary>Filters the prefab rows for the already chosen property.</summary>
        private void DrawFilters()
        {
            using EditorGUILayout.HorizontalScope row = new EditorGUILayout.HorizontalScope();
            EditorGUI.BeginChangeCheck();
            prefabSearch = EditorGUILayout.TextField(new GUIContent("Prefab Search", "Filter by prefab path, hierarchy or interaction name."),
                prefabSearch, GUILayout.MaxWidth(350f));
            valueSearch = EditorGUILayout.TextField(new GUIContent("Current Value", "Find saved values by text, number, enum label, or asset name."),
                valueSearch, GUILayout.MaxWidth(350f));
            GUILayout.FlexibleSpace();
            if (EditorGUI.EndChangeCheck())
                FilterRows();
        }

        /// <summary>Edits one candidate value without changing the saved prefab used as its template.</summary>
        /// <param name="workspace">Workspace used to detect conflicts when applying.</param>
        private void DrawProposal(ObjectWorkspace workspace)
        {
            // The proposal's SerializedObject stays unapplied. The transaction writes only its chosen property.
            using SerializedProperty property = proposal?.targetObject != null ? proposal.FindProperty(source.Path) : null;
            if (property != null)
                DrawValue(property);
            else
                EditorGUILayout.LabelField("Value unavailable. Use a matching row or refresh the prefabs.", EditorStyles.miniLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(new GUIContent(selected.Count + " selected · " + visible.Count + " matching",
                    "Shift selects a range. Ctrl or Command toggles a row."), EditorStyles.miniLabel, GUILayout.ExpandWidth(false));
                if (GUILayout.Button(new GUIContent("Select Filtered", "Include every property matching the current filters."),
                    EditorStyles.miniButton, GUILayout.ExpandWidth(false)))
                    selected.Include(visible);
                if (GUILayout.Button(new GUIContent("Clear", "Deselect the checked destinations."),
                    EditorStyles.miniButton, GUILayout.ExpandWidth(false)))
                    selected.Clear();
                using (new EditorGUI.DisabledScope(selected.Count == 0 || property == null))
                    if (GUILayout.Button(new GUIContent("Apply to Selected", "Save the proposed value on the selected prefab components in one Undo step."),
                        EditorStyles.miniButton, GUILayout.ExpandWidth(false)))
                    {
                        Apply(workspace, property);
                        GUIUtility.ExitGUI();
                    }
                GUILayout.FlexibleSpace();
            }
        }

        /// <summary>Gives ordinary controls their full height and clips only expandable collections.</summary>
        /// <param name="property">Buffered value selected in the finder.</param>
        private void DrawValue(SerializedProperty property)
        {
            using EditorGUILayout.VerticalScope value = new EditorGUILayout.VerticalScope(GUILayout.MaxWidth(700f));
            GUIContent valueLabel = new GUIContent("New Value", label.tooltip);
            // Single controls need their complete native height. Arrays can expand beyond the available space.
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
            // The range-selection order includes all filtered rows, even those outside the viewport.
            using ObjectWorkspaceGUI.RowsScope rows = new ObjectWorkspaceGUI.RowsScope(visible.Count, ref scroll);
            // Clip each saved value beside its component row and provide the full text in the tooltip.
            for (int position = rows.First; position < rows.End; position++)
                DrawRow(visible[position], rows.Row(position));
        }

        /// <summary>Draws one checkbox, saved value and explicit action to use it as the new value.</summary>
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

        /// <summary>Refreshes the current field without replacing edits in an available proposal buffer.</summary>
        private void Scan()
        {
            rows = ObjectMassEditIndex.Scan(source);
            stale = false;
            selected.Clear();
            FilterRows();
            if (proposal?.targetObject != null || rows.Count == 0)
                return;
            // Keep the clicked draft value even when it differs from every saved prefab value.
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

        /// <summary>Filters cached prefab paths and values and drops selections that become hidden.</summary>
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

        /// <summary>Tests a cached label or value using the same filter rules throughout the tab.</summary>
        /// <param name="text">Cached searchable text.</param>
        /// <param name="query">Trimmed search text.</param>
        /// <returns>True when the query occurs in the text, ignoring case.</returns>
        private static bool Matches(string text, string query)
        {
            return text.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>Starts a fresh serialized buffer backed by the chosen saved component.</summary>
        /// <param name="owner">Saved component supplying an editable template.</param>
        private void SetProposal(Component owner)
        {
            Dispose();
            proposalScroll = Vector2.zero;
            if (owner != null)
                proposal = new SerializedObject(owner);
        }

        /// <summary>Saves one typed property proposal to the checked rows and reports skips.</summary>
        /// <param name="workspace">Single-prefab state kept independent of bulk selection.</param>
        /// <param name="property">Current buffered property shown by New Value.</param>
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
