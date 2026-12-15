using System;
using System.Collections.Generic;
using System.Linq;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ExcelExchangeStudio.Editor
{
    /// <summary>Lets the user place preset fields and export values on the mapping grid.</summary>
    internal sealed class ExcelLayoutView
    {
        #region Fields

        internal ExcelField SelectedField;
        internal int SelectedMapping = -1;
        internal string Collection = string.Empty;
        internal Action Changed;
        private ExcelCollectionPolicy importMode;
        private ExcelExchangePreset activePreset;
        private readonly Action<bool, bool, int> editStructure;
        private string search = string.Empty;
        private int filter;
        private int mappedFilter;
        private int fieldRole;
        private List<ExcelField> cachedFields;
        private string[] collections = Array.Empty<string>();
        private string[] collectionLabels = Array.Empty<string>();
        private int brush;
        private int cellWidth = 180;
        private bool gridSettings;
        private Vector2 fieldScroll;
        private Vector2 inspectorScroll;
        private GUIStyle fieldStyle;
        private readonly ExcelLayoutGrid grid = new ExcelLayoutGrid();
        private static readonly string[] filters = { "All fields", "Text", "Numbers", "Booleans", "References", "Lists", "Enums", "Vectors & Colors" };
        private static readonly string[] brushes = { "Preset Field", "Export Text", "Export Formula", "Erase" };
        private static readonly string[] mappingFilters = { "All fields", "Mapped", "Unmapped" };

        #endregion
        #region Methods
        #region Construction

        /// <summary>Connects row and column edits from grid buttons and menus.</summary>
        internal ExcelLayoutView()
        {
            editStructure = EditStructure;
        }

        #endregion
        #region Layout

        /// <summary>Draws the field picker, mapping grid, and selected cell settings.</summary>
        /// <param name="preset">Working copy of the workbook layout.</param>
        /// <param name="fields">Preset fields available to map.</param>
        /// <param name="status">Status message shown after a grid action.</param>
        internal void Draw(ExcelExchangePreset preset, List<ExcelField> fields, ref string status)
        {
            activePreset = preset;
            if (cachedFields != fields)
            {
                // Rebuild list choices only when the source field definitions change.
                cachedFields = fields;
                collections = new[] { string.Empty }.Concat(ExcelLayoutSchema.Collections(fields)).ToArray();
                collectionLabels = collections.Select(path => path.Length == 0 ? "Single values" : ExcelLayoutSchema.CollectionLabel(path, fields)).ToArray();
            }
            using EditorGUILayout.HorizontalScope panes = new EditorGUILayout.HorizontalScope();
            using (new EditorGUILayout.VerticalScope(GUILayout.Width(260f)))
            {
                using StudioFieldLayout.WidthScope width = new StudioFieldLayout.WidthScope(260f);
                DrawDestination(preset, fields);
                ExcelLayoutSections.Horizontal();
                DrawFields(fields, preset);
            }
            ExcelLayoutSections.Vertical();
            using (new EditorGUILayout.VerticalScope(GUILayout.ExpandWidth(true)))
            {
                DrawToolbar();
                DrawGridSettings(preset);
                ExcelLayoutSections.Horizontal();
                if (preset.Rows < 1 || preset.Columns < 1 || cellWidth < 1)
                    EditorGUILayout.LabelField("Use positive grid dimensions.", EditorStyles.wordWrappedMiniLabel);
                else if (grid.Draw(preset, fields, cellWidth, SelectedMapping, editStructure, out string cell, out int index, out bool select))
                    Click(preset, cell, index, select, ref status);
            }
            ExcelLayoutSections.Vertical();
            using (new EditorGUILayout.VerticalScope(GUILayout.Width(330f)))
            {
                using StudioFieldLayout.WidthScope width = new StudioFieldLayout.WidthScope(330f);
                using EditorGUILayout.ScrollViewScope scroll = new EditorGUILayout.ScrollViewScope(inspectorScroll);
                inspectorScroll = scroll.scrollPosition;
                ExcelMappingInspector.Draw(preset, fields, this);
            }
        }

        /// <summary>Chooses which list the next column fills and sets its import mode.</summary>
        /// <param name="preset">Current mappings and import policies.</param>
        /// <param name="fields">Collection captions and instructions.</param>
        private void DrawDestination(ExcelExchangePreset preset, List<ExcelField> fields)
        {
            EditorGUILayout.LabelField("Mapping Destination", EditorStyles.boldLabel);
            EditorGUILayout.LabelField(new GUIContent("Rows Represent", "Choose a list for repeated rows or Single values to map one cell per field."));
            int current = Array.IndexOf(collections, Collection);
            int next = StudioFieldGUI.Popup(new GUIContent(string.Empty, "Choose a list from this preset."), Math.Max(0, current), collectionLabels);
            if (next != current && next >= 0)
            {
                Collection = collections[next];
                SelectedField = null;
                fieldRole = 0;
                importMode = preset.Groups.FirstOrDefault(group => group.Path == Collection)?.Policy ?? ExcelCollectionPolicy.UpdateExisting;
            }
            EditorGUILayout.LabelField(Collection.Length > 0
                ? fields.FirstOrDefault(field => field.Collection == Collection)?.CollectionTooltip ?? "One collection item per row."
                : "One property per cell. Choose positions for array items.", EditorStyles.wordWrappedMiniLabel);
            if (Collection.Length == 0)
                return;
            ExcelLayoutSections.Horizontal();
            ExcelCollectionPolicy previous = preset.Groups.FirstOrDefault(group => group.Path == Collection)?.Policy ?? importMode;
            importMode = ExcelCollectionControls.Draw(previous);
            if (importMode != previous)
                foreach (ExcelCollectionGroup group in preset.Groups.Where(group => group.Path == Collection))
                    group.Policy = importMode;
        }

        /// <summary>Shows the action applied by the next left-click on the grid.</summary>
        private void DrawToolbar()
        {
            EditorGUILayout.LabelField("Mapping Grid", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label(new GUIContent("Brush", "Left-click applies the brush. Right-click selects a cell."), GUILayout.Width(44f));
                brush = EditorGUILayout.Popup(brush, brushes, GUILayout.Width(180f));
                if (brush == 0 && SelectedField != null)
                    GUILayout.Label(new GUIContent(SelectedField.Label, SelectedField.Tooltip), EditorStyles.wordWrappedMiniLabel);
                GUILayout.FlexibleSpace();
            }
        }

        /// <summary>Lets the user resize the layout view without changing which rows import.</summary>
        /// <param name="preset">Saved mapping grid dimensions.</param>
        private void DrawGridSettings(ExcelExchangePreset preset)
        {
            gridSettings = EditorGUILayout.Foldout(gridSettings, new GUIContent("Grid View", "Set the display size of the layout grid."), true);
            if (!gridSettings)
                return;
            preset.Rows = StudioFieldGUI.IntField(new GUIContent("Visible Rows", "Number of rows shown in Layout."), preset.Rows, 1, 200);
            preset.Columns = StudioFieldGUI.IntField(new GUIContent("Visible Columns", "Number of columns shown in Layout."), preset.Columns, 1, 30);
            cellWidth = StudioFieldGUI.IntField(new GUIContent("Cell Width", "Width of each cell in the grid."), cellWidth, 160, 360);
        }

        /// <summary>Shows matching preset fields and parent keys for the current destination.</summary>
        /// <param name="fields">Declared preset properties.</param>
        /// <param name="preset">Current mappings used by field markers.</param>
        private void DrawFields(List<ExcelField> fields, ExcelExchangePreset preset)
        {
            EditorGUILayout.LabelField("Preset Fields", EditorStyles.boldLabel);
            bool nested = ExcelPropertyPath.Collections(Collection).Length > 1;
            if (nested)
                fieldRole = StudioFieldGUI.Popup(new GUIContent("Fields", "Item properties update this collection. Parent keys identify which parent receives each row."), fieldRole,
                    new[] { "Item properties", "Parent keys" });
            search = StudioFieldGUI.TextField(new GUIContent("Search", "Find fields by name or description."), search);
            filter = StudioFieldGUI.Popup(new GUIContent("Value Type", "Show text, numbers, checkboxes or other field types."), filter, filters);
            mappedFilter = StudioFieldGUI.Popup(new GUIContent("Mapping", "Show all fields, those already placed or those still available."), mappedFilter, mappingFilters);
            string[] tokens = search.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            fieldStyle ??= new GUIStyle(EditorStyles.miniButton) { fixedHeight = 0f, wordWrap = true,
                alignment = TextAnchor.MiddleLeft, padding = new RectOffset(6, 6, 4, 4) };
            using EditorGUILayout.ScrollViewScope scroll = new EditorGUILayout.ScrollViewScope(fieldScroll);
            fieldScroll = scroll.scrollPosition;
            // Parent key mode lists simple fields from the lists that contain this one.
            foreach (ExcelField field in fields)
            {
                bool parent = Collection.Length > 0 && field.Collection.Length > 0 && Collection.StartsWith(field.Collection + ".", StringComparison.Ordinal);
                if (Collection.Length > 0 && (nested && fieldRole == 1 ? !parent || ExcelPropertyPath.ElementType(field.Type) != null : field.Collection != Collection) || !Matches(field)
                    || tokens.Any(token => (field.Label + " " + field.Path + " " + field.Tooltip).IndexOf(token, StringComparison.OrdinalIgnoreCase) < 0))
                    continue;
                bool mapped = preset.Mappings.Any(mapping => mapping.Kind is ExcelMappingKind.Data or ExcelMappingKind.ParentKey && mapping.Path == field.Path);
                if (mappedFilter == 1 && !mapped || mappedFilter == 2 && mapped)
                    continue;
                string caption = Collection.Length > 0 && !parent ? ExcelLayoutSchema.Label(field.Path.Substring(Collection.Length + 1)) : field.Label;
                GUIContent label = new GUIContent((mapped ? "● " : string.Empty) + caption + (parent ? " (parent key)" : string.Empty),
                    field.Tooltip + "\n" + field.Path + "\nSelect, then click its first cell.");
                Rect rect = GUILayoutUtility.GetRect(label, fieldStyle, GUILayout.ExpandWidth(true), GUILayout.MinHeight(32f));
                Color background = GUI.backgroundColor;
                GUI.backgroundColor = SelectedField == field && brush == 0 ? new Color(0.3f, 0.7f, 1f) : background;
                if (GUI.Button(rect, label, fieldStyle))
                {
                    SelectedField = field;
                    brush = 0;
                }
                GUI.backgroundColor = background;
            }
        }

        /// <summary>Checks a field against the selected value type filter.</summary>
        /// <param name="field">Cached declaration.</param>
        /// <returns>Whether this field matches the selected filter.</returns>
        private bool Matches(ExcelField field)
        {
            return filter switch
            {
                1 => field.Type == typeof(string),
                2 => field.Type.IsPrimitive && field.Type != typeof(bool) && field.Type != typeof(char),
                3 => field.Type == typeof(bool),
                4 => typeof(UnityEngine.Object).IsAssignableFrom(field.Type),
                5 => ExcelPropertyPath.ElementType(field.Type) != null,
                6 => field.Type.IsEnum,
                7 => field.Type.IsValueType && !field.Type.IsPrimitive && !field.Type.IsEnum,
                _ => true
            };
        }

        #endregion
        #region Mapping

        /// <summary>Selects and scrolls to the mapping chosen in the import preview.</summary>
        /// <param name="preset">Current mapping settings.</param>
        /// <param name="fields">Available preset fields.</param>
        /// <param name="path">Affected field path.</param>
        /// <param name="anchor">Starting cell of the affected column.</param>
        internal void Focus(ExcelExchangePreset preset, List<ExcelField> fields, string path, string anchor)
        {
            int index = Array.FindIndex(preset.Mappings, mapping => mapping.Path == path && mapping.Cell == anchor);
            if (index < 0)
                return;
            string message = string.Empty;
            Click(preset, anchor, index, true, ref message);
            SelectedField = fields.FirstOrDefault(field => field.Path == path);
            brush = 0;
            grid.Focus(anchor);
        }

        /// <summary>Resets grid selection and loads the first list group from the chosen layout.</summary>
        /// <param name="preset">Saved configuration or null for an empty selection.</param>
        internal void Select(ExcelExchangePreset preset)
        {
            SelectedMapping = -1;
            SelectedField = null;
            Collection = preset?.Groups.FirstOrDefault()?.Path ?? string.Empty;
            importMode = preset?.Groups.FirstOrDefault()?.Policy ?? ExcelCollectionPolicy.UpdateExisting;
            fieldRole = 0;
            fieldScroll = Vector2.zero;
        }

        /// <summary>Inspects a mapping on right-click or applies the brush on left-click.</summary>
        /// <param name="preset">Working copy of the workbook layout.</param>
        /// <param name="cell">Cell address that was clicked.</param>
        /// <param name="existing">Mapping index at the click, or -1 if none.</param>
        /// <param name="select">Whether the user right-clicked to inspect the cell.</param>
        /// <param name="status">Message shown when the brush needs a field first.</param>
        private void Click(ExcelExchangePreset preset, string cell, int existing, bool select, ref string status)
        {
            if (select)
            {
                SelectedMapping = existing;
                if (existing < 0)
                    return;
                Collection = ExcelLayoutSchema.Collection(preset, preset.Mappings[existing]);
                fieldRole = preset.Mappings[existing].Kind == ExcelMappingKind.ParentKey ? 1 : 0;
                return;
            }
            if (brush == 3)
            {
                // Drop the group too if this erases its last column.
                if (existing >= 0)
                    preset.Mappings = preset.Mappings.Where((mapping, index) => index != existing).ToArray();
                preset.Groups = preset.Groups.Where(group => preset.Mappings.Any(mapping => mapping.Group == group.Name)).ToArray();
                SelectedMapping = -1;
                GUI.changed = true;
                return;
            }
            if (brush == 0 && SelectedField == null)
            {
                status = "Select a preset field, then click its first spreadsheet cell.";
                return;
            }
            ExcelCellMapping added = new ExcelCellMapping { Cell = cell,
                Kind = brush switch { 1 => ExcelMappingKind.Literal, 2 => ExcelMappingKind.Formula, _ => ExcelMappingKind.Data } };
            if (brush == 0)
            {
                // An ancestor field identifies the parent of the list filled by each row.
                added.Path = SelectedField.Path;
                if (Collection.Length > 0 && SelectedField.Collection != Collection)
                    added.Kind = ExcelMappingKind.ParentKey;
                if (Collection.Length == 0)
                    added.Indices = new int[ExcelPropertyPath.Collections(added.Path).Length];
            }
            if (Collection.Length > 0 && added.Kind is ExcelMappingKind.Data or ExcelMappingKind.ParentKey)
            {
                ExcelCollectionGroup group = ExcelLayoutSchema.Bind(preset, Collection, cell);
                group.Policy = importMode;
                added.Group = group.Name;
            }
            if (existing >= 0)
                preset.Mappings[existing] = added;
            else
                preset.Mappings = preset.Mappings.Concat(new[] { added }).ToArray();
            SelectedMapping = existing >= 0 ? existing : preset.Mappings.Length - 1;
            preset.Groups = preset.Groups.Where(group => preset.Mappings.Any(mapping => mapping.Group == group.Name)).ToArray();
            GUI.changed = true;
        }

        /// <summary>Runs a grid insert or remove action and keeps the selected mapping if it still exists.</summary>
        /// <param name="row">True for rows. False for columns.</param>
        /// <param name="insert">Whether to insert a new coordinate.</param>
        /// <param name="position">One-based affected coordinate.</param>
        private void EditStructure(bool row, bool insert, int position)
        {
            if (activePreset == null)
                return;
            ExcelCellMapping selected = SelectedMapping >= 0 && SelectedMapping < activePreset.Mappings.Length ? activePreset.Mappings[SelectedMapping] : null;
            try
            {
                ExcelGridStructure.Change(activePreset, row, insert, position);
                SelectedMapping = Array.IndexOf(activePreset.Mappings, selected);
                Changed?.Invoke();
                GUI.changed = true;
            }
            catch (Exception exception) when (exception is InvalidOperationException or FormatException or OverflowException)
            {
                Debug.LogWarning(exception.Message);
            }
        }

        #endregion
        #endregion
    }
}
