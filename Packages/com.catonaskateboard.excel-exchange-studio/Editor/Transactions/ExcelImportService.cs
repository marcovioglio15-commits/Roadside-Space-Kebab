using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CatOnASkateboard.StudioColors.Editor;
using Object = UnityEngine.Object;

namespace CatOnASkateboard.ExcelExchangeStudio.Editor
{
    /// <summary>Reads a workbook into a temporary preset copy for preview.</summary>
    public static class ExcelImportService
    {
        #region Methods
        #region Preview

        /// <summary>Applies mapped cells and lists to a temporary copy and records changes and errors.</summary>
        /// <param name="context">Open tool session that supplies the current preset values.</param>
        /// <param name="preset">Layout linked to the active preset section.</param>
        /// <param name="path">Workbook override. Null uses the path saved in the layout.</param>
        /// <returns>Import preview to display and dispose when closed.</returns>
        public static ExcelImportPreview Preview(StudioPresetContext context, ExcelExchangePreset preset, string path = null)
        {
            if (context == null || !context.IsCurrent())
                throw new InvalidOperationException("Keep the selected preset open in its tool.");
            ExcelImportPreview preview = new ExcelImportPreview(context, preset, path ?? preset.WorkbookPath);
            try
            {
                List<ExcelField> fields = ExcelFieldCatalog.Build(preview.Before, context.Paths);
                ExcelMappingRules.Validate(context, preset, fields, false);
                ExcelWorkbook workbook = ExcelWorkbookReader.Read(preview.Path);
                HashSet<string> occupied = new HashSet<string>(StringComparer.Ordinal);
                // Read standalone mappings before list operations change item counts.
                foreach (ExcelCellMapping mapping in preset.Mappings.Where(mapping => ExcelMappingRules.Enabled(mapping, false) && mapping.Group.Length == 0))
                    ApplyCell(preview, mapping, workbook.Sheets, fields, ExcelAddress.Parse(mapping.Cell).Row, mapping.Indices, occupied);
                // Build parent lists before resolving repeated rows inside them.
                foreach (ExcelCollectionGroup group in preset.Groups.OrderBy(group => ExcelPropertyPath.Collections(group.Path).Length))
                {
                    ExcelCellMapping[] columns = ExcelMappingRules.Columns(preset, group, false);
                    if (columns.Length == 0)
                        continue;
                    try
                    {
                        ExcelCollectionImporter.Apply(preview, group, columns, workbook.Sheets, fields, occupied);
                    }
                    catch (ExcelImportProblem problem)
                    {
                        preview.Rows.Add(problem.Row);
                    }
                    catch (Exception exception)
                    {
                        preview.Rows.Add(new ExcelPreviewRow(preset.Worksheet + "!" + columns[0].Cell, ExcelLayoutSchema.CollectionLabel(group.Path, fields),
                            string.Empty, string.Empty, exception.Message, true, fix: "Check this list's columns and Import Mode, then refresh the preview.",
                            mapping: columns[0].Path, anchor: columns[0].Cell));
                    }
                }
                // Run preset validation only after all mapped cells were converted.
                if (!preview.Rows.Exists(row => row.Error))
                {
                    string warning = context.Validate?.Invoke(preview.Proposal) ?? Validate(preview.Proposal);
                    if (!string.IsNullOrEmpty(warning))
                        preview.Warnings.Add(ExcelImportMessages.Warning(warning) + " Check this item in the preset tool before Apply.");
                    StudioPresetActions.Review(context.Source, preview.Before, preview.Proposal, preview.Warnings);
                }
                if (ExcelImportPreview.Hash(preview.Path) != preview.WorkbookHash)
                    throw new InvalidOperationException("The workbook changed while reading. Run Preview again.");
            }
            catch (Exception exception)
            {
                preview.Rows.Add(new ExcelPreviewRow("Import settings", "File and layout", string.Empty, string.Empty, exception.Message, true,
                    fix: "Check the file, selected worksheet and Layout settings, then refresh the preview."));
            }
            return preview;
        }

