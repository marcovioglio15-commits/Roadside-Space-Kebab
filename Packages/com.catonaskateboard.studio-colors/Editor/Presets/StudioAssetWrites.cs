using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.StudioColors.Editor
{
    /// <summary>Saves changes to Studio assets and restores their previous state if the write fails.</summary>
    public static class StudioAssetWrites
    {
        #region Methods
        #region Validation

        /// <summary>Checks that Unity can edit the asset and its file can be written.</summary>
        /// <param name="asset">Existing project asset receiving an explicit write.</param>
        /// <param name="warning">Message if the asset cannot be edited.</param>
        /// <returns>True when the project asset is currently writable.</returns>
        public static bool CanWrite(UnityEngine.Object asset, out string warning)
        {
            warning = "Select a writable project asset before saving.";
            if (asset == null || !EditorUtility.IsPersistent(asset) || !AssetDatabase.IsOpenForEdit(asset)
                || EditorApplication.isPlayingOrWillChangePlaymode)
                return false;
            try
            {
                string path = AssetDatabase.GetAssetPath(asset);
                if (!File.Exists(path) || (File.GetAttributes(path) & FileAttributes.ReadOnly) != 0)
                    return false;
                warning = string.Empty;
                return true;
            }
            catch (Exception exception)
            {
                warning = "Cannot access the asset file: " + exception.Message;
                return false;
            }
        }

        #endregion
        #region Transactions

        /// <summary>Applies a change with Undo, saves it and checks that Unity cleared the dirty flag.</summary>
        /// <param name="asset">Source asset that receives the change.</param>
        /// <param name="label">Name of the Undo step.</param>
        /// <param name="apply">Callback that writes the edited values to the asset.</param>
        public static void Save(ScriptableObject asset, string label, Action apply)
        {
            if (!CanWrite(asset, out string warning))
                throw new IOException(warning);
            // Keep both the saved file and the in-memory values, which may have unsaved edits.
            string path = AssetDatabase.GetAssetPath(asset);
            byte[] file = File.ReadAllBytes(path);
            string original = EditorJsonUtility.ToJson(asset);
            HideFlags flags = asset.hideFlags;
            string name = asset.name;
            bool dirty = EditorUtility.IsDirty(asset);
            try
            {
                Undo.RecordObject(asset, label);
                apply();
                asset.hideFlags = flags;
                asset.name = name;
                EditorUtility.SetDirty(asset);
                AssetDatabase.SaveAssetIfDirty(asset);
                if (EditorUtility.IsDirty(asset))
                    throw new IOException("Unity could not complete the asset write.");
            }
            catch (Exception failure)
            {
                // Put the file back first, then restore the in-memory edits and dirty flag.
                try
                {
                    if (!File.Exists(path) || !File.ReadAllBytes(path).AsSpan().SequenceEqual(file))
                    {
                        File.WriteAllBytes(path, file);
                        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                    }
                    EditorJsonUtility.FromJsonOverwrite(original, asset);
                    if (dirty)
                        EditorUtility.SetDirty(asset);
                    else
                        EditorUtility.ClearDirty(asset);
                }
                catch (Exception recovery)
                {
                    throw new IOException(failure.Message + " File recovery also failed: " + recovery.Message, failure);
                }
                throw;
            }
            StudioSourceChanges.Notify();
        }

        #endregion
        #endregion
    }
}
