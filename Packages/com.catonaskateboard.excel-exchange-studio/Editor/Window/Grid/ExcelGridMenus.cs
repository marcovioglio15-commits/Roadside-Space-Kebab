using System;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ExcelExchangeStudio.Editor
{
    /// <summary>Opens insert and remove menus in the gaps between grid cells.</summary>
    internal static class ExcelGridMenus
    {
        #region Methods

        /// <summary>Finds which row or column gap the user right-clicked and opens its menu.</summary>
        /// <param name="preset">Current grid dimensions.</param>
        /// <param name="geometry">Cell positions and gap sizes for this grid.</param>
        /// <param name="edit">Callback that applies the chosen grid edit.</param>
        internal static void Draw(ExcelExchangePreset preset, ExcelGridGeometry geometry, Action<bool, bool, int> edit)
        {
            Event input = Event.current;
            if (input.type != EventType.ContextClick)
                return;
            // Find the closest gap in each direction and check whether it contains the click.
            Vector2 point = input.mousePosition;
            int row = Mathf.RoundToInt((point.y - ExcelGridGeometry.Header + ExcelGridGeometry.Gap * 0.5f) / geometry.RowStride) + 1;
            int column = Mathf.RoundToInt((point.x - ExcelGridGeometry.Gutter + ExcelGridGeometry.Gap * 0.5f) / geometry.ColumnStride) + 1;
            bool horizontal = row >= 1 && row <= preset.Rows + 1 && point.x >= ExcelGridGeometry.Gutter
                && point.x <= ExcelGridGeometry.Gutter + preset.Columns * geometry.ColumnStride && Mathf.Abs(point.y - geometry.Boundary(true, row)) <= ExcelGridGeometry.Gap * 0.5f;
            bool vertical = column >= 1 && column <= preset.Columns + 1 && point.y >= ExcelGridGeometry.Header
                && point.y <= ExcelGridGeometry.Header + preset.Rows * geometry.RowStride && Mathf.Abs(point.x - geometry.Boundary(false, column)) <= ExcelGridGeometry.Gap * 0.5f;
            if (!horizontal && !vertical)
                return;
            GenericMenu menu = new GenericMenu();
            if (horizontal)
                Add(menu, true, row, preset.Rows, edit);
            if (horizontal && vertical)
                menu.AddSeparator(string.Empty);
            if (vertical)
                Add(menu, false, column, preset.Columns, edit);
            menu.ShowAsContext();
            input.Use();
        }

        /// <summary>Adds actions for inserting at the gap or removing a neighboring row or column.</summary>
        /// <param name="menu">Native context menu.</param>
        /// <param name="row">Whether this boundary separates rows.</param>
        /// <param name="before">Index immediately after the gap.</param>
        /// <param name="count">Number of rows or columns on this axis.</param>
        /// <param name="edit">Callback that applies the chosen edit.</param>
        private static void Add(GenericMenu menu, bool row, int before, int count, Action<bool, bool, int> edit)
        {
            string axis = row ? "Row" : "Column";
            menu.AddItem(new GUIContent("Insert " + axis + " Here"), false, () => edit(row, true, before));
            if (count > 1 && before > 1)
                menu.AddItem(new GUIContent("Remove " + axis + (row ? " Above" : " Left")), false, () => edit(row, false, before - 1));
            if (count > 1 && before <= count)
                menu.AddItem(new GUIContent("Remove " + axis + (row ? " Below" : " Right")), false, () => edit(row, false, before));
        }

        #endregion
    }
}
