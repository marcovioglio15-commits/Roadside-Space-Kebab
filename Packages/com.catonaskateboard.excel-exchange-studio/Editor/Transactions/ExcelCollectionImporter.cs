using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace CatOnASkateboard.ExcelExchangeStudio.Editor
{
    /// <summary>Matches spreadsheet rows to preset lists and applies the chosen import mode.</summary>
    internal static class ExcelCollectionImporter
    {
        #region Types

        /// <summary>Groups all input rows that update the same list instance.</summary>
        private sealed class Bucket
        {
            internal readonly int[] Parents;
            internal readonly List<int> Rows = new List<int>();

            #region Methods

            /// <summary>Starts a group for the list identified by the parent keys.</summary>
            /// <param name="parents">Outer collection element positions.</param>
            internal Bucket(int[] parents)
            {
                Parents = parents;
            }

            #endregion
        }

        #endregion
        #region Methods
        #region Grouping

        /// <summary>Finds which parent owns each row, then imports the rows into those lists.</summary>
        /// <param name="preview">Temporary preset copy and preview results.</param>
        /// <param name="group">List's row matching and import mode.</param>
        /// <param name="columns">Shared source columns.</param>
        /// <param name="sheets">Source workbook.</param>
        /// <param name="fields">Preset fields available in this section.</param>
        /// <param name="occupied">Worksheet addresses already read by the preview.</param>
        internal static void Apply(ExcelImportPreview preview, ExcelCollectionGroup group, ExcelCellMapping[] columns,
            Dictionary<string, ExcelSheet> sheets, List<ExcelField> fields, HashSet<string> occupied)
        {
            if (!sheets.TryGetValue(preview.Preset.Worksheet, out ExcelSheet sheet))
                throw new FormatException("Worksheet not found: " + preview.Preset.Worksheet);
            Dictionary<string, Bucket> buckets = new Dictionary<string, Bucket>(StringComparer.Ordinal);
            string[] collections = ExcelPropertyPath.Collections(group.Path);
            foreach (int row in ExcelRowRange.Read(group, columns, sheet))
            {
                List<int> parents = new List<int>();
                // Read one parent key at each level, starting with the outer list.
                for (int depth = 0; depth + 1 < collections.Length; depth++)
                {
                    ExcelCellMapping key = columns.First(mapping => mapping.Kind == ExcelMappingKind.ParentKey
                        && fields.First(field => field.Path == mapping.Path).Collection == collections[depth]);
                    ExcelField field = fields.First(candidate => candidate.Path == key.Path);
                    object incoming;
                    try
                    {
                        incoming = ExcelValueCodec.Read(sheet.Get(row, ExcelAddress.Parse(key.Cell).Column), field.Type,
                            key.Separator, preview.Preset.UseFormulaResults);
                    }
                    catch (Exception exception)
                    {
                        ExcelImportMessages.Cell(preview, key, sheet, field, row, "Row " + row, exception);
                        return;
                    }
                    IList candidates = (IList)ExcelPropertyPath.Get(preview.Proposal, collections[depth], parents.ToArray());
                    int found = -1;
                    // A parent key must match exactly one existing item.
                    for (int index = 0; index < candidates.Count; index++)
                    {
                        int[] indices = parents.Concat(new[] { index }).ToArray();
                        if (!Equals(ExcelPropertyPath.Get(preview.Proposal, key.Path, indices), incoming))
                            continue;
                        if (found >= 0)
                            throw ExcelImportMessages.Problem(preview, key, fields, row, "Row " + row, "More than one parent has this name.",
                                "Give these parent items different names in the preset tool, then refresh the preview.", sheet.Get(row, ExcelAddress.Parse(key.Cell).Column).Text);
                        found = index;
                    }
                    if (found < 0)
                        throw ExcelImportMessages.Problem(preview, key, fields, row, "Row " + row, "No parent item matches this value.",
                            "Use an existing parent's name in this cell. Check the parent field and column in Layout.", sheet.Get(row, ExcelAddress.Parse(key.Cell).Column).Text);
                    parents.Add(found);
                }
                string identity = string.Join(",", parents);
                if (!buckets.TryGetValue(identity, out Bucket bucket))
                    buckets.Add(identity, bucket = new Bucket(parents.ToArray()));
                bucket.Rows.Add(row);
            }
            if (buckets.Count == 0 && group.Policy == ExcelCollectionPolicy.ReplaceCollection)
            {
                // An empty import can clear a top-level list. Nested lists need a parent key.
                if (collections.Length == 1)
                    buckets.Add(string.Empty, new Bucket(Array.Empty<int>()));
                else
                    throw new FormatException("An empty worksheet cannot identify a parent. Import the parent collection to replace it. No collections were cleared.");
            }
            foreach (Bucket bucket in buckets.Values)
                ApplyBucket(preview, group, columns, sheets, sheet, fields, occupied, bucket);
        }

        #endregion
        #region Collections

        /// <summary>Chooses the item for each row and writes its mapped columns into the preview copy.</summary>
        /// <param name="preview">Temporary preset copy and preview results.</param>
        /// <param name="group">Import mode and row matching settings.</param>
        /// <param name="columns">Active mapped columns.</param>
        /// <param name="sheets">Workbook sheet lookup.</param>
        /// <param name="sheet">Current source sheet.</param>
        /// <param name="fields">Mapped field names and types.</param>
        /// <param name="occupied">Addresses already used by the preview.</param>
        /// <param name="bucket">Rows for the list being updated.</param>
        private static void ApplyBucket(ExcelImportPreview preview, ExcelCollectionGroup group, ExcelCellMapping[] columns,
            Dictionary<string, ExcelSheet> sheets, ExcelSheet sheet, List<ExcelField> fields, HashSet<string> occupied, Bucket bucket)
        {
            IList current = (IList)ExcelPropertyPath.Get(preview.Proposal, group.Path, bucket.Parents);
            List<object> previous = current == null ? new List<object>() : current.Cast<object>().ToList();
            Type collectionType = DeclaredType(preview.Proposal.GetType(), group.Path);
            Type elementType = ExcelPropertyPath.ElementType(collectionType);
            // Replace All starts with an empty list. Other modes keep existing items.
            List<object> elements = group.Policy == ExcelCollectionPolicy.ReplaceCollection ? new List<object>()
                : current == null ? new List<object>() : current.Cast<object>().ToList();
            int originalCount = current?.Count ?? 0;
            string scope = ExcelImportMessages.Item(group, columns, sheet, bucket.Rows.FirstOrDefault(), false);
            if (group.Match == ExcelMatchMode.Position && group.Policy == ExcelCollectionPolicy.UpdateExisting && originalCount != bucket.Rows.Count)
                throw ExcelImportMessages.Problem(preview, columns.First(mapping => mapping.Kind == ExcelMappingKind.Data), fields,
                    bucket.Rows.FirstOrDefault(), scope, "The file has " + bucket.Rows.Count + " items; this list currently has " + originalCount + ".",
                    "Choose Update and Add to keep existing items, or Replace All to rebuild the list, then refresh the preview.");
            ExcelCellMapping key = group.Match == ExcelMatchMode.Key ? columns.First(mapping => mapping.Path == group.Path + "." + group.KeyPath) : null;
            Type keyType = key == null ? null : fields.First(field => field.Path == key.Path).Type;
            Dictionary<string, int> existing = new Dictionary<string, int>(StringComparer.Ordinal);
            if (key != null)
                // Index existing items so every incoming key can be checked against the same starting list.
                for (int index = 0; index < previous.Count; index++)
                {
                    object value = ExcelPropertyPath.Get(previous[index], group.KeyPath);
                    string identity = ExcelValueCodec.Format(value, keyType);
                    if (!existing.TryAdd(identity, index) && group.Policy != ExcelCollectionPolicy.ReplaceCollection)
                        throw ExcelImportMessages.Problem(preview, key, fields, bucket.Rows.FirstOrDefault(), scope,
                            "More than one saved item is named '" + identity + "'.", "Rename one of them in the preset tool, or choose Replace All.", identity);
                }
            HashSet<string> incomingKeys = new HashSet<string>(StringComparer.Ordinal);
            List<int> destinations = new List<int>();
            List<int> originals = new List<int>();
            // Keep the old match for preview comparisons even when a row creates a new item.
            for (int position = 0; position < bucket.Rows.Count; position++)
            {
                int destination = position;
                int original = position < previous.Count ? position : -1;
                if (key != null)
                {
                    ExcelCell cell = sheet.Get(bucket.Rows[position], ExcelAddress.Parse(key.Cell).Column);
                    string identity;
                    try
                    {
                        identity = ExcelValueCodec.Format(ExcelValueCodec.Read(cell, keyType, key.Separator, preview.Preset.UseFormulaResults), keyType);
                    }
                    catch (Exception exception)
                    {
                        ExcelImportMessages.Cell(preview, key, sheet, fields.First(field => field.Path == key.Path), bucket.Rows[position], scope, exception);
                        return;
                    }
                    if (identity.Length == 0 || !incomingKeys.Add(identity))
                        throw ExcelImportMessages.Problem(preview, key, fields, bucket.Rows[position], scope,
                            identity.Length == 0 ? "This item's name is empty." : "The file lists '" + identity + "' more than once.",
                            "Give each item a different name. Correct this cell or remove the repeated row.", identity);
                    original = existing.TryGetValue(identity, out int matched) ? matched : -1;
                    destination = group.Policy == ExcelCollectionPolicy.ReplaceCollection ? elements.Count : original >= 0 ? original : elements.Count;
                }
                if (destination >= elements.Count)
                {
                    if (group.Policy == ExcelCollectionPolicy.UpdateExisting)
                        throw ExcelImportMessages.Problem(preview, key ?? columns.First(mapping => mapping.Kind == ExcelMappingKind.Data), fields,
                            bucket.Rows[position], scope, "This item is not in the current list.",
                            "Choose Update and Add to include new items, or Replace All to rebuild the list.", key != null ? sheet.Get(bucket.Rows[position], ExcelAddress.Parse(key.Cell).Column).Text : string.Empty);
                    elements.Add(Activator.CreateInstance(elementType));
                }
                destinations.Add(destination);
                originals.Add(original);
            }
            // Set the final list shape before the individual mappings write item fields.
            ExcelPropertyPath.Set(preview.Proposal, group.Path, ExcelPropertyPath.Collection(collectionType, elements), bucket.Parents);
            if (group.Policy == ExcelCollectionPolicy.ReplaceCollection || elements.Count != originalCount)
                preview.Rows.Add(new ExcelPreviewRow(preview.Preset.Worksheet, ExcelLayoutSchema.CollectionLabel(group.Path, fields), originalCount.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    elements.Count.ToString(System.Globalization.CultureInfo.InvariantCulture), group.Policy == ExcelCollectionPolicy.ReplaceCollection
                        ? "Replace this list. Other fields reset to their default values." : "Add new items. Their other fields start with default values.",
                    item: scope, kind: ExcelPreviewKind.Collection));
            for (int position = 0; position < bucket.Rows.Count; position++)
            {
                int[] indices = bucket.Parents.Concat(new[] { destinations[position] }).ToArray();
                object original = originals[position] >= 0 ? previous[originals[position]] : null;
                string item = ExcelImportMessages.Item(group, columns, sheet, bucket.Rows[position]);
                if (group.Policy == ExcelCollectionPolicy.ReplaceCollection && original != null)
                    AddDefaults(preview, group, columns, fields, original, elements[destinations[position]], bucket.Rows[position], item);
                foreach (ExcelCellMapping mapping in columns)
                {
                    string before = mapping.Kind == ExcelMappingKind.Data ? ExcelValueCodec.Format(
                        original == null ? null : ExcelPropertyPath.Get(original, mapping.Path.Substring(group.Path.Length + 1)),
                        fields.First(field => field.Path == mapping.Path).Type, mapping.Separator) : null;
                    ExcelImportService.ApplyCell(preview, mapping, sheets, fields, bucket.Rows[position], indices, occupied, before, item);
                }
            }
        }

        /// <summary>Shows unmapped fields that will change when Replace All creates fresh items.</summary>
        /// <param name="preview">Preview that receives the default resets.</param>
        /// <param name="group">Rebuilt collection.</param>
        /// <param name="columns">Explicitly mapped values.</param>
        /// <param name="fields">Fields available for this preset section.</param>
        /// <param name="before">Existing matched element.</param>
        /// <param name="after">Replacement item before spreadsheet values are written.</param>
        /// <param name="row">Source row identifying the replacement.</param>
        /// <param name="item">Affected item name.</param>
        private static void AddDefaults(ExcelImportPreview preview, ExcelCollectionGroup group, ExcelCellMapping[] columns,
            List<ExcelField> fields, object before, object after, int row, string item)
        {
            foreach (ExcelField field in fields.Where(field => field.Collection == group.Path
                && !columns.Any(mapping => mapping.Kind == ExcelMappingKind.Data && mapping.Path == field.Path)))
            {
                string relative = field.Path.Substring(group.Path.Length + 1);
                string original = ExcelValueCodec.Format(ExcelPropertyPath.Get(before, relative), field.Type);
                string replacement = ExcelValueCodec.Format(ExcelPropertyPath.Get(after, relative), field.Type);
                if (original != replacement)
                    preview.Rows.Add(new ExcelPreviewRow(preview.Preset.Worksheet + " · row " + row, field.Label, original, replacement,
                        "Reset to default.", item: item, kind: ExcelPreviewKind.Default));
            }
        }

        /// <summary>Finds the list type from field declarations even if the preset has no list yet.</summary>
        /// <param name="type">Type of the preset copy.</param>
        /// <param name="path">Mapped path of the list.</param>
        /// <returns>The declared array or list type.</returns>
        internal static Type DeclaredType(Type type, string path)
        {
            string[] segments = path.Split('.');
            for (int index = 0; index < segments.Length; index++)
            {
                bool repeated = segments[index].EndsWith("[]", StringComparison.Ordinal);
                type = ExcelPropertyPath.Field(type, repeated ? segments[index].Substring(0, segments[index].Length - 2) : segments[index]).FieldType;
                if (repeated && index + 1 < segments.Length)
                    type = ExcelPropertyPath.ElementType(type);
            }
            return type;
        }

        #endregion
        #endregion
    }
}
