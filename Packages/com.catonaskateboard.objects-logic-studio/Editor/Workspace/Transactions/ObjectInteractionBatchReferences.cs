using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Finds project links that would outlive an interaction removed from another asset.</summary>
    internal static class ObjectInteractionBatchReferences
    {
        #region Methods
        #region Discovery

        /// <summary>Checks only prefab, scene and settings assets with a dependency on selected prefabs.</summary>
        /// <param name="selected">Exact removal destinations.</param>
        /// <returns>First external reference or unresolved dependency for each blocked prefab.</returns>
        internal static Dictionary<string, string> Find(IEnumerable<ObjectInteractionBatch.Row> selected)
        {
            Dictionary<string, HashSet<long>> targets = new Dictionary<string, HashSet<long>>(StringComparer.Ordinal);
            foreach (ObjectInteractionBatch.Row row in selected)
            {
                if (!targets.TryGetValue(row.Path, out HashSet<long> ids))
                {
                    ids = new HashSet<long>();
                    targets.Add(row.Path, ids);
                }
                ids.Add(row.OwnerId);
            }
            Dictionary<string, string> blocked = new Dictionary<string, string>(StringComparer.Ordinal);
            if (targets.Count == 0)
                return blocked;
            List<string> candidates = new List<string>();
            foreach (string asset in AssetDatabase.GetAllAssetPaths())
            {
                string extension = Path.GetExtension(asset);
                if (!asset.StartsWith("Assets/", StringComparison.Ordinal) || extension is not (".prefab" or ".unity" or ".asset"))
                    continue;
                candidates.Clear();
                foreach (string dependency in AssetDatabase.GetDependencies(asset, false))
                    if (dependency != asset && targets.ContainsKey(dependency) && !blocked.ContainsKey(dependency))
                        candidates.Add(dependency);
                if (candidates.Count == 0)
                    continue;
                // Open preview scenes only when their asset dependency can refer to a removed component.
                try
                {
                    switch (extension)
                    {
                        case ".prefab":
                            Inspect(AssetDatabase.LoadAssetAtPath<GameObject>(asset), asset, candidates, targets, blocked);
                            break;
                        case ".unity":
                            InspectScene(asset, candidates, targets, blocked);
                            break;
                        default:
                            foreach (UnityEngine.Object source in AssetDatabase.LoadAllAssetsAtPath(asset))
                                if (source is ScriptableObject)
                                    Inspect(source, asset, candidates, targets, blocked);
                            break;
                    }
                }
                catch (Exception exception)
                {
                    foreach (string path in candidates)
                        blocked.TryAdd(path, "Could not check references in " + asset + ". " + exception.Message);
                }
            }
            return blocked;
        }

        /// <summary>Reads an already open scene or an isolated preview without saving it.</summary>
        /// <param name="asset">Scene file referring to the selected prefab.</param>
        /// <param name="candidates">Selected prefab paths used by this asset.</param>
        /// <param name="targets">Exact IDs selected for removal.</param>
        /// <param name="blocked">Receives the first dependent asset for each prefab.</param>
        private static void InspectScene(string asset, List<string> candidates, Dictionary<string, HashSet<long>> targets, Dictionary<string, string> blocked)
        {
            Scene scene = SceneManager.GetSceneByPath(asset);
            bool preview = !scene.IsValid() || !scene.isLoaded;
            if (preview)
                scene = EditorSceneManager.OpenPreviewScene(asset);
            try
            {
                foreach (GameObject root in scene.GetRootGameObjects())
                    Inspect(root, asset, candidates, targets, blocked);
            }
            finally
            {
                if (preview && scene.IsValid())
                    EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        /// <summary>Reads serialized references from a prefab, scene root or settings asset.</summary>
        /// <param name="source">Asset or object hierarchy to inspect.</param>
        /// <param name="asset">Owning project path for diagnostics.</param>
        /// <param name="candidates">Selected prefab dependencies of this source.</param>
        /// <param name="targets">Exact IDs selected for deletion.</param>
        /// <param name="blocked">Receives a reason the dependent asset prevents removal.</param>
        private static void Inspect(UnityEngine.Object source, string asset, List<string> candidates,
            Dictionary<string, HashSet<long>> targets, Dictionary<string, string> blocked)
        {
            if (source is GameObject root)
            {
                foreach (Component component in root.GetComponentsInChildren<Component>(true))
                    if (component != null && component is not Transform)
                        Inspect(component, asset, candidates, targets, blocked);
                return;
            }
            if (source == null)
                return;
            using SerializedObject data = new SerializedObject(source);
            using SerializedProperty property = data.GetIterator();
            // Prefab ownership links disappear with their instance component. Only gameplay fields can outlive it.
            while (property.Next(true))
                if (property.propertyType == SerializedPropertyType.ObjectReference
                    && property.propertyPath is not ("m_CorrespondingSourceObject" or "m_PrefabInstance" or "m_PrefabAsset")
                    && property.objectReferenceValue is ObjectInteraction reference && reference != null)
                {
                    // Resolve inherited components to the exact source asset before comparing IDs.
                    string referencePath = AssetDatabase.GetAssetPath(reference);
                    foreach (string path in candidates)
                    {
                        if (blocked.ContainsKey(path))
                            continue;
                        ObjectInteraction original = referencePath == path ? reference : PrefabUtility.GetCorrespondingObjectFromSourceAtPath(reference, path);
                        if (original != null && targets[path].Contains(ObjectWorkspaceTarget.FileId(original)))
                            blocked.Add(path, asset + " uses " + reference.InteractionName + " in " + source.name + " (" + property.propertyPath + ").");
                    }
                }
        }

        #endregion
        #endregion
    }
}
