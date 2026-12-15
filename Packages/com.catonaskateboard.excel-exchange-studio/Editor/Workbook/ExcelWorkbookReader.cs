using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml.Linq;

namespace CatOnASkateboard.ExcelExchangeStudio.Editor
{
    /// <summary>Reads XLSX sheets, cells, and table ranges for import and templates.</summary>
    public static class ExcelWorkbookReader
    {
        #region Methods
        #region Reading

        /// <summary>Reads workbook tab names for the sheet picker.</summary>
        /// <param name="path">Existing XLSX workbook.</param>
        /// <returns>Worksheet names in workbook order.</returns>
        public static string[] Worksheets(string path)
        {
            if (!string.Equals(Path.GetExtension(path), ".xlsx", StringComparison.OrdinalIgnoreCase))
                throw new FormatException("Choose an .xlsx workbook.");
            using ZipArchive archive = ZipFile.OpenRead(path);
            return ExcelOpenXml.Sheets(archive).Keys.ToArray();
        }

        /// <summary>Loads stored cells, merged ranges, and table bounds from an XLSX file.</summary>
        /// <param name="path">Existing XLSX file.</param>
        /// <returns>Workbook data used for preview, import, or export.</returns>
        public static ExcelWorkbook Read(string path)
        {
            if (!string.Equals(Path.GetExtension(path), ".xlsx", StringComparison.OrdinalIgnoreCase))
                throw new FormatException("Choose an .xlsx workbook.");
            using FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            using ZipArchive archive = new ZipArchive(stream, ZipArchiveMode.Read);
            // Shared strings are optional. Some workbooks keep text directly in the cells.
            string[] strings = archive.GetEntry("xl/sharedStrings.xml") == null ? Array.Empty<string>()
                : ExcelOpenXml.Read(archive, "xl/sharedStrings.xml").Root.Elements(ExcelOpenXml.Main + "si")
                    .Select(item => string.Concat(item.Descendants(ExcelOpenXml.Main + "t").Select(text => text.Value))).ToArray();
            ExcelWorkbook workbook = new ExcelWorkbook();
            // Read bounds from stored cell addresses instead of the sheet's dimension record.
            foreach (KeyValuePair<string, string> entry in ExcelOpenXml.Sheets(archive))
            {
                ExcelSheet sheet = workbook.Sheet(entry.Key);
                XDocument data = ExcelOpenXml.Read(archive, entry.Value);
                foreach (XElement cell in data.Descendants(ExcelOpenXml.Main + "sheetData").Elements(ExcelOpenXml.Main + "row").Elements(ExcelOpenXml.Main + "c"))
                {
                    (int Row, int Column) position = ExcelAddress.Parse((string)cell.Attribute("r"));
                    sheet.Set(position.Row, position.Column, Value(cell, strings));
                }
                sheet.MergedRanges.AddRange(data.Descendants(ExcelOpenXml.Main + "mergeCell").Select(merge => (string)merge.Attribute("ref")));
                ReadTables(archive, entry.Value, sheet);
            }
            return workbook;
        }

        /// <summary>Reads a cell's type, text or saved result, formula, and style.</summary>
        /// <param name="cell">Stored cell element.</param>
        /// <param name="strings">Workbook shared string table.</param>
        /// <returns>Cell data for import checks and template output.</returns>
        private static ExcelCell Value(XElement cell, string[] strings)
        {
            string text = cell.Element(ExcelOpenXml.Main + "v")?.Value ?? string.Empty;
            XElement formulaNode = cell.Element(ExcelOpenXml.Main + "f");
            // A shared formula can have no text here but still counts as a formula.
            string formula = formulaNode == null ? string.Empty : formulaNode.Value.Length > 0 ? formulaNode.Value : "(shared formula)";
            string style = (string)cell.Attribute("s") ?? string.Empty;
            switch ((string)cell.Attribute("t"))
            {
                case "s":
                    return new ExcelCell(strings[int.Parse(text, System.Globalization.CultureInfo.InvariantCulture)], ExcelCellKind.Text, formula, style);
                case "inlineStr":
                    return new ExcelCell(string.Concat(cell.Descendants(ExcelOpenXml.Main + "t").Select(part => part.Value)), ExcelCellKind.Text, formula, style);
                case "b":
                    if (text is not ("0" or "1"))
                        throw new FormatException("Invalid Excel boolean at " + (string)cell.Attribute("r"));
                    return new ExcelCell(text == "1" ? "true" : "false", ExcelCellKind.Boolean, formula, style);
                case "e":
                    return new ExcelCell(text, ExcelCellKind.Error, formula, style);
                case "str":
                    return new ExcelCell(text, ExcelCellKind.Text, formula, style);
                default:
                    return new ExcelCell(text, text.Length == 0 ? ExcelCellKind.Blank : ExcelCellKind.Number, formula, style);
            }
        }

        /// <summary>Reads each table's range and totals rows for the import bounds.</summary>
        /// <param name="archive">Workbook package.</param>
        /// <param name="sheetPath">Worksheet part.</param>
        /// <param name="sheet">Worksheet data that owns the tables.</param>
        private static void ReadTables(ZipArchive archive, string sheetPath, ExcelSheet sheet)
        {
            foreach (KeyValuePair<string, string> entry in ExcelOpenXml.TableParts(archive, sheetPath))
            {
                XElement table = ExcelOpenXml.Read(archive, entry.Value).Root;
                sheet.Tables.Add(entry.Key, (string)table.Attribute("ref"));
                sheet.TableTotals.Add(entry.Key, (int?)table.Attribute("totalsRowCount") ?? 0);
            }
        }

        #endregion
        #endregion
    }
}
