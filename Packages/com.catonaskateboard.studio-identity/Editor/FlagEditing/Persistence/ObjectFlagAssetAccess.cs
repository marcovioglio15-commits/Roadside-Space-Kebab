using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatOnASkateboard.StudioIdentity.Editor
{
    /// <summary>Opens assets and scenes for the flag scan and saves requested edits.</summary>
    internal static class ObjectFlagAssetAccess
    {
        #region Methods
        #region Loading

        /// <summary>Visits the owners at one path and saves changes when writing is enabled.</summary>
        /// <param name="path">Project asset or scene path.</param>
        /// <param name="visit">Callback that returns true when it changes the owner.</param>
        /// <param name="write">Whether to save changes made by the callback.</param>
        internal static void Visit(string path, Func<UnityEngine.Object, bool> visit, bool write = false)
        {
            if (path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase))
            {
                Scene scene = SceneManager.GetSceneByPath(path);
                bool opened = !scene.IsValid() || !scene.isLoaded;
                // Read closed scenes in preview mode. Open them additively when an edit must be saved.
                if (opened)
                    scene = write ? EditorSceneManager.OpenScene(path, OpenSceneMode.Additive) : EditorSceneManager.OpenPreviewScene(path);
                try
                {
                    bool changed = false;
                    foreach (GameObject root in scene.GetRootGameObjects())
                        changed |= VisitHierarchy(root, visit);
                    if (write && changed)
                    {
                        EditorSceneManager.MarkSceneDirty(scene);
                        if (opened && !EditorSceneManager.SaveScene(scene))
                            throw new InvalidOperationException("Could not save scene: " + path);
                    }
                }
                finally
                {
                    // Leave scenes that were already open in the current setup.
                    if (opened)
                        if (write)
                            EditorSceneManager.CloseScene(scene, true);
                        else
                            EditorSceneManager.ClosePreviewScene(scene);
                }
                return;
            }

            // Scan prefab components directly, including inactive children.
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab != null)
            {
                if (VisitHierarchy(prefab, visit) && write)
                {
                    PrefabUtility.SavePrefabAsset(prefab, out bool saved);
                    if (!saved)
                        throw new InvalidOperationException("Could not save prefab: " + path);
                }
                return;
            }
            foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
                if (asset != null && asset is not MonoScript && visit(asset) && write)
                    Save(asset);
        }

        /// <summary>Saves a changed asset and reports when Unity leaves it dirty.</summary>
        /// <param name="asset">Asset or subasset edited by the flag tool.</param>
        internal static void Save(UnityEngine.Object asset)
        {
            AssetDatabase.SaveAssetIfDirty(asset);
            if (EditorUtility.IsDirty(asset))
                throw new System.IO.IOException("Unity could not save: " + AssetDatabase.GetAssetPath(asset));
        }

        /// <summary>Visits components that can hold references in a prefab or scene object.</summary>
        /// <param name="root">Loaded prefab or scene root.</param>
        /// <param name="visit">Callback run on each component except transforms.</param>
        /// <returns>True when any component changed.</returns>
        private static bool VisitHierarchy(GameObject root, Func<UnityEngine.Object, bool> visit)
        {
            bool changed = false;
            foreach (Component component in root.GetComponentsInChildren<Component>(true))
                if (component != null && component is not Transform)
                    changed |= visit(component);
            return changed;
        }

        /// <summary>Gets the owner ID used to reopen a scanned field.</summary>
        /// <param name="owner">Loaded asset or scene component.</param>
        /// <returns>The file and prefab IDs, or a live ID for an unsaved object.</returns>
        internal static string Id(UnityEngine.Object owner)
        {
            // The prefab instance ID distinguishes copies of a component with the same source ID.
            GlobalObjectId identity = GlobalObjectId.GetGlobalObjectIdSlow(owner);
            return identity.targetObjectId != 0 ? identity.targetObjectId + ":" + identity.targetPrefabId
                : "live:" + EntityId.ToULong(owner.GetEntityId());
        }

        /// <summary>Checks version-control edit access and the file's read-only flag.</summary>
        /// <param name="path">Project-relative asset path.</param>
        /// <returns>True when the asset can be changed.</returns>
        internal static bool Writable(string path)
        {
            return AssetDatabase.IsOpenForEdit(path, StatusQueryOptions.ForceUpdate)
                && System.IO.File.Exists(path)
                && (System.IO.File.GetAttributes(path) & System.IO.FileAttributes.ReadOnly) == 0;
        }

        #endregion
        #endregion
    }
}
