using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.StudioIdentity.Editor
{
    /// <summary>Lets one Unity Undo or Redo restore all assets changed by an Identity Flags Apply.</summary>
    [InitializeOnLoad]
    internal static class ObjectFlagCommitHistory
    {
        #region Types

        /// <summary>Keeps the Undo marker and the snapshots it can restore.</summary>
        private sealed class Entry
        {
            internal ObjectFlagHistoryState Marker;
            internal ObjectFlagCommitSnapshot Before;
            internal ObjectFlagCommitSnapshot After;
            internal bool Applied = true;
        }

        #endregion
        #region State

        private static readonly List<Entry> entries = new List<Entry>();

        #endregion
        #region Methods
        #region History

        /// <summary>Listens for Undo and Redo even when the Identity Flags window is closed.</summary>
        static ObjectFlagCommitHistory()
        {
            Undo.undoRedoPerformed += Restore;
        }

        /// <summary>Records the two snapshots as one Undo step after Apply succeeds.</summary>
        /// <param name="before">State before applying.</param>
        /// <param name="after">Successfully applied state.</param>
        internal static void Record(ObjectFlagCommitSnapshot before, ObjectFlagCommitSnapshot after)
        {
            ObjectFlagHistoryState marker = ScriptableObject.CreateInstance<ObjectFlagHistoryState>();
            marker.hideFlags = HideFlags.HideAndDontSave;
            Undo.IncrementCurrentGroup();
            Undo.RegisterCompleteObjectUndo(marker, "Apply identity flags");
            marker.Applied = true;
            Undo.FlushUndoRecordObjects();
            entries.Add(new Entry { Marker = marker, Before = before, After = after });
            Undo.IncrementCurrentGroup();
        }

        /// <summary>Restores the snapshot requested by Undo or Redo if the affected files still match.</summary>
        private static void Restore()
        {
            ObjectFlagProject.UndoRestored = false;
            foreach (Entry entry in entries)
            {
                if (entry.Marker == null || entry.Marker.Applied == entry.Applied)
                    continue;
                ObjectFlagProject.UndoRestored = true;
                try
                {
                    // Skip Undo or Redo if a file changed outside the tool since this snapshot.
                    if (!(entry.Applied ? entry.After : entry.Before).MatchesFiles())
                        throw new InvalidOperationException("Affected files changed outside the tool. Identity flag Undo was skipped.");
                    (entry.Marker.Applied ? entry.After : entry.Before).Restore();
                    entry.Applied = entry.Marker.Applied;
                }
                catch (Exception exception)
                {
                    entry.Marker.Applied = entry.Applied;
                    Debug.LogWarning(exception.Message);
                }
            }
        }

        #endregion
        #endregion
    }

    /// <summary>Marker Unity toggles when an Identity Flags Apply is undone or redone.</summary>
    internal sealed class ObjectFlagHistoryState : ScriptableObject
    {
        #region Fields

        [Tooltip("Whether Unity's Undo stack currently marks this Apply as active.")]
        public bool Applied;

        #endregion
    }
}
