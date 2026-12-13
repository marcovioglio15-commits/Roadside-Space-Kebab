using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Stores a preset's asset reference or describes a link to find at import.</summary>
    [Serializable]
    internal sealed class ObjectPresetLink
    {
        #region Fields

        [Header("Reference")]
        [Tooltip("Project asset referenced by this preset.")]
        public UnityEngine.Object Asset;
        [Tooltip("Resolve this link inside the destination prefab.")]
        public bool Local;
        [Tooltip("Choose a replacement for this external scene reference during import.")]
        public bool External;
        [Tooltip("Object path inside the source hierarchy.")]
        public string Path = string.Empty;
        [Tooltip("Component type used by this slot.")]
        public string TypeName = string.Empty;
        [Tooltip("Position of the reference among components of this type.")]
        public int Index;
        [Tooltip("Component count used to check whether the saved position is still valid.")]
        public int Count;
        [Tooltip("GUID of the source prefab or ID of the external scene object.")]
        public string SourceGuid = string.Empty;
        [Tooltip("File ID of the source reference.")]
        public long FileId;
        [Tooltip("Name shown when a scene connection needs replacing.")]
        public string Label = string.Empty;

        #endregion

        #region Properties

        /// <summary>True when the preset stored an asset, local link or external reference.</summary>
        internal bool IsSet => Local || External || Asset != null;

        /// <summary>Key used to give repeated copies of a reference the same replacement.</summary>
        internal string Key => SourceGuid + ":" + FileId + ":" + Path + ":" + TypeName + ":" + Index;

        #endregion

        #region Methods

        #region Capture

        /// <summary>Records the source reference in a form that can be imported into another prefab.</summary>
        /// <param name="value">Source field reference.</param>
        /// <param name="root">Root of the configuration being exported.</param>
        /// <returns>Asset link, local path or external reference to resolve during import.</returns>
        internal static ObjectPresetLink Capture(UnityEngine.Object value, Transform root)
        {
            ObjectPresetLink link = new ObjectPresetLink();
            if (value == null)
                return link;
            Transform transform = value is GameObject gameObject ? gameObject.transform : value is Component component ? component.transform : null;
            // Record child paths and file IDs for references inside the source.
            if (transform != null && root != null && transform.IsChildOf(root))
            {
                link.Local = true;
                link.Path = AnimationUtility.CalculateTransformPath(transform, root);
                link.TypeName = value.GetType().AssemblyQualifiedName;
                link.FileId = ObjectWorkspaceTarget.FileId(value);
                link.SourceGuid = PrefabGuid(root);
                if (value is Component local)
                {
                    Component[] siblings = transform.GetComponents(value.GetType());
                    link.Index = Array.IndexOf(siblings, local);
                    link.Count = siblings.Length;
                }
                return link;
            }
            if (EditorUtility.IsPersistent(value))
            {
                link.Asset = value;
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(value, out link.SourceGuid, out link.FileId);
                link.TypeName = value.GetType().AssemblyQualifiedName;
            }
            else
            {
                link.External = true;
                link.TypeName = value.GetType().AssemblyQualifiedName;
                link.Label = value.name;
                link.SourceGuid = GlobalObjectId.GetGlobalObjectIdSlow(value).ToString();
            }
            return link;
        }

        #endregion

        #region Resolution

        /// <summary>Returns the shared asset or looks for the saved local reference in this prefab.</summary>
        /// <param name="root">Destination configuration root.</param>
        /// <returns>The matching object, asset, or null for a slot requiring a choice.</returns>
        internal UnityEngine.Object Resolve(Transform root)
        {
            if (!Local)
                return External ? null : Asset;
            if (root == null)
                return null;
            // File IDs survive reordering when importing back into the same prefab.
            if (FileId != 0 && PrefabGuid(root) == SourceGuid)
                foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                {
                    if (ObjectWorkspaceTarget.FileId(child.gameObject) == FileId)
                        return child.gameObject;
                    foreach (Component component in child.GetComponents<Component>())
                        if (component != null && ObjectWorkspaceTarget.FileId(component) == FileId)
                            return component;
                }
            Transform selected = ObjectPresetHierarchy.Find(root, Path);
            return ResolveAt(selected);
        }

        /// <summary>Checks the mapped object's component type, count and index.</summary>
        /// <param name="selected">Mapped destination transform.</param>
        /// <returns>The matching reference, or null for an ambiguous component count.</returns>
        internal UnityEngine.Object ResolveAt(Transform selected)
        {
            if (selected == null || string.IsNullOrEmpty(TypeName) || Type.GetType(TypeName, false) is not Type type)
                return null;
            if (type == typeof(GameObject))
                return selected.gameObject;
            Component[] components = selected.GetComponents(type);
            return components.Length == Count && Index >= 0 && Index < components.Length ? components[Index] : null;
        }

        /// <summary>Gets the prefab GUID from the asset or open stage that owns this root.</summary>
        /// <param name="root">Prefab object used for local references.</param>
        /// <returns>Prefab GUID, or an empty string for a temporary sample.</returns>
        private static string PrefabGuid(Transform root)
        {
            string path = PrefabStageUtility.GetPrefabStage(root.gameObject)?.assetPath ?? AssetDatabase.GetAssetPath(root.gameObject);
            return AssetDatabase.AssetPathToGUID(path);
        }

        #endregion

        #endregion
    }
}