        /// <summary>Converts one cell in the preview copy and records its value or error.</summary>
        /// <param name="preview">Isolated transaction.</param>
        /// <param name="mapping">Mapped property or parent key.</param>
        /// <param name="sheets">Available source sheets.</param>
        /// <param name="fields">Preset fields and types in the active section.</param>
        /// <param name="row">Actual row being read for this mapping.</param>
        /// <param name="indices">Resolved collection element positions.</param>
        /// <param name="occupied">Worksheet addresses already read by this preview.</param>
        /// <param name="original">Previous display value when import already rebuilt the list.</param>
        /// <param name="item">Parent and item names shown in the review.</param>
        internal static void ApplyCell(ExcelImportPreview preview, ExcelCellMapping mapping,
            Dictionary<string, ExcelSheet> sheets, List<ExcelField> fields, int row, int[] indices, HashSet<string> occupied, string original = null, string item = "Preset values")
        {
            string address = preview.Preset.Worksheet + "!" + ExcelAddress.Format(row, ExcelAddress.Parse(mapping.Cell).Column);
            try
            {
                // Check the address before reading or changing the preset copy.
                if (!occupied.Add(address))
                    throw new FormatException("Repeated mappings overlap at " + address);
                if (!sheets.TryGetValue(preview.Preset.Worksheet, out ExcelSheet sheet))
                    throw new FormatException("Worksheet not found: " + preview.Preset.Worksheet);
                if (sheet.IsMerged(row, ExcelAddress.Parse(mapping.Cell).Column))
                    throw new FormatException("Unmerge this mapped cell before importing.");
                ExcelCell cell = sheet.Get(row, ExcelAddress.Parse(mapping.Cell).Column);
                // Parent keys locate items. Only data mappings write values.
                if (mapping.Kind != ExcelMappingKind.Data || mapping.KeepEmpty && cell.Text.Length == 0 && cell.Formula.Length == 0)
                    return;
                ExcelField field = fields.First(candidate => candidate.Path == mapping.Path);
                object before = ExcelPropertyPath.Get(preview.Proposal, mapping.Path, indices);
                object after = ExcelValueCodec.Read(cell, field.Type, mapping.Separator, preview.Preset.UseFormulaResults);
                ExcelPropertyPath.Set(preview.Proposal, mapping.Path, after, indices);
                preview.Rows.Add(new ExcelPreviewRow(address, field.Label, original ?? ExcelValueCodec.Format(before, field.Type, mapping.Separator),
                    ExcelValueCodec.Format(after, field.Type, mapping.Separator), item: item));
            }
            catch (Exception exception)
            {
                sheets.TryGetValue(preview.Preset.Worksheet, out ExcelSheet sheet);
                ExcelImportMessages.Cell(preview, mapping, sheet, fields.FirstOrDefault(field => field.Path == mapping.Path), row, item, exception);
            }
        }

        /// <summary>Runs the preset's validation method when the source tool has no validator.</summary>
        /// <param name="proposal">Temporary preset copy containing imported values.</param>
        /// <returns>The preset warning, or empty when there is no warning or supported validator.</returns>
        private static string Validate(Object proposal)
        {
            MethodInfo method = proposal.GetType().GetMethod("TryValidate", new[] { typeof(string).MakeByRefType() });
            if (method == null)
                method = proposal.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public).FirstOrDefault(candidate =>
                    candidate.Name == "TryGetSettings" && candidate.ReturnType == typeof(bool)
                    && candidate.GetParameters().Length > 0 && candidate.GetParameters().All(parameter => parameter.IsOut)
                    && candidate.GetParameters().Last().ParameterType == typeof(string).MakeByRefType());
            if (method == null || method.ReturnType != typeof(bool))
                return string.Empty;
            // Settings readers can also validate a copy if they take only output parameters.
            object[] arguments = new object[method.GetParameters().Length];
            arguments[arguments.Length - 1] = string.Empty;
            return (bool)method.Invoke(proposal, arguments) ? string.Empty : (string)arguments[arguments.Length - 1];
        }

        #endregion
        #endregion
    }
}
