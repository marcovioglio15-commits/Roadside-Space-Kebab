using System;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Checks and saves prefab edits from the workspace.</summary>
    internal static class ObjectAuthoringSave
    {
        #region Methods

        #region Persistence

        /// <summary>Checks that an object is part of a prefab the tool can use.</summary>
        /// <param name="target">Proposed interaction owner.</param>
        /// <param name="warning">Reason the selected prefab could not be used.</param>
        /// <param name="requireWritable">True if the operation needs to save changes.</param>
        /// <returns>True if the object is a valid target for this operation.</returns>
        internal static bool TryValidate(GameObject target, out string warning, bool requireWritable = true)
        {
            warning = "Select a writable prefab asset or an object inside its Prefab workspace.";
            if (target == null)
                return false;
            if (target.GetComponentInParent<Canvas>(true) != null)
            {
                warning = "Select the object root or a 3D child. HUD graphics cannot own object interactions.";
                return false;
            }
            PrefabStage stage = PrefabStageUtility.GetPrefabStage(target);
            if (stage != null && !stage.IsPartOfPrefabContents(target))
                return false;
            string path = stage != null ? stage.assetPath : EditorUtility.IsPersistent(target) ? AssetDatabase.GetAssetPath(target) : string.Empty;
            if (!path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase)
                || requireWritable && !StudioAssetWrites.CanWrite(AssetDatabase.LoadMainAssetAtPath(path), out warning))
                return false;
            warning = string.Empty;
            return true;
        }

        /// <summary>Checks that Prefab Mode has no unsaved changes before applying a section.</summary>
        /// <param name="target">Object about to receive a section transaction.</param>
        internal static void CheckSectionStage(GameObject target)
        {
            PrefabStage stage = PrefabStageUtility.GetPrefabStage(target);
            if (stage != null && stage.scene.isDirty)
                throw new InvalidOperationException("Save or revert the existing Prefab Mode edits before applying this section.");
        }

        /// <summary>Saves the prefab asset or its open stage and reports a failed save.</summary>
        /// <param name="target">Object whose applied interaction settings changed.</param>
        internal static void Save(GameObject target)
        {
            // Check the target again because a menu command can run after selection changes.
            if (!TryValidate(target, out string warning))
                throw new InvalidOperationException(warning);
            PrefabStage stage = PrefabStageUtility.GetPrefabStage(target);
            if (stage != null)
            {
                // Use Unity's Save command to commit the open prefab stage.
                if (stage != PrefabStageUtility.GetCurrentPrefabStage())
                    throw new InvalidOperationException("Return to this prefab's workspace before saving its changes.");
                Undo.FlushUndoRecordObjects();
                EditorSceneManager.MarkSceneDirty(stage.scene);
                if (!EditorApplication.ExecuteMenuItem("File/Save") || stage.scene.isDirty)
                    throw new InvalidOperationException("Unity could not complete the native prefab save. Check the Console and retry Apply.");
            }
            else
            {
                PrefabUtility.SavePrefabAsset(target.transform.root.gameObject, out bool saved);
                if (!saved)
                    throw new InvalidOperationException("The prefab asset could not be saved.");
            }
        }

        #endregion

        #endregion
    }
}
