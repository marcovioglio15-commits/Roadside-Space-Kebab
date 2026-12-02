using System;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Validates prefab-only authoring and saves applied edits to the containing prefab asset.</summary>
    internal static class ObjectAuthoringSave
    {
        #region Methods

        #region Persistence

        /// <summary>Checks that an object belongs to a writable prefab asset or native prefab stage.</summary>
        /// <param name="target">Proposed interaction owner.</param>
        /// <param name="warning">Receives an unsupported or read-only selection.</param>
        /// <param name="requireWritable">Whether this operation changes the prefab rather than reading its settings.</param>
        /// <returns>True when edits can be written directly to a prefab.</returns>
        internal static bool TryValidate(GameObject target, out string warning, bool requireWritable = true)
        {
            // Scene instances are excluded even when they have an editable source prefab.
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

        /// <summary>Protects unrelated unsaved native Prefab Mode edits from a section Apply.</summary>
        /// <param name="target">Object about to receive a section transaction.</param>
        internal static void CheckSectionStage(GameObject target)
        {
            PrefabStage stage = PrefabStageUtility.GetPrefabStage(target);
            if (stage != null && stage.scene.isDirty)
                throw new InvalidOperationException("Save or revert the existing Prefab Mode edits before applying this section.");
        }

        /// <summary>Saves the containing prefab immediately and reports a failed disk write.</summary>
        /// <param name="target">Object whose applied interaction settings changed.</param>
        internal static void Save(GameObject target)
        {
            // Repeat validation at the write boundary so stale menu actions cannot edit gameplay scenes.
            if (!TryValidate(target, out string warning))
                throw new InvalidOperationException(warning);
            PrefabStage stage = PrefabStageUtility.GetPrefabStage(target);
            if (stage != null)
            {
                // Native Save also updates preview-environment visibility and stage import bookkeeping.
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
