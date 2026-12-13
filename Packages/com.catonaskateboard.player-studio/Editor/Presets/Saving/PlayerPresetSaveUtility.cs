using System;
using System.IO;
using UnityEditor;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Applies preset, scene and prefab changes together in Player Studio.</summary>
    internal static class PlayerPresetSaveUtility
    {
        #region Methods

        #region Saving

        /// <summary>Checks and saves all pending changes, with Undo and file recovery on failure.</summary>
        /// <param name="batch">Pending properties for the changed presets.</param>
        /// <param name="transformSession">Player Transform draft.</param>
        /// <param name="cameraSession">Selected player's scene camera draft.</param>
        /// <param name="warning">Receives the first problem and any file recovery error.</param>
        /// <returns>True when the preset, scene and prefab changes are saved.</returns>
        public static bool TrySaveBatch(PlayerPresetBatch batch, PlayerTransformEditSession transformSession,
            PlayerCameraSceneSession cameraSession, out string warning)
        {
            // Check that every preset file is writable before changing the scene.
            warning = string.Empty;
            foreach (SerializedObject serialized in batch.Items)
                if (!AssetDatabase.IsOpenForEdit(serialized.targetObject)
                    || (File.GetAttributes(AssetDatabase.GetAssetPath(serialized.targetObject)) & FileAttributes.ReadOnly) != 0)
                {
                    warning = "A preset is not available for editing. Check its file or version control status.";
                    return false;
                }

            // Prepare each scene change against the pending preset values.
            if (!PlayerPrefabConfiguration.TryPrepare(batch, cameraSession, out PlayerPrefabConfiguration prefabChange, out warning)
                || !transformSession.TryValidate(null, out warning, batch)
                || !PlayerBodySceneChange.TryPrepare(batch, transformSession, out PlayerBodySceneChange sceneChange, out warning)
                || !PlayerCameraSceneChange.TryPrepare(batch, cameraSession, out PlayerCameraSceneChange cameraChange, out warning))
                return false;

            // Give Apply one Undo group for all its scene and asset changes.
            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            PlayerPresetSaveSnapshot snapshot = null;
            try
            {
                // Back up disk files before Undo or prefab writes can affect them.
                snapshot = new PlayerPresetSaveSnapshot(batch);
                prefabChange.CaptureFiles(snapshot);
                // Move the player first so the Body uses the checked final pose.
                Undo.SetCurrentGroupName("Apply Player Session");
                transformSession.ApplyValidated();
                foreach (SerializedObject serialized in batch.Items)
                    serialized.ApplyModifiedProperties();
                prefabChange.Configure();
                sceneChange?.Apply();
                cameraChange.Apply();
                // Flush Undo records before prefab updates can replace instance references.
                Undo.FlushUndoRecordObjects();
                prefabChange.Save(snapshot);
                foreach (SerializedObject serialized in batch.Items)
                {
                    AssetDatabase.SaveAssetIfDirty(serialized.targetObject);
                    if (EditorUtility.IsDirty(serialized.targetObject))
                        throw new IOException("Unity could not finish saving the preset.");
                }

                Undo.CollapseUndoOperations(undoGroup);
                return true;
            }
            catch (Exception exception)
            {
                // Undo scene and preset changes, then restore their disk files.
                Undo.RevertAllDownToGroup(undoGroup);
                warning = "Session was not applied: " + exception.Message;
                try
                {
                    snapshot?.Restore();
                }
                catch (Exception recovery)
                {
                    warning += " File recovery also failed: " + recovery.Message;
                }
                return false;
            }
            finally
            {
                // Close this group before the next Inspector edit.
                Undo.IncrementCurrentGroup();
            }
        }

        #endregion

        #endregion
    }
}
