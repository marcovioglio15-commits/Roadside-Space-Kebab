using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace CatOnASkateboard.ExcelExchangeStudio.Editor
{
    /// <summary>Converts preset fields to and from workbook cells.</summary>
    public static class ExcelValueCodec
    {
        #region Methods
        #region Types

        /// <summary>Checks whether a single value can be mapped to one cell.</summary>
        /// <param name="type">Declared field or list element type.</param>
        /// <returns>True for types the cell reader and writer support.</returns>
        public static bool Supported(Type type)
        {
            return type.IsEnum || type.IsPrimitive && type != typeof(IntPtr) && type != typeof(UIntPtr)
                || type == typeof(string) || typeof(UnityEngine.Object).IsAssignableFrom(type)
                || type == typeof(Vector2) || type == typeof(Vector3) || type == typeof(Vector4)
                || type == typeof(Vector2Int) || type == typeof(Vector3Int) || type == typeof(Color)
                || type == typeof(Color32) || type == typeof(Quaternion) || type == typeof(LayerMask);
        }

        /// <summary>Builds a numeric cell or a text cell for the exported value.</summary>
        /// <param name="value">Typed field value.</param>
        /// <param name="type">Declared field type.</param>
        /// <param name="separator">List separator.</param>
        /// <returns>A typed workbook cell.</returns>
        public static ExcelCell Cell(object value, Type type, string separator = ";")
        {
            if (value is float single && !float.IsFinite(single) || value is double number && !double.IsFinite(number))
                throw new FormatException("Use a regular number. NaN and Infinity cannot be exported.");
            return new ExcelCell(Format(value, type, separator), type.IsPrimitive && type != typeof(char) && type != typeof(bool)
                || type == typeof(decimal) ? ExcelCellKind.Number : ExcelCellKind.Text);
        }

        #endregion
        #region Parsing

        /// <summary>Reads a cell as the requested field type, including a list stored in one cell.</summary>
        /// <param name="cell">Workbook value and optional formula.</param>
        /// <param name="type">Expected serialized type.</param>
        /// <param name="separator">List separator.</param>
        /// <param name="formulaResults">Whether the import accepts results saved by Excel.</param>
        /// <returns>The converted typed value.</returns>
        public static object Read(ExcelCell cell, Type type, string separator, bool formulaResults)
        {
            if (cell.Kind == ExcelCellKind.Error)
                throw new FormatException("Excel error: " + cell.Text);
            // Read only saved results. The importer does not calculate workbook formulas.
            if (cell.Formula.Length > 0 && (!formulaResults || cell.Kind == ExcelCellKind.Blank))
                throw new FormatException(formulaResults ? "Recalculate and save this formula in Excel first." : "Formula results are disabled for this import.");
            Type element = ExcelPropertyPath.ElementType(type);
            if (element != null)
            {
                List<object> values = new List<object>();
                foreach (string token in Split(cell.Text, separator))
                    values.Add(Parse(token, element));
                return ExcelPropertyPath.Collection(type, values);
            }
            return Parse(cell.Text, type);
        }

        /// <summary>Converts one cell value or list entry to the preset field type.</summary>
        /// <param name="text">Exact cell text or one decoded list item.</param>
        /// <param name="type">Declared scalar type.</param>
        /// <returns>The converted value.</returns>
        private static object Parse(string text, Type type)
        {
            // Keep string contents as written and resolve asset labels separately.
            if (type == typeof(string))
                return text;
            if (typeof(UnityEngine.Object).IsAssignableFrom(type))
                return ExcelReferenceCache.Read(text.Trim(), type);
            if (type == typeof(bool))
                return text.Trim().ToLowerInvariant() switch
                {
                    "true" or "1" => true,
                    "false" or "0" => false,
                    _ => throw new FormatException("Use TRUE or FALSE in this cell.")
                };
            if (type.IsEnum)
            {
                object value = Enum.Parse(type, text, false);
                if (!type.IsDefined(typeof(FlagsAttribute), false) && !Enum.IsDefined(type, value))
                    throw new FormatException("Unknown " + type.Name + ": " + text);
                return value;
            }
            // Use the workbook's invariant number format regardless of editor locale.
            if (type.IsPrimitive || type == typeof(decimal))
            {
                object value = Convert.ChangeType(text, type, CultureInfo.InvariantCulture);
                if (value is float single && !float.IsFinite(single) || value is double number && !double.IsFinite(number))
                    throw new FormatException("Use a regular number. NaN and Infinity are not supported.");
                return value;
            }
            if (type == typeof(LayerMask))
                return (LayerMask)int.Parse(text, CultureInfo.InvariantCulture);
            if ((type == typeof(Color) || type == typeof(Color32)) && text.StartsWith("#", StringComparison.Ordinal)
                && ColorUtility.TryParseHtmlString(text, out Color html))
                return type == typeof(Color32) ? (object)(Color32)html : html;
            string[] parts = text.Split('|');
            float[] components = Array.ConvertAll(parts, part => float.Parse(part, NumberStyles.Float, CultureInfo.InvariantCulture));
            if (Array.Exists(components, component => !float.IsFinite(component)))
                throw new FormatException("Use regular numbers separated by |, for example 1|2|3.");
            // Check component counts and parse integer components from the original text.
            return type.Name switch
            {
                nameof(Vector2) when components.Length == 2 => new Vector2(components[0], components[1]),
                nameof(Vector3) when components.Length == 3 => new Vector3(components[0], components[1], components[2]),
                nameof(Vector4) when components.Length == 4 => new Vector4(components[0], components[1], components[2], components[3]),
                nameof(Quaternion) when components.Length == 4 => new Quaternion(components[0], components[1], components[2], components[3]),
                nameof(Color) when components.Length == 4 => new Color(components[0], components[1], components[2], components[3]),
                nameof(Color32) when components.Length == 4 => new Color32(byte.Parse(parts[0], CultureInfo.InvariantCulture), byte.Parse(parts[1], CultureInfo.InvariantCulture),
                    byte.Parse(parts[2], CultureInfo.InvariantCulture), byte.Parse(parts[3], CultureInfo.InvariantCulture)),
                nameof(Vector2Int) when components.Length == 2 => new Vector2Int(int.Parse(parts[0], CultureInfo.InvariantCulture), int.Parse(parts[1], CultureInfo.InvariantCulture)),
                nameof(Vector3Int) when components.Length == 3 => new Vector3Int(int.Parse(parts[0], CultureInfo.InvariantCulture), int.Parse(parts[1], CultureInfo.InvariantCulture), int.Parse(parts[2], CultureInfo.InvariantCulture)),
                _ => throw new FormatException("Use " + type.Name + " components separated by |.")
            };
        }

        #endregion
        #region Formatting

        /// <summary>Formats values for workbook output and the import preview.</summary>
        /// <param name="value">Current typed value.</param>
        /// <param name="type">Declared type.</param>
        /// <param name="separator">List separator.</param>
        /// <returns>Cell text using invariant number formatting.</returns>
        public static string Format(object value, Type type, string separator = ";")
        {
            if (value == null)
                return string.Empty;
            Type element = ExcelPropertyPath.ElementType(type);
            if (element != null)
            {
                List<string> parts = new List<string>();
                foreach (object item in (IList)value)
                {
                    string text = Format(item, element, separator);
                    // Quote entries whose contents could be confused with list syntax.
                    parts.Add(text.Length == 0 || text.Contains(separator) || text.Contains('"') || text.Contains('\n')
                        ? "\"" + text.Replace("\"", "\"\"") + "\"" : text);
                }
                return string.Join(separator, parts);
            }
            return value switch
            {
                UnityEngine.Object asset => ExcelReferenceCache.Write(asset),
                bool boolean => boolean ? "TRUE" : "FALSE",
                Vector2 vector => Components(vector.x, vector.y),
                Vector3 vector => Components(vector.x, vector.y, vector.z),
                Vector4 vector => Components(vector.x, vector.y, vector.z, vector.w),
                Vector2Int vector => Components(vector.x, vector.y),
                Vector3Int vector => Components(vector.x, vector.y, vector.z),
                Quaternion rotation => Components(rotation.x, rotation.y, rotation.z, rotation.w),
                Color color => Components(color.r, color.g, color.b, color.a),
                Color32 color => Components(color.r, color.g, color.b, color.a),
                LayerMask mask => mask.value.ToString(CultureInfo.InvariantCulture),
                float number => number.ToString("R", CultureInfo.InvariantCulture),
                double number => number.ToString("R", CultureInfo.InvariantCulture),
                IFormattable formatted => formatted.ToString(null, CultureInfo.InvariantCulture),
                _ => value.ToString()
            };
        }

        /// <summary>Joins vector, color, or rotation components with a pipe.</summary>
        /// <param name="values">Ordered numeric components.</param>
        /// <returns>Invariant component text.</returns>
        private static string Components(params float[] values)
        {
            return string.Join("|", Array.ConvertAll(values, value => value.ToString("R", CultureInfo.InvariantCulture)));
        }

        /// <summary>Splits a list cell while keeping separators and quotes inside quoted entries.</summary>
        /// <param name="text">Whole cell content.</param>
        /// <param name="separator">Configured non-empty list delimiter.</param>
        /// <returns>Decoded list items, or no items for an empty cell.</returns>
        private static List<string> Split(string text, string separator)
        {
            if (string.IsNullOrEmpty(separator))
                throw new FormatException("Choose a non-empty list separator.");
            List<string> result = new List<string>();
            if (text.Length == 0)
                return result;
            StringBuilder item = new StringBuilder();
            bool quoted = false;
            // A doubled quote inside a quoted entry represents one literal quote.
            for (int index = 0; index < text.Length; index++)
                if (text[index] == '"')
                {
                    if (quoted && index + 1 < text.Length && text[index + 1] == '"')
                    {
                        item.Append('"');
                        index++;
                    }
                    else
                        quoted = !quoted;
                }
                else if (!quoted && index + separator.Length <= text.Length
                    && string.CompareOrdinal(text, index, separator, 0, separator.Length) == 0)
                {
                    result.Add(item.ToString());
                    item.Clear();
                    index += separator.Length - 1;
                }
                else
                    item.Append(text[index]);
            if (quoted)
                throw new FormatException("Close the quoted list value.");
            result.Add(item.ToString());
            return result;
        }

        #endregion
        #endregion
    }
}
