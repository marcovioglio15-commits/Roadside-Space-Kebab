using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Saves the prefab links that let a spawn rule track each source instance.</summary>
    internal sealed class SpawnSourceAuthoring
    {
        #region State

        private readonly HashSet<GameObject> assets = new HashSet<GameObject>();

        #endregion

        #region Methods

        #region Validation

        /// <summary>Checks that Apply can save and link the selected source prefab.</summary>
        /// <param name="settings">Spawn draft to check.</param>
        /// <param name="warning">First missing card ID or asset that cannot be edited.</param>
        /// <returns>True if the settings can be applied and the source saved.</returns>
        internal static bool Validate(SpawnManagementSettings settings, out string warning)
        {
            if (!settings.TryValidate(out warning))
                return false;
            if (settings.Mode == SpawnManagementMode.DayFlow)
                return true;
            if (!AssetDatabase.IsOpenForEdit(settings.SourcePrefab))
            {
                warning = "The source prefab must be writable to save its completion links.";
                return false;
            }
            // Each condition must point to a saved card with a file ID.
            foreach (SpawnCondition condition in settings.Conditions)
                if (!EditorUtility.IsPersistent(condition.Source) || ObjectWorkspaceTarget.FileId(condition.Source) == 0)
                    warning = "Save the source prefab and select its existing interaction again.";
            return warning.Length == 0;
        }

        /// <summary>Copies the rule and fills in the saved ID of each source card.</summary>
        /// <param name="settings">Draft with the chosen source cards.</param>
        /// <returns>Copy ready to write to the rule and source prefab.</returns>
        internal static SpawnManagementSettings Resolve(SpawnManagementSettings settings)
        {
            // Use asset GUID and local file ID so a card rename keeps its link.
            SpawnManagementSettings result = ObjectWorkspace.Copy(settings);
            if (settings.Mode == SpawnManagementMode.DayFlow)
                return result;
            string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(result.SourcePrefab));
            foreach (SpawnCondition condition in result.Conditions)
                condition.SourceId = guid + ":" + ObjectWorkspaceTarget.FileId(condition.Source);
            return result;
        }

        #endregion

        #region Transaction

        /// <summary>Writes links on the source cards with Undo and records which prefabs need saving.</summary>
        /// <param name="settings">Rule containing IDs for its source cards.</param>
        internal void Prepare(SpawnManagementSettings settings)
        {
            // Day Flow links cards on its own visitor when it spawns.
            if (settings.Mode == SpawnManagementMode.DayFlow)
                return;
            // Write into an open source prefab so saving that stage keeps the new link.
            PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
            foreach (SpawnCondition condition in settings.Conditions)
            {
                ObjectInteraction source = condition.Source;
                GameObject root = settings.SourcePrefab;
                bool staged = stage != null && stage.assetPath == AssetDatabase.GetAssetPath(root);
                if (staged)
                {
                    root = stage.prefabContentsRoot;
                    long identity = ObjectWorkspaceTarget.FileId(source);
                    source = null;
                    foreach (ObjectInteraction candidate in root.GetComponentsInChildren<ObjectInteraction>(true))
                        if (ObjectWorkspaceTarget.FileId(candidate) == identity)
                        {
                            source = candidate;
                            break;
                        }
                    if (source == null)
                        throw new System.InvalidOperationException("The source card was removed from the open prefab. Save the prefab and choose a current card.");
                }
                using SerializedObject data = new SerializedObject(source);
                SerializedProperty bindings = data.FindProperty("completionBindings");
                SerializedProperty binding = null;
                for (int index = 0; index < bindings.arraySize; index++)
                    if (bindings.GetArrayElementAtIndex(index).FindPropertyRelative("Identity").stringValue == condition.SourceId)
                    {
                        binding = bindings.GetArrayElementAtIndex(index);
                        break;
                    }
                if (binding != null && binding.FindPropertyRelative("Root").objectReferenceValue == root.transform)
                    continue;
                if (binding == null)
                {
                    bindings.arraySize++;
                    binding = bindings.GetArrayElementAtIndex(bindings.arraySize - 1);
                }
                binding.FindPropertyRelative("Identity").stringValue = condition.SourceId;
                binding.FindPropertyRelative("Root").objectReferenceValue = root.transform;
                data.ApplyModifiedProperties();
                EditorUtility.SetDirty(source);
                if (!staged)
                    assets.Add(root);
            }
        }

        /// <summary>Saves external source prefabs after Apply or after rolling back a failed Apply.</summary>
        internal void Save()
        {
            // The workspace saves its open prefab separately.
            foreach (GameObject asset in assets)
                PrefabUtility.SavePrefabAsset(asset);
        }

        #endregion

        #endregion
    }
}
