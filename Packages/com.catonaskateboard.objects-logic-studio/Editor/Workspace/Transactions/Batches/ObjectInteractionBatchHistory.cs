using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using CatOnASkateboard.StudioColors.Editor;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Restores prefab files when Unity undoes or redoes a batch edit.</summary>
    [InitializeOnLoad]
    internal static class ObjectInteractionBatchHistory
    {
        #region Types

        /// <summary>Stores a prefab's file contents before and after a batch save.</summary>
        internal readonly struct Change
        {
            internal readonly string Guid;
            internal readonly byte[] Before;
            internal readonly byte[] After;

            #region Methods

            /// <summary>Records both file versions for Undo and Redo.</summary>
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
        /// <summary>True when the latest Undo or Redo included a batch edit.</summary>
        internal static bool HandledUndo { get; private set; }

        #endregion
        #region Methods
        #region History

        /// <summary>Listens for Unity Undo and Redo even when the tool is closed.</summary>
        static ObjectInteractionBatchHistory()
        {
            Undo.undoRedoPerformed += Replay;
        }

        /// <summary>Registers one Unity Undo step for the prefab files saved by this batch.</summary>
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

        /// <summary>Replays file versions when Unity changes the batch's Undo marker.</summary>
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

        /// <summary>Checks and restores all the prefabs saved in one Undo step.</summary>
        /// <param name="changes">Prefabs affected by the original batch.</param>
        /// <param name="applied">Whether the written state is currently on disk.</param>
        private static void ReplayFiles(List<Change> changes, bool applied)
        {
            string[] paths = new string[changes.Count];
            // Check every file for newer settings or pending changes before writing any.
            ObjectWorkspace workspace = ObjectWorkspace.instance;
            for (int index = 0; index < changes.Count; index++)
            {
                string path = AssetDatabase.GUIDToAssetPath(changes[index].Guid);
                GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!StudioAssetWrites.CanWrite(asset, out _) || ObjectBatchPrefabs.Stage(path)?.scene.isDirty == true
                    || EditorUtility.IsDirty(asset) || ObjectPendingChanges.HasForPrefab(workspace, changes[index].Guid)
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
                // Put the files touched so far back to their pre-replay contents.
                for (int index = 0; index < written; index++)
                    Restore(paths[index], applied ? changes[index].After : changes[index].Before);
                throw;
            }
        }

        /// <summary>Writes a saved file version back and asks Unity to reload the prefab.</summary>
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

    /// <summary>Stores the batch state on Unity's Undo stack.</summary>
    internal sealed class ObjectInteractionBatchMarker : ScriptableObject
    {
        #region Fields

        [Header("Undo State")]
        [Tooltip("Whether the saved file versions currently include this batch edit.")]
        public bool Applied;

        #endregion
    }
}
