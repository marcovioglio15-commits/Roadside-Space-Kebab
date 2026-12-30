using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.StudioColors.Editor
{
    /// <summary>Lists unambiguous relative paths in a prefab or scene hierarchy.</summary>
    public static class StudioHierarchyMenu
    {
        #region Methods

        /// <summary>Adds hierarchical choices to a menu without accepting ambiguous names.</summary>
        /// <param name="menu">Menu receiving the paths.</param>
        /// <param name="root">Hierarchy to browse.</param>
        /// <param name="prefix">Optional submenu prefix, including its trailing slash.</param>
        /// <param name="current">Current path. The root has an empty path.</param>
        /// <param name="select">Action receiving a valid path.</param>
        /// <param name="include">Optional filter for the available transforms.</param>
        public static void AddPaths(GenericMenu menu, Transform root, string prefix, string current, Action<string> select,
            Predicate<Transform> include = null)
        {
            Transform[] branches = root.GetComponentsInChildren<Transform>(true);
            Dictionary<string, int> occurrences = new Dictionary<string, int>(StringComparer.Ordinal);
            string[] paths = new string[branches.Length];
            for (int index = 0; index < branches.Length; index++)
            {
                string path = AnimationUtility.CalculateTransformPath(branches[index], root);
                paths[index] = path;
                occurrences.TryGetValue(path, out int count);
                occurrences[path] = count + 1;
            }
            for (int index = 0; index < branches.Length; index++)
            {
                Transform branch = branches[index];
                string path = paths[index];
                if (include != null && !include(branch))
                    continue;
                string label = prefix + (path.Length == 0 ? "Root" : "Hierarchy/" + path);
                if (occurrences[path] != 1 || path.Length > 0 && root.Find(path) != branch)
                    menu.AddDisabledItem(new GUIContent(label + " (ambiguous name)"));
                else
                    menu.AddItem(new GUIContent(label), current == path, () => select(path));
            }
        }

        #endregion
    }
}
