using CatOnASkateboard.StudioIdentity.Editor;
using CatOnASkateboard.StudioIdentity;
using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Saves a Hover Observer with references to its own player prefab.</summary>
    internal static class ObjectObserverAssets
    {
        #region Methods

        #region Persistence

        /// <summary>Updates the player prefab from the open Prefab Stage or a temporary edit.</summary>
        /// <param name="camera">Camera this observer will use.</param>
        /// <param name="player">Player object in the same prefab.</param>
        /// <param name="flag">Flag to assign to the player.</param>
        /// <param name="existing">Observer to update, if already present.</param>
        /// <returns>The observer on the saved prefab asset.</returns>
        internal static HoverObserver Apply(Camera camera, GameObject player, ObjectFlag flag, HoverObserver existing)
        {
            // Use the open stage so saving includes any edits already made there.
            string path = AssetDatabase.GetAssetPath(player);
            PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
            bool opened = stage != null && stage.assetPath == path;
            GameObject root = opened ? stage.prefabContentsRoot : PrefabUtility.LoadPrefabContents(path);
            try
            {
                // Map the asset references into the hierarchy being edited.
                Camera view = Resolve<Camera>(root, camera);
                GameObject target = Resolve<GameObject>(root, player);
                HoverObserver observer = existing != null ? Resolve<HoverObserver>(root, existing) : null;
                if (view == null || target == null || existing != null && observer == null)
                    throw new InvalidOperationException("The observer prefab hierarchy changed. Discard and select its current camera and player.");
                if (opened)
                    observer = HoverAuthoring.SetupObserver(view, target, flag, observer);
                else
                {
                    // Save directly because Unity unloads these temporary contents after Apply.
                    ObjectIdentityAuthoring.EnsureFlag(target, flag, false);
                    if (observer == null)
                        observer = view.GetComponent<HoverObserver>();
                    if (observer == null)
                        observer = view.gameObject.AddComponent<HoverObserver>();
                    using (SerializedObject data = new SerializedObject(observer))
                    {
                        data.FindProperty("view").objectReferenceValue = view;
                        data.FindProperty("playerFlag").objectReferenceValue = flag;
                        data.ApplyModifiedPropertiesWithoutUndo();
                    }
                }
                if (opened)
                    ObjectAuthoringSave.Save(root);
                else
                {
                    PrefabUtility.SaveAsPrefabAsset(root, path, out bool saved);
                    if (!saved)
                        throw new InvalidOperationException("The observer prefab could not be saved.");
                }
                // Return the saved component by ID, even when children share a name.
                GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Camera savedView = Resolve<Camera>(asset, camera);
                if (existing != null)
                    return Resolve<HoverObserver>(asset, existing);
                return savedView != null ? savedView.GetComponent<HoverObserver>() : null;
            }
            finally
            {
                if (!opened)
                    PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>Finds the object or component with the same prefab file ID.</summary>
        /// <typeparam name="T">Type of object or component to find.</typeparam>
        /// <param name="root">Loaded prefab root.</param>
        /// <param name="source">Asset object whose ID is used for the search.</param>
        /// <returns>The matching reference under the root, or null if absent.</returns>
        private static T Resolve<T>(GameObject root, UnityEngine.Object source) where T : UnityEngine.Object
        {
            long identity = ObjectWorkspaceTarget.FileId(source);
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                if (typeof(T) == typeof(GameObject) && ObjectWorkspaceTarget.FileId(child.gameObject) == identity)
                    return child.gameObject as T;
                foreach (Component component in child.GetComponents<Component>())
                    if (component is T result && ObjectWorkspaceTarget.FileId(result) == identity)
                        return result;
            }
            return null;
        }

        #endregion

        #endregion
    }
}
