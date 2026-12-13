using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Finds prefab children by name for preset import when each path segment is unique.</summary>
    internal static class ObjectPresetHierarchy
    {
        #region Methods

        #region Paths

        /// <summary>Walks a named child path from the given root.</summary>
        /// <param name="root">Configuration root.</param>
        /// <param name="path">Slash-separated child names, or empty for the root.</param>
        /// <returns>Matching transform, or null if a segment is missing or ambiguous.</returns>
        internal static Transform Find(Transform root, string path)
        {
            if (root == null || path == null)
                return null;
            if (path.Length == 0)
                return root;
            Transform current = root;
            // Each path segment must pick one child at the current level.
            foreach (string segment in path.Split('/'))
            {
                Transform selected = null;
                foreach (Transform child in current)
                    if (string.Equals(child.name, segment, StringComparison.Ordinal))
                    {
                        if (selected != null)
                            return null;
                        selected = child;
                    }
                if (selected == null)
                    return null;
                current = selected;
            }
            return current;
        }

        #endregion

        #endregion
    }
}
