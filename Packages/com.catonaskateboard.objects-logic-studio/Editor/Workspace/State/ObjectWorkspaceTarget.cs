using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Finds the same prefab object after Prefab Mode closes or the editor reloads.</summary>
    [Serializable]
    internal sealed class ObjectWorkspaceTarget
    {
        #region Fields

        [Header("Identity")]
        [Tooltip("GUID of the prefab that owns the selected object.")]
        public string PrefabGuid = string.Empty;
        [Tooltip("Child index path from the prefab root.")]
        public string ObjectPath = string.Empty;
        [Tooltip("Prefab file ID used to find the object even after it moves.")]
        public long ObjectFileId;
        [Tooltip("Hierarchy recorded for resolving an object that has no file ID yet.")]
        public string Hierarchy = string.Empty;
        [Tooltip("Position of the selected Hover card among Hover components on the object.")]
        public int InteractionIndex;
        [Tooltip("Object name used to confirm a new object's child path.")]
        public string ObjectName = string.Empty;
        [Tooltip("Sample object shown by the preset editor.")]
        [SerializeField]
        [HideInInspector]
        private GameObject preview;

        #endregion

        #region Properties

        /// <summary>True when the selected prefab is open in Prefab Mode.</summary>
        internal bool IsOpen => PrefabStageUtility.GetCurrentPrefabStage() is PrefabStage stage
            && stage.assetPath == AssetDatabase.GUIDToAssetPath(PrefabGuid);
        /// <summary>True when the target is a temporary preset sample.</summary>
        internal bool IsPreview => preview != null;

        #endregion

        #region Methods

        #region Selection

        /// <summary>Saves the prefab GUID, child path and file ID for a selected object.</summary>
        /// <param name="target">Object from a prefab asset or Prefab Mode. Null clears the selection.</param>
        /// <param name="index">Selected Hover card's component index.</param>
        /// <param name="requireWritable">True if the selection is for editing.</param>
        internal void Capture(GameObject target, int index, bool requireWritable = true)
        {
            PrefabGuid = ObjectPath = Hierarchy = string.Empty;
            preview = null;
            ObjectFileId = 0;
            InteractionIndex = index;
            ObjectName = target != null ? target.name : string.Empty;
            if (target == null || !ObjectAuthoringSave.TryValidate(target, out _, requireWritable))
                return;
            PrefabStage stage = PrefabStageUtility.GetPrefabStage(target);
            GameObject root = stage != null ? stage.prefabContentsRoot : target.transform.root.gameObject;
            PrefabGuid = AssetDatabase.AssetPathToGUID(stage != null ? stage.assetPath : AssetDatabase.GetAssetPath(root));
            ObjectPath = HoverHierarchy.Path(root.transform, target.transform);
            Hierarchy = HoverHierarchy.Signature(root.transform);
            ObjectFileId = FileId(target);
        }

        /// <summary>Finds the selected object in the open prefab stage, source asset or preview.</summary>
        /// <returns>The same object, or null when its recorded branch is unavailable.</returns>
        internal GameObject Resolve()
        {
            if (preview != null)
                return preview;
            // Find the asset by GUID so moving the prefab file keeps the selection.
            if (!string.IsNullOrEmpty(PrefabGuid))
            {
                string path = AssetDatabase.GUIDToAssetPath(PrefabGuid);
                PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
                GameObject root = stage != null && stage.assetPath == path ? stage.scene.isLoaded ? stage.prefabContentsRoot : null
                    : AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (root == null)
                    return null;
                if (ObjectFileId != 0)
                {
                    foreach (Transform branch in root.GetComponentsInChildren<Transform>(true))
                        if (FileId(branch.gameObject) == ObjectFileId)
                            return branch.gameObject;
                    return null;
                }
                // Unsaved objects use the child path only while the hierarchy matches.
                Transform candidate = HoverHierarchy.Signature(root.transform) == Hierarchy
                    ? HoverHierarchy.Resolve(root.transform, ObjectPath) : null;
                return candidate != null && candidate.name == ObjectName ? candidate.gameObject : null;
            }

            return null;
        }

        /// <summary>Records the file ID once Unity assigns it to a new object.</summary>
        internal void RefreshIdentity()
        {
            if (ObjectFileId == 0 && Resolve() is GameObject target)
                ObjectFileId = FileId(target);
        }

        /// <summary>Reads an object's prefab file ID from the asset, stage or preset sample.</summary>
        /// <param name="target">Object belonging to the selected prefab.</param>
        /// <returns>The saved local file ID, or zero for a new unsaved object.</returns>
        internal static long FileId(UnityEngine.Object target)
        {
            if (target == null)
                return 0;
            if (ObjectPreviewIdentity.TryGet(target, out long temporary))
                return temporary;
            if (EditorUtility.IsPersistent(target))
                return AssetDatabase.TryGetGUIDAndLocalFileIdentifier(target, out _, out long identifier) ? identifier : 0;
            // Combine the stage's source and instance IDs to match its saved file ID.
            GlobalObjectId identity = GlobalObjectId.GetGlobalObjectIdSlow(target);
            return unchecked((long)(identity.targetObjectId ^ identity.targetPrefabId));
        }

        /// <summary>Uses the chosen sample while editing a preset in its preview.</summary>
        /// <param name="target">Editor sample object to resolve in this workspace.</param>
        internal void SetPreview(GameObject target)
        {
            preview = target;
            ObjectName = target != null ? target.name : string.Empty;
        }

        #endregion

        #endregion
    }
}
