using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CatOnASkateboard.StudioIdentity.Editor
{
    /// <summary>Checks and updates the matching flag field in an open Prefab Stage.</summary>
    internal static class ObjectFlagPrefabStage
    {
        #region Methods
        #region Resolution

        /// <summary>Finds the open stage's copy of the scanned prefab component by file ID.</summary>
        /// <param name="source">Prefab asset component that owns the field.</param>
        /// <param name="path">Containing prefab path.</param>
        /// <returns>The matching component, or null when the source has no matching open stage.</returns>
        internal static Component Resolve(UnityEngine.Object source, string path)
        {
            PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (source is not Component || stage == null || stage.assetPath != path)
                return null;
            // Compare IDs so repeated names in the prefab do not affect the edit.
            if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(source, out string _, out long fileId))
                foreach (Component candidate in stage.prefabContentsRoot.GetComponentsInChildren<Component>(true))
                {
                    if (candidate == null || candidate.GetType() != source.GetType())
                        continue;
                    GlobalObjectId identity = GlobalObjectId.GetGlobalObjectIdSlow(candidate);
                    if (unchecked((long)(identity.targetObjectId ^ identity.targetPrefabId)) == fileId)
                        return candidate;
                }
            throw new InvalidOperationException("The flag owner was removed or replaced in the open prefab stage: " + path);
        }

        #endregion
        #region Field Checks and Updates

        /// <summary>Checks that the open stage still agrees with the saved prefab before Apply.</summary>
        /// <param name="field">Scanned flag field being edited.</param>
        /// <param name="source">Current field on the prefab asset.</param>
        internal static void Validate(ObjectFlagField field, SerializedProperty source)
        {
            Component owner = Resolve(source.serializedObject.targetObject, field.AssetPath);
            if (owner == null)
                return;
            using SerializedObject data = new SerializedObject(owner);
            SerializedProperty property = data.FindProperty(field.PropertyPath);
            if (property == null || property.contentHash != source.contentHash)
                throw new InvalidOperationException("This flag selection has pending changes in Prefab Mode: " + field.Location);
        }

        /// <summary>Copies the saved flag edit into the open stage.</summary>
        /// <param name="field">Field just saved on the prefab.</param>
        /// <param name="source">Prefab component that owns the field.</param>
        /// <param name="values">Flags saved by Apply.</param>
        internal static void Write(ObjectFlagField field, UnityEngine.Object source, ObjectFlag[] values)
        {
            Component owner = Resolve(source, field.AssetPath);
            if (owner == null)
                return;
            PrefabStage stage = PrefabStageUtility.GetPrefabStage(owner.gameObject);
            bool dirty = stage.scene.isDirty;
            using SerializedObject data = new SerializedObject(owner);
            SerializedProperty property = data.FindProperty(field.PropertyPath);
            if (property == null)
                throw new InvalidOperationException("The stage flag field no longer exists: " + field.Location);
            ObjectFlagStorage.Write(property, field.Portable, values);
            // Preserve a dirty stage when it already contains other unsaved edits.
            if (data.ApplyModifiedPropertiesWithoutUndo())
                if (dirty)
                    EditorSceneManager.MarkSceneDirty(owner.gameObject.scene);
                else
                    stage.ClearDirtiness();
        }

        #endregion
        #endregion
    }
}
