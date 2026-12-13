using System;
using System.Collections.Generic;
using System.Linq;
using CatOnASkateboard.StudioColors.Editor;

namespace CatOnASkateboard.ExcelExchangeStudio.Editor
{
    /// <summary>Checks cell and field mappings before a preset is imported or exported.</summary>
    internal static class ExcelMappingRules
    {
        #region Methods
        #region Validation

        /// <summary>Checks the active preset, cell addresses, list groups, and required row keys.</summary>
        /// <param name="context">Tool draft and settings section open for exchange.</param>
        /// <param name="preset">Exchange preset selected for that draft.</param>
        /// <param name="fields">Fields available in that section.</param>
        /// <param name="export">True to check export mappings. False to check imports.</param>
        internal static void Validate(StudioPresetContext context, ExcelExchangePreset preset, List<ExcelField> fields, bool export)
        {
            if (context == null || !context.IsCurrent())
                throw new InvalidOperationException("Open this preset in its tool again.");
            if (preset == null || preset.Target != context.Source || preset.Scope != context.Scope)
                throw new InvalidOperationException("Choose an exchange preset linked to this exact preset and settings group.");
            if (string.IsNullOrWhiteSpace(preset.Worksheet))
                throw new InvalidOperationException("Choose a worksheet in Import.");
            // A list group needs a unique name and a collection in the current preset schema.
            HashSet<string> names = new HashSet<string>(StringComparer.Ordinal);
            foreach (ExcelCollectionGroup group in preset.Groups)
                if (group == null || string.IsNullOrWhiteSpace(group.Name) || !names.Add(group.Name)
                    || !fields.Any(field => field.Collection == group.Path))
                    throw new InvalidOperationException("A list is missing its preset fields. Choose the list in Layout and place its fields again.");
            HashSet<string> cells = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> destinations = new HashSet<string>(StringComparer.Ordinal);
            int count = 0;
            // Reject duplicate anchors and data targets for this direction.
            foreach (ExcelCellMapping mapping in preset.Mappings.Where(mapping => Enabled(mapping, export)))
            {
                count++;
                ExcelAddress.Parse(mapping.Cell);
                if (!cells.Add(mapping.Cell.ToUpperInvariant()))
                    throw new InvalidOperationException("Two fields use the same starting cell. Move one of them in Layout: " + preset.Worksheet + "!" + mapping.Cell);
                ExcelCollectionGroup group = mapping.Group.Length == 0 ? null : preset.Groups.FirstOrDefault(candidate => candidate.Name == mapping.Group);
                if (mapping.Group.Length > 0 && group == null)
                    throw new InvalidOperationException("Choose a list for this field in Layout: " + mapping.Group);
                if (mapping.Kind is not (ExcelMappingKind.Data or ExcelMappingKind.ParentKey))
                    continue;
                ExcelField field = fields.FirstOrDefault(candidate => candidate.Path == mapping.Path)
                    ?? throw new InvalidOperationException("Field no longer belongs to this preset: " + mapping.Path);
                if (mapping.Kind == ExcelMappingKind.Data && !destinations.Add(mapping.Path + ":" + string.Join(",", mapping.Indices)))
                    throw new InvalidOperationException("This field is placed more than once. Keep only the intended column: " + field.Label);
                if (group == null && ExcelPropertyPath.Collections(mapping.Path).Length != mapping.Indices.Length
                    || group != null && mapping.Kind == ExcelMappingKind.Data && field.Collection != group.Path)
                    throw new InvalidOperationException("In Layout, check Repeat For and the item positions for " + field.Label);
                if (mapping.Kind == ExcelMappingKind.ParentKey && (group == null
                    || !group.Path.StartsWith(field.Collection + ".", StringComparison.Ordinal)))
                    throw new InvalidOperationException("This parent field does not belong to the chosen list. Select the correct parent field in Layout.");
            }
            if (count == 0)
                throw new InvalidOperationException("Map at least one cell for this operation.");
            // Columns in a group must start on the same row and provide the keys the list needs.
            foreach (ExcelCollectionGroup group in preset.Groups)
            {
                ExcelCellMapping[] columns = Columns(preset, group, export);
                if (columns.Length == 0)
                    continue;
                if (!columns.Any(mapping => mapping.Kind == ExcelMappingKind.Data)
                    || columns.Any(mapping => ExcelAddress.Parse(mapping.Cell).Row != ExcelAddress.Parse(columns[0].Cell).Row))
                    throw new InvalidOperationException("All columns for a list must begin on the same row. Check their Cell settings in Layout: " + group.Name);
                if (group.GuideCell.Length > 0 && ExcelAddress.Parse(group.GuideCell).Row != ExcelAddress.Parse(columns[0].Cell).Row)
                    throw new InvalidOperationException("Row Guide must begin on the same row as the other columns: " + group.Name);
                if (group.Match == ExcelMatchMode.Key && !columns.Any(mapping => mapping.Kind == ExcelMappingKind.Data && mapping.Path == group.Path + "." + group.KeyPath))
                    throw new InvalidOperationException("Map the row key " + group.KeyPath + " for " + group.Name);
                string[] parents = ExcelPropertyPath.Collections(group.Path);
                for (int index = 0; index + 1 < parents.Length; index++)
                    if (!columns.Any(mapping => mapping.Kind == ExcelMappingKind.ParentKey
                        && fields.First(field => field.Path == mapping.Path).Collection == parents[index]))
                        throw new InvalidOperationException("Map a parent key for " + parents[index]);
            }
        }

        /// <summary>Checks whether this operation uses the mapping.</summary>
        /// <param name="mapping">Configured cell mapping.</param>
        /// <param name="export">True for export. False for import.</param>
        /// <returns>True when the direction matches and the operation supports the cell kind.</returns>
        internal static bool Enabled(ExcelCellMapping mapping, bool export)
        {
            return mapping != null && (mapping.Direction == ExcelDirection.Both
                || mapping.Direction == (export ? ExcelDirection.Export : ExcelDirection.Import))
                && (export || mapping.Kind is not (ExcelMappingKind.Literal or ExcelMappingKind.Formula));
        }

        /// <summary>Gets the columns that participate in this group's import or export.</summary>
        /// <param name="preset">Active exchange configuration.</param>
        /// <param name="group">List group whose columns are needed.</param>
        /// <param name="export">True for export. False for import.</param>
        /// <returns>Columns in mapping order.</returns>
        internal static ExcelCellMapping[] Columns(ExcelExchangePreset preset, ExcelCollectionGroup group, bool export)
        {
            return preset.Mappings.Where(mapping => Enabled(mapping, export) && mapping.Group == group.Name).ToArray();
        }

        #endregion
        #endregion
    }
}
