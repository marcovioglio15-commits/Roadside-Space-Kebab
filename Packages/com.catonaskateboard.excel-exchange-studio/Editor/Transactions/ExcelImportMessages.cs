using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CatOnASkateboard.ExcelExchangeStudio.Editor
{
    /// <summary>Names imported items and points to cells or mappings that need fixing.</summary>
    internal static class ExcelImportMessages
    {
        #region Methods
        #region Item Names

        /// <summary>Builds a preview label from the parent keys and the item's name or row.</summary>
        /// <param name="group">Collection receiving the row.</param>
        /// <param name="columns">Mapped columns.</param>
        /// <param name="sheet">Source worksheet.</param>
        /// <param name="row">Source row.</param>
        /// <param name="includeItem">Whether to include the item after its parent names.</param>
        /// <returns>The label shown for the item or group in the preview.</returns>
        internal static string Item(ExcelCollectionGroup group, ExcelCellMapping[] columns, ExcelSheet sheet, int row, bool includeItem = true)
        {
            // Put outer parent names first to distinguish matching item names in different lists.
            List<string> parts = columns.Where(mapping => mapping.Kind == ExcelMappingKind.ParentKey)
                .OrderBy(mapping => ExcelPropertyPath.Collections(mapping.Path).Length)
                .Select(mapping => sheet.Get(row, ExcelAddress.Parse(mapping.Cell).Column).Text).Where(value => value.Length > 0).ToList();
            if (includeItem)
            {
                ExcelCellMapping name = columns.FirstOrDefault(mapping => mapping.Path == group.Path + "." + group.KeyPath)
                    ?? columns.FirstOrDefault(mapping => mapping.Path == group.Path + ".Name");
                string label = name != null ? sheet.Get(row, ExcelAddress.Parse(name.Cell).Column).Text : string.Empty;
                parts.Add(label.Length > 0 ? label : "Row " + row);
            }
            return parts.Count > 0 ? string.Join(" / ", parts) : "All items";
        }

        #endregion
        #region Corrections

        /// <summary>Builds a row error for a missing parent, duplicate key, or matching problem.</summary>
        /// <param name="preview">Import preview that owns the mapping.</param>
        /// <param name="mapping">Affected input column.</param>
        /// <param name="fields">Field definitions with the labels shown in Layout.</param>
        /// <param name="row">Source row.</param>
        /// <param name="item">Affected item.</param>
        /// <param name="message">Problem description.</param>
        /// <param name="fix">Required correction.</param>
        /// <param name="value">Value read from the sheet.</param>
        /// <returns>An error that points to the source cell and mapping.</returns>
        internal static ExcelImportProblem Problem(ExcelImportPreview preview, ExcelCellMapping mapping, List<ExcelField> fields,
            int row, string item, string message, string fix, string value = "")
        {
            return new ExcelImportProblem(new ExcelPreviewRow(preview.Preset.Worksheet + "!" + ExcelAddress.Format(row, ExcelAddress.Parse(mapping.Cell).Column),
                fields.FirstOrDefault(field => field.Path == mapping.Path)?.Label ?? mapping.Path, string.Empty, value, message, true, item,
                fix: fix, mapping: mapping.Path, anchor: mapping.Cell));
        }

        /// <summary>Adds a preview error for a cell the tool could not import.</summary>
        /// <param name="preview">Review receiving the error.</param>
        /// <param name="mapping">Affected column.</param>
        /// <param name="sheet">Available source worksheet.</param>
        /// <param name="field">Preset field that should receive the value.</param>
        /// <param name="row">Failed source row.</param>
        /// <param name="item">Parent and item names.</param>
        /// <param name="exception">Original conversion failure.</param>
        internal static void Cell(ExcelImportPreview preview, ExcelCellMapping mapping, ExcelSheet sheet, ExcelField field,
            int row, string item, Exception exception)
        {
            // Use the heading above the starting cell to help identify the column.
            int column = ExcelAddress.Parse(mapping.Cell).Column;
            string value = sheet?.Get(row, column).Text ?? string.Empty;
            string heading = sheet?.Get(Math.Max(1, ExcelAddress.Parse(mapping.Cell).Row - 1), column).Text ?? string.Empty;
            string expected = field != null ? Expected(field.Type, mapping.Separator) : "a value for the selected field";
            string fix = "Expected " + expected + ". ";
            if (heading.Length > 0)
                fix += "The Excel column is titled '" + heading + "'. ";
            string suggestion = Suggest(preview.Preset, mapping, sheet);
            fix += suggestion.Length > 0 ? "In Edit Mapping, set Cell to " + suggestion + ". Otherwise, correct the values in this Excel column."
                : "Correct the cell, or use Edit Mapping and set Cell to the right column's starting cell.";
            preview.Rows.Add(new ExcelPreviewRow(preview.Preset.Worksheet + "!" + ExcelAddress.Format(row, column),
                field?.Label ?? mapping.Path, string.Empty, value, Friendly(exception, field?.Type), true, item,
                fix: fix, mapping: mapping.Path, anchor: mapping.Cell));
        }

        /// <summary>Suggests a new starting cell if the expected heading moved to another column.</summary>
        /// <param name="preset">Current column mappings.</param>
        /// <param name="mapping">Failing field.</param>
        /// <param name="sheet">Source cells.</param>
        /// <returns>A different starting cell when one heading matches. Empty otherwise.</returns>
        private static string Suggest(ExcelExchangePreset preset, ExcelCellMapping mapping, ExcelSheet sheet)
        {
            if (sheet == null)
                return string.Empty;
            (int Row, int Column) anchor = ExcelAddress.Parse(mapping.Cell);
            ExcelCellMapping heading = preset.Mappings.FirstOrDefault(candidate => candidate.Kind == ExcelMappingKind.Literal
                && ExcelAddress.Parse(candidate.Cell).Column == anchor.Column && ExcelAddress.Parse(candidate.Cell).Row == anchor.Row - 1);
            if (heading == null || heading.Text.Length == 0)
                return string.Empty;
            string expected = Normalize(heading.Text);
            int[] columns = sheet.Cells.Where(cell => cell.Key.Row == anchor.Row - 1 && HeaderMatches(Normalize(cell.Value.Text), expected))
                .Select(cell => cell.Key.Column).ToArray();
            return columns.Length == 1 && columns[0] != anchor.Column ? ExcelAddress.Format(anchor.Row, columns[0]) : string.Empty;
        }

        /// <summary>Compares headings that may differ by a final s.</summary>
        /// <param name="actual">Normalized Excel heading.</param>
        /// <param name="expected">Normalized configured heading.</param>
        /// <returns>True for an exact or singular/plural match.</returns>
        private static bool HeaderMatches(string actual, string expected)
        {
            return actual == expected || actual == expected + "s" || actual + "s" == expected;
        }

        /// <summary>Prepares a heading for comparison by keeping only letters and numbers.</summary>
        /// <param name="text">Header text.</param>
        /// <returns>Comparable heading letters and digits.</returns>
        private static string Normalize(string text)
        {
            return new string(text.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
        }

        /// <summary>Describes what the user can enter for the mapped field type.</summary>
        /// <param name="type">Expected value or list type.</param>
        /// <param name="separator">List delimiter.</param>
        /// <returns>Accepted values or an example for the preview.</returns>
        internal static string Expected(Type type, string separator = ";")
        {
            // Lists of values share one cell and need a separator in their example.
            Type element = ExcelPropertyPath.ElementType(type);
            if (element != null)
                return typeof(UnityEngine.Object).IsAssignableFrom(element) ? "project item names separated by '" + separator + "'" : "values separated by '" + separator + "'";
            if (typeof(UnityEngine.Object).IsAssignableFrom(type))
                return "the name of an existing project item";
            if (type.IsEnum)
                return "one of: " + string.Join(", ", Enum.GetNames(type));
            return type.Name switch
            {
                "Boolean" => "TRUE or FALSE",
                "String" => "text",
                "Char" => "one character",
                "Vector2" or "Vector2Int" => "two numbers separated by |, for example 1|2",
                "Vector3" or "Vector3Int" => "three numbers separated by |, for example 1|2|3",
                "Vector4" or "Quaternion" => "four numbers separated by |",
                "Color" or "Color32" => "a color such as #FFFFFF or four numbers separated by |",
                _ => "a number, for example 0.2"
            };
        }

        /// <summary>Rewords common conversion errors for the import preview.</summary>
        /// <param name="exception">Failed conversion.</param>
        /// <param name="type">Optional expected field type.</param>
        /// <returns>Error text to show beside the failed cell.</returns>
        private static string Friendly(Exception exception, Type type)
        {
            // Use specific guidance for number and choice fields.
            if (exception is OverflowException)
                return "This number is too large for the selected field.";
            if (type?.IsEnum ?? false)
                return "This value is not one of the available choices.";
            if (type != null && type.IsPrimitive && type != typeof(bool) && type != typeof(char) && exception is FormatException
                && exception.Message.IndexOf("format", StringComparison.OrdinalIgnoreCase) >= 0)
                return "This value is not a valid number.";
            return exception.Message.Replace("Use TRUE or FALSE in this cell.", "This field needs TRUE or FALSE.")
                .Replace("Input string was not in a correct format.", "This value has the wrong format.");
        }

        /// <summary>Uses the Excel Exchange field names in warnings from the source preset.</summary>
        /// <param name="warning">Original preset warning.</param>
        /// <returns>Warning text to show in the preview.</returns>
        internal static string Warning(string warning)
        {
            return warning.Replace("additive or subtractive flags", "required or excluded flags")
                .Replace("declared defaults", "default values").Replace("authored", "saved");
        }

        #endregion
        #endregion
    }
}
