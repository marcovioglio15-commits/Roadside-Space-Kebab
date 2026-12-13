using System;
using System.Collections.Generic;
using System.Globalization;

namespace CatOnASkateboard.ExcelExchangeStudio.Editor
{
    /// <summary>Cell types recognized when reading and writing a workbook.</summary>
    public enum ExcelCellKind { Blank, Text, Number, Boolean, Error }

    /// <summary>Holds the value, formula, and style of one worksheet cell.</summary>
    public readonly struct ExcelCell
    {
        #region Fields

        public readonly string Text;
        public readonly ExcelCellKind Kind;
        public readonly string Formula;
        public readonly string Style;

        #endregion
        #region Methods

        /// <summary>Keeps the data needed to read or rewrite the cell.</summary>
        /// <param name="text">Cell text or the saved formula result.</param>
        /// <param name="kind">Type used when converting the cell.</param>
        /// <param name="formula">Formula without the leading equals sign.</param>
        /// <param name="style">Template style index.</param>
        public ExcelCell(string text, ExcelCellKind kind = ExcelCellKind.Text, string formula = "", string style = "")
        {
            Text = text ?? string.Empty;
            Kind = kind;
            Formula = formula ?? string.Empty;
            Style = style ?? string.Empty;
        }

        #endregion
    }

    /// <summary>Stores worksheet cells by address, along with table and merge ranges.</summary>
    public sealed class ExcelSheet
    {
        #region Fields

        public readonly string Name;
        public readonly Dictionary<(int Row, int Column), ExcelCell> Cells = new Dictionary<(int, int), ExcelCell>();
        public readonly Dictionary<string, string> Tables = new Dictionary<string, string>(StringComparer.Ordinal);
        public readonly Dictionary<string, int> TableTotals = new Dictionary<string, int>(StringComparer.Ordinal);
        public readonly List<string> MergedRanges = new List<string>();
        public int LastRow;
        public int LastColumn;

        #endregion
        #region Methods

        /// <summary>Creates a sheet with the name used by the workbook tab.</summary>
        /// <param name="name">Exact sheet name.</param>
        public ExcelSheet(string name)
        {
            Name = name;
        }

        /// <summary>Reads a cell for import or template comparison.</summary>
        /// <param name="row">One-based row.</param>
        /// <param name="column">One-based column.</param>
        /// <returns>The stored cell, or a blank when no cell exists at that address.</returns>
        public ExcelCell Get(int row, int column)
        {
            return Cells.TryGetValue((row, column), out ExcelCell cell) ? cell : new ExcelCell(string.Empty, ExcelCellKind.Blank);
        }

        /// <summary>Checks whether a mapped address belongs to a merged range.</summary>
        /// <param name="row">One-based row.</param>
        /// <param name="column">One-based column.</param>
        /// <returns>True when a merge covers this cell.</returns>
        public bool IsMerged(int row, int column)
        {
            // Check both corners of each range, including the anchor itself.
            foreach (string range in MergedRanges)
            {
                string[] corners = range.Split(':');
                (int Row, int Column) first = ExcelAddress.Parse(corners[0]);
                (int Row, int Column) last = ExcelAddress.Parse(corners[corners.Length - 1]);
                if (row >= first.Row && row <= last.Row && column >= first.Column && column <= last.Column)
                    return true;
            }
            return false;
        }

        /// <summary>Stores a cell and extends the recorded bounds to include its address.</summary>
        /// <param name="row">One-based row.</param>
        /// <param name="column">One-based column.</param>
        /// <param name="cell">Cell value. A blank can also mark an address for clearing on export.</param>
        public void Set(int row, int column, ExcelCell cell)
        {
            Cells[(row, column)] = cell;
            LastRow = Math.Max(LastRow, row);
            LastColumn = Math.Max(LastColumn, column);
        }

        #endregion
    }

    /// <summary>Holds the named sheets used by import, export, and preview.</summary>
    public sealed class ExcelWorkbook
    {
        #region Fields

        public readonly Dictionary<string, ExcelSheet> Sheets = new Dictionary<string, ExcelSheet>(StringComparer.Ordinal);

        #endregion
        #region Methods

        /// <summary>Returns the named sheet and adds it if the workbook does not have it yet.</summary>
        /// <param name="name">Exact worksheet name.</param>
        /// <returns>Worksheet for this exact tab name.</returns>
        public ExcelSheet Sheet(string name)
        {
            if (!Sheets.TryGetValue(name, out ExcelSheet sheet))
                Sheets.Add(name, sheet = new ExcelSheet(name));
            return sheet;
        }

        #endregion
    }

    /// <summary>Converts between Excel A1 addresses and one-based row and column numbers.</summary>
    public static class ExcelAddress
    {
        #region Methods

        /// <summary>Checks an address that the user is still editing in Layout.</summary>
        /// <param name="address">Editable cell address.</param>
        /// <param name="position">Parsed one-based coordinate, or the default on failure.</param>
        /// <returns>True when the address is usable.</returns>
        public static bool TryParse(string address, out (int Row, int Column) position)
        {
            try
            {
                position = Parse(address);
                return true;
            }
            catch (Exception exception) when (exception is FormatException or OverflowException)
            {
                position = default;
                return false;
            }
        }

        /// <summary>Reads an A1 address within Excel's worksheet limits.</summary>
        /// <param name="address">One cell address without a sheet prefix.</param>
        /// <returns>One-based row and column.</returns>
        public static (int Row, int Column) Parse(string address)
        {
            string value = (address ?? string.Empty).Replace("$", string.Empty).ToUpperInvariant();
            int column = 0;
            int index = 0;
            // Decode the leading letters before parsing the row number.
            while (index < value.Length && value[index] >= 'A' && value[index] <= 'Z')
                column = checked(column * 26 + value[index++] - 'A' + 1);
            if (column < 1 || column > 16384 || !int.TryParse(value.Substring(index), NumberStyles.None, CultureInfo.InvariantCulture, out int row)
                || row < 1 || row > 1048576)
                throw new FormatException("Choose a cell between A1 and XFD1048576: " + address);
            return (row, column);
        }

        /// <summary>Formats a grid coordinate as an A1 address for a mapping or message.</summary>
        /// <param name="row">Worksheet row.</param>
        /// <param name="column">Worksheet column.</param>
        /// <returns>The corresponding A1 address.</returns>
        public static string Format(int row, int column)
        {
            string letters = string.Empty;
            // Excel columns start at A for 1, so subtract one for each letter.
            for (int value = column; value > 0; value = (value - 1) / 26)
                letters = (char)('A' + (value - 1) % 26) + letters;
            return letters + row.ToString(CultureInfo.InvariantCulture);
        }

        #endregion
    }
}
