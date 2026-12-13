using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;

namespace CatOnASkateboard.ExcelExchangeStudio.Editor
{
    /// <summary>Provides field labels and list choices for the Excel mapping layout.</summary>
    internal static class ExcelLayoutSchema
    {
        #region Methods
        #region Labels

        /// <summary>Lists all lists available to map, including parent lists.</summary>
        /// <param name="fields">Fields in the current preset section.</param>
        /// <returns>Unique paths for the Repeat For control.</returns>
        internal static string[] Collections(List<ExcelField> fields)
        {
            return fields.SelectMany(field => ExcelPropertyPath.Collections(field.Path)).Distinct().ToArray();
        }

        /// <summary>Turns a field path into nested names for the layout.</summary>
        /// <param name="path">Field or collection path.</param>
        /// <returns>Field and parent names joined with slashes.</returns>
        internal static string Label(string path)
        {
            return string.Join(" / ", path.Replace("[]", string.Empty).Split('.').Select(ObjectNames.NicifyVariableName));
        }

        /// <summary>Shows the full list path in a single menu entry.</summary>
        /// <param name="path">Declared collection path.</param>
        /// <param name="fields">Preset fields with display names, if available.</param>
        /// <returns>List label with arrows between nested names.</returns>
        internal static string CollectionLabel(string path, List<ExcelField> fields = null)
        {
            return (fields?.FirstOrDefault(field => field.Collection == path)?.CollectionLabel ?? Label(path)).Replace(" / ", " → ");
        }

        /// <summary>Labels a grid cell with its mapping and role.</summary>
        /// <param name="mapping">Configured anchor.</param>
        /// <param name="fields">Optional declared display names.</param>
        /// <returns>Cell label showing the field or export value and how it is used.</returns>
        internal static string Caption(ExcelCellMapping mapping, List<ExcelField> fields = null)
        {
            return mapping.Kind switch
            {
                ExcelMappingKind.Literal => mapping.Text + "\nExport text",
                ExcelMappingKind.Formula => "=" + mapping.Text.TrimStart('=') + "\nExport formula",
                ExcelMappingKind.ParentKey => (fields?.FirstOrDefault(field => field.Path == mapping.Path)?.Label ?? Label(mapping.Path)) + "\nParent key ↓",
                _ => (mapping.Group.Length == 0 ? fields?.FirstOrDefault(field => field.Path == mapping.Path)?.Label ?? FieldLabel(mapping) : FieldLabel(mapping)) + "\n" + RepeatLabel(mapping)
            };
        }

        /// <summary>Shows just the field inside the repeated item for a grouped column.</summary>
        /// <param name="mapping">Current anchor declaration.</param>
        /// <returns>The field path relative to its repeated item.</returns>
        private static string FieldLabel(ExcelCellMapping mapping)
        {
            int start = mapping.Path.LastIndexOf("[].", StringComparison.Ordinal);
            return Label(mapping.Group.Length > 0 && start >= 0 ? mapping.Path.Substring(start + 3) : mapping.Path);
        }

        /// <summary>Labels a mapping as one cell or a repeated column.</summary>
        /// <param name="mapping">Configured anchor.</param>
        /// <returns>One-cell or repeated-column caption.</returns>
        private static string RepeatLabel(ExcelCellMapping mapping)
        {
            return mapping.Group.Length > 0 ? "Column ↓" : "Single cell";
        }

        #endregion
        #region Row Binding

        /// <summary>Finds or adds the list group shared by columns with the same starting row.</summary>
        /// <param name="preset">Working copy of the workbook layout.</param>
        /// <param name="path">Collection represented by each row.</param>
        /// <param name="cell">New column anchor.</param>
        /// <returns>The group that supplies the row settings for the column.</returns>
        internal static ExcelCollectionGroup Bind(ExcelExchangePreset preset, string path, string cell)
        {
            int row = ExcelAddress.Parse(cell).Row;
            foreach (ExcelCollectionGroup group in preset.Groups.Where(group => group.Path == path))
            {
                ExcelCellMapping anchor = preset.Mappings.FirstOrDefault(mapping => mapping.Group == group.Name);
                if (anchor == null || ExcelAddress.TryParse(anchor.Cell, out (int Row, int Column) position) && position.Row == row)
                    return group;
            }
            // Use the list name and starting row as the group's base name.
            string title = Label(path) + " · row " + row;
            string name = title;
            for (int suffix = 2; preset.Groups.Any(group => group.Name == name); suffix++)
                name = title + " (" + suffix + ")";
            ExcelCollectionGroup created = new ExcelCollectionGroup { Name = name, Path = path };
            preset.Groups = preset.Groups.Concat(new[] { created }).ToArray();
            return created;
        }

        /// <summary>Finds the preset list connected to the selected cell's group.</summary>
        /// <param name="preset">Current mappings.</param>
        /// <param name="mapping">Selected anchor.</param>
        /// <returns>The repeated collection or an empty single-cell destination.</returns>
        internal static string Collection(ExcelExchangePreset preset, ExcelCellMapping mapping)
        {
            return preset.Groups.FirstOrDefault(group => group.Name == mapping.Group)?.Path ?? string.Empty;
        }

        #endregion
        #endregion
    }
}
