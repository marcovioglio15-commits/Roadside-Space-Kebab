using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ExcelExchangeStudio.Editor
{
    /// <summary>Edits spreadsheet layouts and runs import previews and exports for Studio presets.</summary>
    public sealed class ExcelExchangeWindow : EditorWindow
    {
        #region Fields

        [Header("Mapping Session")]
        [Tooltip("Draft for unsaved layout and workbook settings.")]
        [SerializeField]
        private StudioAssetSession session = new StudioAssetSession();
        [Tooltip("Page to reopen when the window restores its state.")]
        [SerializeField]
        private int page;
        private StudioPresetContext context;
        private ExcelExchangePreset[] compatible = Array.Empty<ExcelExchangePreset>();
        private string[] compatibleNames = Array.Empty<string>();
        private List<ExcelField> fields = new List<ExcelField>();
        private readonly ExcelLayoutView layout = new ExcelLayoutView();
        private readonly ExcelPreviewView review = new ExcelPreviewView();
        private Action<ExcelPreviewRow> editMapping;
        private ExcelImportPreview preview;
        private string status = string.Empty;
        private string configurationStamp = string.Empty;
        private string worksheetPath;
        private string[] worksheetNames = Array.Empty<string>();
        private static readonly GUIContent[] pages =
        {
            new GUIContent("Layout", "Choose fields and spreadsheet cells."),
            new GUIContent("Import", "Select a workbook and preview incoming values."),
            new GUIContent("Export", "Choose a template and export current values."),
            new GUIContent("Import Review", "Check changes and fix any import errors.")
        };

        #endregion
        #region Properties

        /// <summary>Layout copy being edited before Apply.</summary>
        private ExcelExchangePreset Configuration => session.Draft as ExcelExchangePreset;
        /// <summary>Whether the source tool still has this preset section open.</summary>
        private bool Connected => context != null && context.IsCurrent();

        #endregion
        #region Methods
        #region Lifetime

        /// <summary>Opens Excel Exchange for the preset section whose button was clicked.</summary>
        /// <param name="context">Source tool session that provides and accepts preset values.</param>
        /// <param name="export">Whether the Export page should open first.</param>
        public static void Open(StudioPresetContext context, bool export)
        {
            ExcelExchangeWindow window = GetWindow<ExcelExchangeWindow>("Excel Exchange");
            bool firstOpen = window.context == null;
            // Keep unsaved layout changes with their original preset section.
            if (window.session.HasChanges && window.Configuration != null
                && (window.Configuration.Target != context.Source || window.Configuration.Scope != context.Scope))
            {
                window.status = "Save or discard the current mapping before opening another preset.";
                window.Focus();
                return;
            }
            window.context = context;
            window.page = export ? 2 : 1;
            window.minSize = new Vector2(980f, 570f);
            window.ClearPreview();
            // Build the field picker from the tool's current preset copy.
            using (Snapshot snapshot = new Snapshot(context.Capture()))
                window.fields = ExcelFieldCatalog.Build(snapshot.Value, context.Paths);
            window.RefreshLibrary();
            if (window.session.Source is not ExcelExchangePreset current || current.Target != context.Source || current.Scope != context.Scope)
            {
                ExcelExchangePreset last = ExcelPresetLibrary.Last(context);
                window.Select(last != null && window.compatible.Contains(last) ? last : window.compatible.FirstOrDefault());
            }
            else
            {
                if (firstOpen)
                    window.layout.Select(window.Configuration);
                window.RefreshConfiguration();
            }
            window.Show();
            if (firstOpen)
            {
                Rect main = EditorGUIUtility.GetMainWindowPosition();
                window.position = new Rect(main.x + 40f, main.y + 60f,
                    Mathf.Max(980f, Mathf.Min(1440f, main.width - 80f)), Mathf.Max(570f, Mathf.Min(820f, main.height - 100f)));
            }
            window.Focus();
        }

        /// <summary>Restores unsaved mapping edits and starts watching for project changes and Undo.</summary>
        private void OnEnable()
        {
            layout.Changed = MappingChanged;
            editMapping = EditMapping;
            session.Restore();
            Undo.undoRedoPerformed += OnUndo;
            EditorApplication.projectChanged += RefreshLibrary;
        }

        /// <summary>Keeps the layout draft and releases the import preview when the window is disabled.</summary>
        private void OnDisable()
        {
            session.Retain();
            Undo.undoRedoPerformed -= OnUndo;
            EditorApplication.projectChanged -= RefreshLibrary;
            ClearPreview();
        }

        /// <summary>Releases the temporary layout copy when the window closes.</summary>
        private void OnDestroy()
        {
            session.Release();
        }

        /// <summary>Refreshes the layout and closes stale previews after Undo or Redo.</summary>
        private void OnUndo()
        {
            session.Retain();
            RefreshConfiguration();
            Repaint();
        }

        /// <summary>Refreshes sheet names on the next draw in case the workbook changed outside Unity.</summary>
        private void OnFocus()
        {
            worksheetPath = null;
        }

        #endregion
        #region Drawing

        /// <summary>Shows the source preset, layout picker, and active tab.</summary>
        private void OnGUI()
        {
            if (!Connected)
            {
                EditorGUILayout.LabelField("Open Import from Excel or Export to Excel from the preset tool.", EditorStyles.wordWrappedLabel);
                if (session.HasChanges)
                    EditorGUILayout.LabelField("Your pending mapping changes are available.", EditorStyles.wordWrappedMiniLabel);
                return;
            }
            using (new EditorGUI.DisabledScope(true))
                StudioFieldGUI.ObjectField(new GUIContent("Preset", "Preset whose values this window imports or exports."), context.Source, typeof(ScriptableObject), false);
            DrawSelection();
            if (Configuration == null)
            {
                EditorGUILayout.LabelField("Create a mapping for this preset to choose fields and spreadsheet cells.", EditorStyles.wordWrappedLabel);
                DrawStatus();
                return;
            }
            using EditorGUI.DisabledScope locked = new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode);
            // Capture the layout before GUI events that can change it.
            if (Event.current.type is EventType.MouseDown or EventType.KeyDown or EventType.ExecuteCommand)
                Undo.RecordObject(Configuration, "Edit Excel Mapping");
            page = GUILayout.Toolbar(page, pages);
            EditorGUI.BeginChangeCheck();
            switch (page)
            {
                case 0:
                    layout.Draw(Configuration, fields, ref status);
                    break;
                case 1:
                    DrawImport();
                    break;
                case 2:
                    DrawExport();
                    break;
                case 3:
                    DrawPreview();
                    break;
            }
            if (EditorGUI.EndChangeCheck())
            {
                MappingChanged();
            }
            DrawStatus();
            DrawFooter();
            hasUnsavedChanges = session.HasChanges;
            saveChangesMessage = "Save or discard the pending Excel mapping changes.";
        }

        /// <summary>Offers layouts for the current preset section and lets the user create or copy one.</summary>
        private void DrawSelection()
        {
            using EditorGUILayout.HorizontalScope row = new EditorGUILayout.HorizontalScope();
            using (new EditorGUI.DisabledScope(session.HasChanges))
            {
                int current = Array.IndexOf(compatible, session.Source as ExcelExchangePreset);
                int selected = StudioFieldGUI.Popup(new GUIContent("Mapping", "Layout saved for this preset and settings section."), current, compatibleNames);
                if (selected != current && selected >= 0)
                    Select(compatible[selected]);
                if (StudioButton.Draw(new GUIContent("New", "Create an empty mapping linked to this preset.")))
                    Create(false);
                using (new EditorGUI.DisabledScope(session.Source == null))
                    if (StudioButton.Draw(new GUIContent("Duplicate", "Create a new layout from the selected one.")))
                        Create(true);
            }
        }

        /// <summary>Shows Apply and Discard for layout edits.</summary>
        private void DrawFooter()
        {
            using EditorGUI.DisabledScope clean = new EditorGUI.DisabledScope(!session.HasChanges);
            using StudioButton.RowScope row = new StudioButton.RowScope();
            if (StudioButton.Footer(new GUIContent("Apply", "Save this mapping configuration.")))
                SaveChanges();
            if (StudioButton.Footer(new GUIContent("Discard", "Reload the saved cell mappings.")))
                DiscardChanges();
        }

        /// <summary>Shows the workbook, sheet, and list settings before Preview Import.</summary>
        private void DrawImport()
        {
            bool changed = PathField("Workbook", "Spreadsheet to read on import.", false);
            DrawWorksheet(changed);
            Configuration.UseFormulaResults = StudioFieldGUI.Toggle(new GUIContent("Formula Results", "Read formula results saved by Excel. Recalculate and save the file first."), Configuration.UseFormulaResults);
            DrawSummary(true);
            GUILayout.FlexibleSpace();
            if (StudioButton.Draw(new GUIContent("Preview Import", "Read the workbook and show proposed changes."), expandWidth: true, minimumHeight: 30f))
                PreviewImport();
        }

        /// <summary>Shows the template and column width settings before Export.</summary>
        private void DrawExport()
        {
            PathField("Template", "Optional starting workbook. Export keeps unmapped cells.", true);
            Configuration.ColumnWidthRatio = StudioFieldGUI.FloatField(new GUIContent("Column Width Limit", "Cap column width at this multiple of the shortest non-empty text."),
                Configuration.ColumnWidthRatio, 1f, 20f);
            DrawSummary(false);
            GUILayout.FlexibleSpace();
            if (StudioButton.Draw(new GUIContent("Export…", "Choose where to save the workbook using the current preset values."), expandWidth: true, minimumHeight: 30f))
                Export();
        }

        /// <summary>Shows the import preview and enables Import when there are no blocking errors.</summary>
        private void DrawPreview()
        {
            if (preview == null)
            {
                EditorGUILayout.LabelField("Choose Preview Import to see the changes.", EditorStyles.wordWrappedLabel);
                GUILayout.FlexibleSpace();
                return;
            }
            review.Draw(preview, editMapping);
            using StudioButton.RowScope row = new StudioButton.RowScope();
            if (StudioButton.Draw(new GUIContent("Refresh Preview", "Read the workbook again using the current layout."), expandWidth: true))
                PreviewImport();
            using (new EditorGUI.DisabledScope(preview == null || !preview.CanImport))
                if (StudioButton.Draw(new GUIContent("Import", "Copy these changes to the preset tool. Use Apply there to save them."), expandWidth: true))
                    Import();
        }

        /// <summary>Lists mapped groups and lets the Import tab choose how each list updates.</summary>
        /// <param name="import">Whether collection import policies can be edited here.</param>
        private void DrawSummary(bool import)
        {
            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField(Configuration.Mappings.Length + " cell mappings", EditorStyles.boldLabel);
            foreach (ExcelCollectionGroup group in Configuration.Groups)
            {
                ExcelLayoutSections.Horizontal();
                EditorGUILayout.LabelField(new GUIContent(ExcelLayoutSchema.CollectionLabel(group.Path, fields), group.Path), EditorStyles.boldLabel);
                if (import)
                    group.Policy = ExcelCollectionControls.Draw(group.Policy);
            }
            if (Configuration.Mappings.Length == 0)
                EditorGUILayout.LabelField("In Layout, pick a field and left-click its first cell.", EditorStyles.wordWrappedMiniLabel);
        }

        /// <summary>Draws a path field and file picker for the source workbook or export template.</summary>
        /// <param name="label">Visible path caption.</param>
        /// <param name="tooltip">Purpose of this path.</param>
        /// <param name="template">Whether to edit the optional export template.</param>
        /// <returns>True when the path changes.</returns>
        private bool PathField(string label, string tooltip, bool template)
        {
            using EditorGUILayout.HorizontalScope row = new EditorGUILayout.HorizontalScope();
            string current = template ? Configuration.TemplatePath : Configuration.WorkbookPath;
            string value = StudioFieldGUI.TextField(new GUIContent(label, tooltip), current);
            if (StudioButton.Draw(new GUIContent("Browse…", "Choose an existing .xlsx workbook.")))
            {
                string selected = EditorUtility.OpenFilePanel(label, current.Length > 0 ? Path.GetDirectoryName(Path.GetFullPath(current)) : Application.dataPath, "xlsx");
                if (selected.Length > 0)
                {
                    value = selected;
                    if (!template)
                        worksheetPath = null;
                }
            }
            if (template)
                Configuration.TemplatePath = value;
            else
                Configuration.WorkbookPath = value;
            if (value != current)
                GUI.changed = true;
            return value != current;
        }

        /// <summary>Shows worksheet tabs from the import file and picks the first tab when a new file has no match.</summary>
        /// <param name="pathChanged">Whether the workbook path just changed.</param>
        private void DrawWorksheet(bool pathChanged)
        {
            if (worksheetPath != Configuration.WorkbookPath || pathChanged)
            {
                // Cache sheet names until the workbook changes or the window regains focus.
                worksheetPath = Configuration.WorkbookPath;
                worksheetNames = Array.Empty<string>();
                try
                {
                    if (File.Exists(worksheetPath))
                        worksheetNames = ExcelWorkbookReader.Worksheets(worksheetPath);
                    if (pathChanged && worksheetNames.Length > 0 && !worksheetNames.Contains(Configuration.Worksheet))
                        Configuration.Worksheet = worksheetNames[0];
                }
                catch (Exception exception)
                {
                    status = exception.Message;
                }
            }
            using EditorGUI.DisabledScope disabled = new EditorGUI.DisabledScope(worksheetNames.Length == 0);
            int current = Array.IndexOf(worksheetNames, Configuration.Worksheet);
            int next = StudioFieldGUI.Popup(new GUIContent("Worksheet", "Workbook tab that contains the mapped cells."), current,
                worksheetNames.Length > 0 ? worksheetNames : new[] { "Choose a valid workbook first" });
            if (next >= 0 && worksheetNames.Length > 0)
                Configuration.Worksheet = worksheetNames[next];
        }

        /// <summary>Shows the draft recovery warning or the latest action result.</summary>
        private void DrawStatus()
        {
            string message = session.RecoveryWarning.Length > 0 ? session.RecoveryWarning : status;
            if (message.Length > 0)
                EditorGUILayout.LabelField(message, EditorStyles.wordWrappedMiniLabel);
        }

        #endregion
        #region Operations

        /// <summary>Keeps the edited layout and closes the preview when mapped settings change.</summary>
        private void MappingChanged()
        {
            if (Configuration == null || context == null)
                return;
            string stamp = EditorJsonUtility.ToJson(Configuration);
            // Ignore GUI changes that did not alter the mapping.
            if (stamp == configurationStamp)
                return;
            configurationStamp = stamp;
            ClearPreview();
            EditorUtility.SetDirty(Configuration);
            session.Retain();
            ExcelPresetLibrary.Remember(context, (ExcelExchangePreset)session.Source);
            Repaint();
        }

        /// <summary>Builds a new preview from the workbook and opens Import Review.</summary>
        private void PreviewImport()
        {
            ClearPreview();
            try
            {
                preview = ExcelImportService.Preview(context, Configuration);
                page = 3;
                status = preview.CanImport ? "Review the changes, then Import. Apply or Discard remains in the preset tool." : "Preview contains errors. Correct the mapping or workbook and refresh.";
            }
            catch (Exception exception)
            {
                status = exception.Message;
            }
        }

        /// <summary>Opens Layout at the mapping selected in the import error.</summary>
        /// <param name="row">Correction selected in the import review.</param>
        private void EditMapping(ExcelPreviewRow row)
        {
            layout.Focus(Configuration, fields, row.Mapping, row.Anchor);
            page = 0;
            Repaint();
        }

        /// <summary>Copies the reviewed values into the source tool's draft.</summary>
        private void Import()
        {
            try
            {
                preview.Import();
                status = "Imported. Review the values in the preset tool, then Apply or Discard.";
            }
            catch (Exception exception)
            {
                status = exception.Message;
            }
        }

        /// <summary>Asks where to save and then writes the export workbook.</summary>
        private void Export()
        {
            string path = EditorUtility.SaveFilePanel("Export to Excel", Application.dataPath, context.Source.name + " Export", "xlsx");
            if (path.Length == 0)
                return;
            try
            {
                ExcelExportService.Export(context, Configuration, path);
                status = "Exported: " + path;
            }
            catch (Exception exception)
            {
                status = exception.Message;
            }
        }

        /// <summary>Creates a layout asset and opens it for editing.</summary>
        /// <param name="duplicate">Whether to copy the currently saved mapping.</param>
        private void Create(bool duplicate)
        {
            ExcelExchangePreset created = ExcelPresetLibrary.Create(context, duplicate ? (ExcelExchangePreset)session.Source : null);
            if (created == null)
                return;
            RefreshLibrary();
            Select(created);
            page = 0;
        }

        /// <summary>Opens a working copy of the selected layout and resets grid selection.</summary>
        /// <param name="preset">Compatible saved mapping or null.</param>
        private void Select(ExcelExchangePreset preset)
        {
            if (!session.Select(preset, out status))
                return;
            layout.Select(preset);
            if (preset != null)
                ExcelPresetLibrary.Remember(context, preset);
            RefreshConfiguration();
        }

        /// <summary>Updates the saved layout comparison and clears the old preview.</summary>
        private void RefreshConfiguration()
        {
            configurationStamp = Configuration != null ? EditorJsonUtility.ToJson(Configuration) : string.Empty;
            ClearPreview();
        }

        /// <summary>Reloads the layout choices available to the source preset.</summary>
        private void RefreshLibrary()
        {
            if (!Connected)
                return;
            compatible = ExcelPresetLibrary.Find(context);
            compatibleNames = Array.ConvertAll(compatible, preset => preset.name);
            Repaint();
        }

        /// <summary>Releases the import preview and its preset copies.</summary>
        private void ClearPreview()
        {
            preview?.Dispose();
            preview = null;
        }

        /// <summary>Saves the layout and keeps the draft open if writing fails.</summary>
        public override void SaveChanges()
        {
            if (session.Save("Save Excel Mapping", out status))
            {
                RefreshConfiguration();
                base.SaveChanges();
            }
        }

        /// <summary>Drops layout edits and reloads the saved mapping.</summary>
        public override void DiscardChanges()
        {
            session.Discard();
            RefreshConfiguration();
            base.DiscardChanges();
        }

        #endregion
        #endregion
    }

    /// <summary>Connects the Studio preset buttons to Excel Exchange.</summary>
    [InitializeOnLoad]
    internal static class ExcelExchangeRegistration
    {
        #region Methods

        /// <summary>Routes preset import and export requests to the shared window.</summary>
        static ExcelExchangeRegistration()
        {
            StudioPresetActions.ExchangeRequested += ExcelExchangeWindow.Open;
        }

        #endregion
    }
}
