using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Backs up preset and prefab files so a failed Apply can restore them.</summary>
    internal sealed class PlayerPresetSaveSnapshot
    {
        #region State

        private readonly Dictionary<string, byte[]> files = new Dictionary<string, byte[]>();
        private readonly List<(ScriptableObject Asset, string Json, bool Dirty)> assets = new List<(ScriptableObject, string, bool)>();

        #endregion

        #region Methods

        #region Capture

        /// <summary>Copies preset files and remembers unsaved edits already on their assets.</summary>
        /// <param name="batch">Preset edits staged for Apply.</param>
        internal PlayerPresetSaveSnapshot(PlayerPresetBatch batch)
        {
            // Keep each current asset state as well as the bytes on disk.
            foreach (SerializedObject item in batch.Items)
            {
                ScriptableObject asset = (ScriptableObject)item.targetObject;
                Capture(AssetDatabase.GetAssetPath(asset));
                assets.Add((asset, JsonUtility.ToJson(asset), EditorUtility.IsDirty(asset)));
            }
        }

        /// <summary>Backs up a file or marks a new path for cleanup.</summary>
        /// <param name="path">Asset path that Apply may write.</param>
        internal void Capture(string path)
        {
            // A null entry means the file did not exist before Apply.
            if (!string.IsNullOrEmpty(path) && !files.ContainsKey(path))
                files.Add(path, File.Exists(path) ? File.ReadAllBytes(path) : null);
        }

        #endregion

        #region Recovery

        /// <summary>Restores asset files and earlier unsaved edits after Undo has restored scene objects.</summary>
        internal void Restore()
        {
            // Delete files created by the failed Apply and reimport restored files.
            foreach (KeyValuePair<string, byte[]> file in files)
                if (file.Value == null)
                {
                    if (File.Exists(file.Key) && !AssetDatabase.DeleteAsset(file.Key))
                        throw new IOException("Could not remove the incomplete asset: " + file.Key);
                }
                else
                {
                    File.WriteAllBytes(file.Key, file.Value);
                    AssetDatabase.ImportAsset(file.Key, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
                }

            // Bring back the unsaved preset edits that existed before the file import.
            foreach ((ScriptableObject Asset, string Json, bool Dirty) asset in assets)
                if (asset.Asset != null && asset.Dirty)
                {
                    JsonUtility.FromJsonOverwrite(asset.Json, asset.Asset);
                    EditorUtility.SetDirty(asset.Asset);
                }
        }

        #endregion

        #endregion
    }
}
