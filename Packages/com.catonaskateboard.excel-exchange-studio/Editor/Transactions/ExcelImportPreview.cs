using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using Object = UnityEngine.Object;

namespace CatOnASkateboard.ExcelExchangeStudio.Editor
{
    /// <summary>Labels preview entries as value changes, reset fields, or list changes.</summary>
    public enum ExcelPreviewKind { Value, Default, Collection }

    /// <summary>Stores a field change or error shown in the import preview.</summary>
    public readonly struct ExcelPreviewRow
    {
        #region Fields

        public readonly string Cell;
        public readonly string Field;
        public readonly string Before;
        public readonly string After;
        public readonly string Message;
        public readonly bool Error;
        public readonly string Item;
        public readonly string Fix;
        public readonly string Mapping;
        public readonly string Anchor;
        public readonly ExcelPreviewKind Kind;

        #endregion
        #region Methods

        /// <summary>Records the location, values, and any correction shown for one preview entry.</summary>
        /// <param name="cell">Workbook address or collection name.</param>
        /// <param name="field">Name of the preset field or list.</param>
        /// <param name="before">Current value.</param>
        /// <param name="after">Incoming value.</param>
        /// <param name="message">Optional diagnostic or reset explanation.</param>
        /// <param name="error">Whether this row blocks import.</param>
        /// <param name="item">Parent and item names used to group related changes.</param>
        /// <param name="kind">Value, default reset or list-size change.</param>
        /// <param name="fix">Action suggested for this error.</param>
        /// <param name="mapping">Field path used by Edit Mapping.</param>
        /// <param name="anchor">Starting cell of the affected mapping.</param>
        public ExcelPreviewRow(string cell, string field, string before, string after, string message = "", bool error = false,
            string item = "Preset values", ExcelPreviewKind kind = ExcelPreviewKind.Value, string fix = "", string mapping = "", string anchor = "")
        {
            Cell = cell;
            Field = field;
            Before = before;
            After = after;
            Message = message;
            Error = error;
            Item = item;
            Kind = kind;
            Fix = fix;
            Mapping = mapping;
            Anchor = anchor;
        }

        #endregion
    }

    /// <summary>Keeps the preset copies, preview rows, and version checks for one import.</summary>
    public sealed class ExcelImportPreview : IDisposable
    {
        #region Fields

        public readonly List<ExcelPreviewRow> Rows = new List<ExcelPreviewRow>();
        public readonly List<string> Warnings = new List<string>();
        public readonly StudioPresetContext Context;
        public readonly ExcelExchangePreset Preset;
        public readonly string Path;
        public readonly string WorkbookHash;
        public readonly string PresetStamp;
        public readonly string SourceStamp;
        public readonly string AssetStamp;
        public readonly Object Before;
        public readonly Object Proposal;
        private bool imported;

        #endregion
        #region Properties

        /// <summary>Whether this preview is unused and has no blocking errors.</summary>
        public bool CanImport => !imported && !Rows.Exists(row => row.Error);
        /// <summary>Whether this preview has been imported into the source tool.</summary>
        public bool Imported => imported;
        /// <summary>Number of successfully mapped value rows whose contents differ.</summary>
        public int Changes
        {
            get
            {
                int count = 0;
                foreach (ExcelPreviewRow row in Rows)
                    if (!row.Error && row.Kind == ExcelPreviewKind.Value && row.Before != row.After)
                        count++;
                return count;
            }
        }

        #endregion
        #region Methods
        #region Lifetime

        /// <summary>Saves the workbook and preset versions and makes a working copy for preview.</summary>
        /// <param name="context">Tool editing session.</param>
        /// <param name="preset">Excel layout linked to this preset section.</param>
        /// <param name="path">Workbook used for this preview.</param>
        internal ExcelImportPreview(StudioPresetContext context, ExcelExchangePreset preset, string path)
        {
            Context = context;
            Preset = preset;
            Path = System.IO.Path.GetFullPath(path);
            WorkbookHash = Hash(Path);
            PresetStamp = EditorJsonUtility.ToJson(preset);
            AssetStamp = JsonUtility(context.Source);
            Before = context.Capture();
            SourceStamp = JsonUtility(Before);
            Proposal = StudioPresetContext.Clone(Before);
        }

        /// <summary>Releases the original and changed copies when the preview closes.</summary>
        public void Dispose()
        {
            StudioPresetContext.Release(Proposal);
            StudioPresetContext.Release(Before);
        }

        #endregion
        #region Transfer

        /// <summary>Checks the preview is current and transfers its values into the tool in one Undo step.</summary>
        public void Import()
        {
            if (!CanImport || !Context.IsCurrent() || Context.Source == null)
                throw new InvalidOperationException("Fix the listed cells and keep the same preset open before Import.");
            // Check both the saved asset and the current tool draft before transferring values.
            using Snapshot current = new Snapshot(Context.Capture());
            if (Hash(Path) != WorkbookHash || EditorJsonUtility.ToJson(Preset) != PresetStamp
                || JsonUtility(current.Value) != SourceStamp || JsonUtility(Context.Source) != AssetStamp)
                throw new InvalidOperationException("The file, setup or preset values changed. Refresh Preview before Import.");
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Import from Excel");
            Undo.RegisterCompleteObjectUndo(Context.UndoOwner, "Import from Excel");
            try
            {
                Context.Import(Proposal);
                Undo.CollapseUndoOperations(group);
                imported = true;
            }
            catch
            {
                // Restore the previous draft if the tool accepts only part of the transfer.
                Undo.RevertAllDownToGroup(group);
                Context.Import(Before);
                throw;
            }
        }

        /// <summary>Hashes the workbook bytes for the import conflict check.</summary>
        /// <param name="path">Workbook file.</param>
        /// <returns>Base64 text for the file's SHA-256 hash.</returns>
        internal static string Hash(string path)
        {
            using SHA256 algorithm = SHA256.Create();
            using FileStream stream = File.OpenRead(path);
            return Convert.ToBase64String(algorithm.ComputeHash(stream));
        }

        /// <summary>Serializes preset values for comparison between preview and import.</summary>
        /// <param name="value">Typed snapshot or saved asset.</param>
        /// <returns>The serialized user fields.</returns>
        private static string JsonUtility(Object value)
        {
            return UnityEngine.JsonUtility.ToJson(value);
        }

        #endregion
        #endregion
    }

    /// <summary>Frees the temporary preset copy used to check whether the draft changed.</summary>
    internal readonly struct Snapshot : IDisposable
    {
        #region Fields

        internal readonly Object Value;

        #endregion
        #region Methods

        /// <summary>Keeps the captured preset until the check finishes.</summary>
        /// <param name="value">Temporary copy to release.</param>
        internal Snapshot(Object value)
        {
            Value = value;
        }

        /// <summary>Releases the captured preset at the end of the check.</summary>
        public void Dispose()
        {
            StudioPresetContext.Release(Value);
        }

        #endregion
    }
}
