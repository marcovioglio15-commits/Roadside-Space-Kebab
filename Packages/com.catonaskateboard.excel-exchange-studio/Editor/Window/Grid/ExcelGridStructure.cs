using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;

namespace CatOnASkateboard.ExcelExchangeStudio.Editor
{
    /// <summary>Inserts or removes rows and columns in the Excel mapping layout.</summary>
    internal static class ExcelGridStructure
    {
        #region Methods
        #region Editing

        /// <summary>Moves layout cells, row guides, and end rows in one Undo step.</summary>
        /// <param name="preset">Working copy of the mapping.</param>
        /// <param name="row">True to edit rows. False to edit columns.</param>
        /// <param name="insert">True to insert. False to remove.</param>
        /// <param name="position">One-based inserted or removed coordinate.</param>
        internal static void Change(ExcelExchangePreset preset, bool row, bool insert, int position)
        {
            int count = row ? preset.Rows : preset.Columns;
            int maximum = row ? 1048576 : 16384;
            if (position < 1 || position > count + (insert ? 1 : 0) || !insert && count <= 1 || insert && count >= maximum)
                throw new InvalidOperationException("Choose an existing grid coordinate. Keep at least one row and column.");
            // Check Excel's address limits before making any changes.
            foreach (ExcelCellMapping mapping in preset.Mappings)
                Validate(mapping.Cell, row, insert, maximum);
            foreach (ExcelCollectionGroup group in preset.Groups)
            {
                if (group.GuideCell.Length > 0)
                    Validate(group.GuideCell, row, insert, maximum);
                if (row && insert && group.Extent == ExcelRowExtent.LastRow && group.LastRow >= maximum)
                    throw new InvalidOperationException("This edit would move the final import row outside Excel worksheet limits.");
            }
            Undo.RegisterCompleteObjectUndo(preset, (insert ? "Insert " : "Remove ") + (row ? "Mapping Row" : "Mapping Column"));
            List<ExcelCellMapping> available = new List<ExcelCellMapping>();
            // Shift surviving anchors and drop mappings in the deleted row or column.
            foreach (ExcelCellMapping mapping in preset.Mappings)
            {
                string moved = Move(mapping.Cell, row, insert, position);
                if (moved.Length == 0)
                    continue;
                mapping.Cell = moved;
                available.Add(mapping);
            }
            preset.Mappings = available.ToArray();
            // A group with no columns left no longer needs its own row settings.
            preset.Groups = preset.Groups.Where(group => available.Any(mapping => mapping.Group == group.Name)).ToArray();
            foreach (ExcelCollectionGroup group in preset.Groups)
            {
                if (group.GuideCell.Length > 0)
                    group.GuideCell = Move(group.GuideCell, row, insert, position);
                if (row && group.Extent == ExcelRowExtent.LastRow && group.LastRow >= position)
                    group.LastRow += insert ? 1 : -1;
            }
            if (row)
                preset.Rows += insert ? 1 : -1;
            else
                preset.Columns += insert ? 1 : -1;
        }

        #endregion
        #region Coordinates

        /// <summary>Checks an address before a row or column insertion can shift it.</summary>
        /// <param name="address">Mapped anchor or guide.</param>
        /// <param name="row">True for rows. False for columns.</param>
        /// <param name="insert">Whether a new coordinate is inserted.</param>
        /// <param name="maximum">Excel limit for this axis.</param>
        private static void Validate(string address, bool row, bool insert, int maximum)
        {
            (int Row, int Column) cell = ExcelAddress.Parse(address);
            if (insert && (row ? cell.Row : cell.Column) >= maximum)
                throw new InvalidOperationException("This edit would move a mapping outside Excel worksheet limits.");
        }

        /// <summary>Shifts a cell address when its layout row or column moves.</summary>
        /// <param name="address">Existing anchor or row guide.</param>
        /// <param name="row">True for rows. False for columns.</param>
        /// <param name="insert">Whether to insert a coordinate.</param>
        /// <param name="position">Inserted or removed index.</param>
        /// <returns>The translated address, or empty for a removed cell.</returns>
        private static string Move(string address, bool row, bool insert, int position)
        {
            (int Row, int Column) cell = ExcelAddress.Parse(address);
            int value = row ? cell.Row : cell.Column;
            if (!insert && value == position)
                return string.Empty;
            if (value >= position)
                value += insert ? 1 : -1;
            return ExcelAddress.Format(row ? value : cell.Row, row ? cell.Column : value);
        }

        #endregion
        #endregion
    }
}
