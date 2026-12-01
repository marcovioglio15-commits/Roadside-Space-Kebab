using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using CatOnASkateboard.StudioColors.Editor;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Persists structural Undo after Unity unloads the isolated prefab contents.</summary>
    [InitializeOnLoad]
    internal static class ObjectInteractionBatchHistory
    {
        #region Types

        /// <summary>Stores exact before and after prefab bytes under an asset GUID.</summary>
        internal readonly struct Change
        {
            internal readonly string Guid;
            internal readonly byte[] Before;
            internal readonly byte[] After;

            #region Methods

            /// <summary>Retains the successful write and its previous file state.</summary>
            /// <param name="guid">Prefab GUID that survives a file move.</param>
            /// <param name="before">Prefab bytes before the operation.</param>
            /// <param name="after">Prefab bytes after the operation.</param>
            internal Change(string guid, byte[] before, byte[] after)
            {
                Guid = guid;
                Before = before;
                After = after;
            }

            #endregion
        }

        #endregion
        #region State

        private static readonly List<(ObjectInteractionBatchMarker Marker, List<Change> Changes, bool Applied)> history
            = new List<(ObjectInteractionBatchMarker, List<Change>, bool)>();
        internal static bool HandledUndo { get; private set; }

        #endregion
        #region Methods
        #region History

        /// <summary>Observes the native markers even when the Studio window is closed.</summary>
        static ObjectInteractionBatchHistory()
        {
            Undo.undoRedoPerformed += Replay;
        }

        /// <summary>Registers one native step after all successful prefab writes finish.</summary>
        /// <param name="changes">File snapshots belonging to this batch.</param>
        internal static void Record(List<Change> changes)
        {
            ObjectInteractionBatchMarker marker = ScriptableObject.CreateInstance<ObjectInteractionBatchMarker>();
            marker.hideFlags = HideFlags.HideAndDontSave;
            Undo.IncrementCurrentGroup();
            Undo.RegisterCompleteObjectUndo(marker, "Mass edit interactions");
            marker.Applied = true;
            Undo.FlushUndoRecordObjects();
            history.Add((marker, changes, true));
            Undo.IncrementCurrentGroup();
        }

        /// <summary>Restores only the history step changed by Unity and protects newer prefab edits.</summary>
        private static void Replay()
        {
            HandledUndo = false;
            for (int index = 0; index < history.Count; index++)
            {
                (ObjectInteractionBatchMarker marker, List<Change> changes, bool applied) = history[index];
                if (marker == null || marker.Applied == applied)
                    continue;
                HandledUndo = true;
                try
                {
                    ReplayFiles(changes, applied);
                    history[index] = (marker, changes, marker.Applied);
                    StudioSourceChanges.Notify();
                }
                catch (Exception exception)
                {
                    marker.Applied = applied;
                    Debug.LogWarning("Mass edit Undo or Redo: " + exception.Message);
                }
            }
        }

        /// <summary>Changes files only after checking every participant in the Undo step.</summary>
        /// <param name="changes">Prefabs affected by the original batch.</param>
        /// <param name="applied">Whether the written state is currently on disk.</param>
        private static void ReplayFiles(List<Change> changes, bool applied)
        {
            string[] paths = new string[changes.Count];
            // Prefab Mode and outside writes must be resolved before replacing a whole asset file.
            for (int index = 0; index < changes.Count; index++)
            {
                string path = AssetDatabase.GUIDToAssetPath(changes[index].Guid);
                GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!StudioAssetWrites.CanWrite(asset, out _) || ObjectBatchPrefabs.Stage(path)?.scene.isDirty == true
                    || EditorUtility.IsDirty(asset) || ObjectPendingChanges.HasForPrefab(ObjectWorkspace.instance, changes[index].Guid)
                    || !File.ReadAllBytes(path).AsSpan().SequenceEqual(applied ? changes[index].After : changes[index].Before))
                    throw new InvalidOperationException("The prefab has newer or pending changes: " + path);
                paths[index] = path;
            }
            int written = 0;
            try
            {
                foreach (Change change in changes)
                    Restore(paths[written++], applied ? change.Before : change.After);
            }
            catch
            {
                // Roll back the portion already written if an asset import or file write fails.
                for (int index = 0; index < written; index++)
                    Restore(paths[index], applied ? changes[index].After : changes[index].Before);
                throw;
            }
        }

        /// <summary>Restores a saved prefab after Undo or after a failed write.</summary>
        /// <param name="path">Existing prefab asset path.</param>
        /// <param name="content">Previously captured prefab bytes.</param>
        internal static void Restore(string path, byte[] content)
        {
            if (File.Exists(path) && File.ReadAllBytes(path).AsSpan().SequenceEqual(content))
                return;
            File.WriteAllBytes(path, content);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
        }

        #endregion
        #endregion
    }

    /// <summary>Lets Unity's Undo stack replay the committed state of a prefab batch.</summary>
    internal sealed class ObjectInteractionBatchMarker : ScriptableObject
    {
        [Header("Undo State")]
        [Tooltip("Whether the completed mass edit is currently applied.")]
        public bool Applied;
    }
}
