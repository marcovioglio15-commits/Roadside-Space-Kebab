using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ExcelExchangeStudio.Editor
{
    /// <summary>Draws the Excel mapping grid and routes clicks to the layout editor.</summary>
    internal sealed class ExcelLayoutGrid
    {
        #region Fields

        private Vector2 scroll;
        private GUIStyle cellStyle;
        private string focusCell = string.Empty;
        private readonly Dictionary<(int Row, int Column), int> anchors = new Dictionary<(int Row, int Column), int>();
        private readonly Dictionary<int, List<(int Row, int Index)>> repeats = new Dictionary<int, List<(int Row, int Index)>>();
        private static readonly Color anchorTint = new Color(0.65f, 0.85f, 1f);
        private static readonly Color repeatTint = new Color(0.94f, 0.97f, 1f);
        private static readonly Color selectionTint = new Color(0.3f, 0.7f, 1f);

        #endregion
        #region Methods
        #region Drawing

        /// <summary>Draws the visible cells and reports where the user clicked.</summary>
        /// <param name="preset">Current mapping layout.</param>
        /// <param name="fields">Display names for mapped fields.</param>
        /// <param name="width">Cell width chosen in Grid View.</param>
        /// <param name="selected">Current anchor index.</param>
        /// <param name="edit">Handles row and column context-menu operations.</param>
        /// <param name="cell">Address of the clicked cell.</param>
        /// <param name="index">Mapping index at the click, or -1 when there is no mapping to select.</param>
        /// <param name="select">Whether the click was a right-click to inspect a mapping.</param>
        /// <returns>True when a cell was clicked.</returns>
        internal bool Draw(ExcelExchangePreset preset, List<ExcelField> fields, int width, int selected, Action<bool, bool, int> edit, out string cell, out int index, out bool select)
        {
            cell = string.Empty;
            index = -1;
            select = false;
            cellStyle ??= new GUIStyle(EditorStyles.miniButton) { alignment = TextAnchor.MiddleLeft, wordWrap = true,
                fixedHeight = 0f, fixedWidth = 0f, fontSize = 12, padding = new RectOffset(9, 9, 5, 5) };
            BuildIndex(preset);
            // Reserve space for the whole grid and limit drawing to the visible cells.
            ExcelGridGeometry geometry = new ExcelGridGeometry(width);
            Rect viewport = GUILayoutUtility.GetRect(100f, 10000f, 240f, 10000f, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            if (ExcelAddress.TryParse(focusCell, out (int Row, int Column) focus))
            {
                Rect target = geometry.Cell(focus.Row, focus.Column);
                scroll = new Vector2(Math.Max(0f, target.xMax - viewport.width + 30f), Math.Max(0f, target.yMax - viewport.height + 30f));
                focusCell = string.Empty;
            }
            bool hovered = viewport.Contains(Event.current.mousePosition);
            scroll = GUI.BeginScrollView(viewport, scroll, new Rect(0f, 0f, ExcelGridGeometry.Gutter + preset.Columns * geometry.ColumnStride,
                ExcelGridGeometry.Header + preset.Rows * geometry.RowStride));
            if (hovered)
                ExcelGridMenus.Draw(preset, geometry, edit);
            int firstRow = Math.Max(1, (int)(scroll.y / geometry.RowStride));
            int lastRow = Math.Min(preset.Rows, firstRow + (int)(viewport.height / geometry.RowStride) + 2);
            int firstColumn = Math.Max(1, (int)(scroll.x / geometry.ColumnStride));
            int lastColumn = Math.Min(preset.Columns, firstColumn + (int)(viewport.width / geometry.ColumnStride) + 2);
            ExcelGridButtons.Draw(preset, geometry, firstRow, lastRow, firstColumn, lastColumn, out bool editRow, out bool insert, out int position);
            Color background = GUI.backgroundColor;
            // Label the starting cell. Right-clicking a repeated cell selects its starting cell.
            for (int row = firstRow; row <= lastRow; row++)
            {
                for (int column = firstColumn; column <= lastColumn; column++)
                {
                    Rect rect = geometry.Cell(row, column);
                    int anchor = Find(row, column, out bool repeated);
                    ExcelCellMapping mapping = anchor >= 0 ? preset.Mappings[anchor] : null;
                    GUI.backgroundColor = mapping != null ? repeated ? repeatTint : anchor == selected ? selectionTint : anchorTint : background;
                    string caption = mapping != null && !repeated ? ExcelLayoutSchema.Caption(mapping, fields) : string.Empty;
                    string tooltip = ExcelAddress.Format(row, column) + "\nLeft-click to apply the brush. Right-click to inspect." + (mapping != null
                        ? "\n" + ExcelLayoutSchema.Caption(mapping, fields) + "\n" + mapping.Path + (repeated ? "\nThis column starts at " + mapping.Cell : string.Empty) : "\nClick to place the selected mapping.");
                    GUI.Box(rect, new GUIContent(caption, tooltip), cellStyle);
                    if (hovered && Event.current.type == EventType.MouseDown && Event.current.button is 0 or 1 && rect.Contains(Event.current.mousePosition))
                    {
                        select = Event.current.button == 1;
                        cell = ExcelAddress.Format(row, column);
                        index = select || !repeated ? anchor : -1;
                        Event.current.Use();
                    }
                    GUI.backgroundColor = background;
                }
            }
            GUI.EndScrollView();
            if (position > 0)
                edit(editRow, insert, position);
            return cell.Length > 0;
        }

        /// <summary>Scrolls to a mapping on the next draw after Edit Mapping.</summary>
        /// <param name="cell">Starting cell to show.</param>
        internal void Focus(string cell)
        {
            focusCell = cell;
        }

        #endregion
        #region Coordinates

        /// <summary>Indexes starting cells and repeated columns for the current draw.</summary>
        /// <param name="preset">Working copy of the workbook layout.</param>
        private void BuildIndex(ExcelExchangePreset preset)
        {
            anchors.Clear();
            // Reuse the column lists even when the layout changes.
            foreach (List<(int Row, int Index)> column in repeats.Values)
                column.Clear();
            for (int index = 0; index < preset.Mappings.Length; index++)
            {
                ExcelCellMapping mapping = preset.Mappings[index];
                if (!ExcelAddress.TryParse(mapping.Cell, out (int Row, int Column) position))
                    continue;
                anchors.TryAdd(position, index);
                if (mapping.Group.Length == 0)
                    continue;
                if (!repeats.TryGetValue(position.Column, out List<(int Row, int Index)> column))
                    repeats.Add(position.Column, column = new List<(int Row, int Index)>());
                column.Add((position.Row, index));
            }
        }

        /// <summary>Finds the mapping at this cell or the nearest repeated mapping above it.</summary>
        /// <param name="row">Visible row.</param>
        /// <param name="column">Visible column.</param>
        /// <param name="repeated">Whether the cell is part of the column below its starting cell.</param>
        /// <returns>The mapping index or -1 for an empty cell.</returns>
        private int Find(int row, int column, out bool repeated)
        {
            repeated = false;
            if (anchors.TryGetValue((row, column), out int exact))
                return exact;
            int result = -1;
            int nearest = 0;
            if (repeats.TryGetValue(column, out List<(int Row, int Index)> candidates))
                foreach ((int Row, int Index) candidate in candidates)
                    if (candidate.Row < row && candidate.Row > nearest)
                    {
                        nearest = candidate.Row;
                        result = candidate.Index;
                    }
            repeated = result >= 0;
            return result;
        }

        #endregion
        #endregion
    }
}
