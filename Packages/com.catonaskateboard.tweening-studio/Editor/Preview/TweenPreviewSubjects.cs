using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.TweeningStudio.Editor
{
    /// <summary>Finds preview prefabs from a preset's saved hierarchy bindings.</summary>
    internal static class TweenPreviewSubjects
    {
        #region Methods

        /// <summary>Collects the child paths and RectTransforms needed by a tween.</summary>
        /// <param name="preset">Preset to preview.</param>
        /// <returns>Relative paths mapped to whether they require a RectTransform.</returns>
        internal static Dictionary<string, bool> Requirements(TweenPreset preset)
        {
            Dictionary<string, bool> paths = new Dictionary<string, bool>(StringComparer.Ordinal);
            if (preset?.Tracks == null)
                return paths;
            foreach (TweenTrack track in preset.Tracks)
            {
                string path = TweenPreset.HierarchyPath(track?.Slot);
                bool needsRect = track != null && !track.PoseOnly && track.Space == TweenSpace.Anchored;
                if (path != null && (path.Length > 0 || needsRect))
                    paths[path] = needsRect || paths.GetValueOrDefault(path);
            }
            return paths;
        }

        /// <summary>Finds project prefab assets that can resolve every required target.</summary>
        /// <param name="paths">Required paths and whether each target needs a RectTransform.</param>
        /// <returns>Compatible prefabs in project path order.</returns>
        internal static GameObject[] Find(Dictionary<string, bool> paths)
        {
            if (paths.Count == 0)
                return Array.Empty<GameObject>();
            string[] assetPaths = Array.ConvertAll(AssetDatabase.FindAssets("t:Prefab", new[] { "Assets", "Packages" }),
                AssetDatabase.GUIDToAssetPath);
            Array.Sort(assetPaths, StringComparer.Ordinal);
            List<GameObject> matches = new List<GameObject>();
            foreach (string path in assetPaths)
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab != null && Matches(prefab.transform, paths))
                    matches.Add(prefab);
            }
            return matches.ToArray();
        }

        /// <summary>Checks whether a candidate can resolve the preset's hierarchy bindings.</summary>
        /// <param name="root">Root of the prefab or scene instance.</param>
        /// <param name="paths">Required paths and whether each target needs a RectTransform.</param>
        /// <returns>True when all required transforms resolve uniquely in the required space.</returns>
        internal static bool Matches(Transform root, Dictionary<string, bool> paths)
        {
            foreach (KeyValuePair<string, bool> path in paths)
            {
                Transform target = TweenPreset.ResolveHierarchy(root, path.Key);
                if (target == null || path.Value && target is not RectTransform)
                    return false;
            }
            return true;
        }

        #endregion
    }
}
