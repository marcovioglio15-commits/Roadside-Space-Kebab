using System;
using System.Collections.Generic;
using System.Linq;

namespace CatOnASkateboard.ExcelExchangeStudio.Editor
{
    /// <summary>Finds the worksheet rows to read for a mapped list.</summary>
    internal static class ExcelRowRange
    {
        #region Methods

        /// <summary>Checks the row guide and returns the consecutive item rows in the chosen range.</summary>
        /// <param name="group">List settings for the guide column and end row.</param>
        /// <param name="columns">Mapped columns used by this list on import.</param>
        /// <param name="sheet">Source worksheet.</param>
        /// <returns>Worksheet row numbers to import.</returns>
        internal static List<int> Read(ExcelCollectionGroup group, ExcelCellMapping[] columns, ExcelSheet sheet)
        {
            // Prefer the key column when the group has no explicit guide.
            ExcelCellMapping guide = columns.FirstOrDefault(mapping => mapping.Path == group.Path + "." + group.KeyPath && mapping.Kind == ExcelMappingKind.Data)
                ?? columns.First(mapping => mapping.Kind == ExcelMappingKind.Data);
            (int Row, int Column) anchor = ExcelAddress.Parse(group.GuideCell.Length > 0 ? group.GuideCell : guide.Cell);
            int last = sheet.LastRow;
            switch (group.Extent)
            {
                case ExcelRowExtent.LastRow:
                    last = group.LastRow;
                    break;
                case ExcelRowExtent.ExcelTable:
                    if (!sheet.Tables.TryGetValue(group.TableName, out string range))
                        throw new FormatException("Excel table not found: " + group.TableName);
                    // Totals belong to the workbook, outside the imported item rows.
                    last = ExcelAddress.Parse(range.Split(':').Last()).Row - sheet.TableTotals[group.TableName];
                    break;
            }
            if (last < anchor.Row && group.Policy == ExcelCollectionPolicy.ReplaceCollection)
                return new List<int>();
            if (last < anchor.Row || last > 1048576)
                throw new FormatException("Read Until ends before the first item. Check Last Row and the starting cell: " + guide.Cell);
            List<int> result = new List<int>();
            bool ended = false;
            // Check for data without a key and reject items found after the first blank.
            for (int row = anchor.Row; row <= last; row++)
            {
                ExcelCell key = sheet.Get(row, anchor.Column);
                if (string.IsNullOrEmpty(key.Text))
                {
                    if (group.Extent != ExcelRowExtent.FirstBlankKey)
                        throw new FormatException("An item name is missing in cell " + ExcelAddress.Format(row, anchor.Column));
                    ended = true;
                    if (columns.Any(mapping => !string.IsNullOrEmpty(sheet.Get(row, ExcelAddress.Parse(mapping.Cell).Column).Text)))
                        throw new FormatException("This row has values but no item name. Fill in cell " + ExcelAddress.Format(row, anchor.Column));
                    continue;
                }
                if (ended)
                    throw new FormatException("Data follows an empty row key at " + ExcelAddress.Format(row, anchor.Column) + ". Remove the empty row or select Last Row in Layout.");
                result.Add(row);
            }
            if (result.Count == 0 && group.Policy != ExcelCollectionPolicy.ReplaceCollection)
                throw new FormatException("No rows found at " + guide.Cell + ". Use Replace All only if you intend to empty this list.");
            return result;
        }

        #endregion
    }
}
