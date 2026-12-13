using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Finds prefab children by index after Prefab Mode reopens and checks for hierarchy changes.</summary>
    internal static class HoverHierarchy
    {
        #region Methods

        #region Routes

        /// <summary>Stores the child index at each level from the owning object to the target.</summary>
        /// <param name="root">Owning prefab or interaction transform.</param>
        /// <param name="target">Child to locate, or null when no anchor is assigned.</param>
        /// <returns>An index route, an empty route for the root, or a dash for no valid descendant.</returns>
        internal static string Path(Transform root, Transform target)
        {
            // Indices distinguish children that share a name.
            if (root == null || target == null || !target.IsChildOf(root))
                return "-";
            List<int> indices = new List<int>();
            for (Transform current = target; current != root; current = current.parent)
                indices.Add(current.GetSiblingIndex());
            indices.Reverse();
            return string.Join("/", indices);
        }

        /// <summary>Finds the child at the saved index path.</summary>
        /// <param name="root">Current owner of the hierarchy.</param>
        /// <param name="path">Index path saved by Path.</param>
        /// <returns>The matching transform, or null when the route no longer exists.</returns>
        internal static Transform Resolve(Transform root, string path)
        {
            if (root == null || path == "-")
                return null;
            if (string.IsNullOrEmpty(path))
                return root;
            foreach (string part in path.Split('/'))
            {
                if (!int.TryParse(part, out int index) || index < 0 || index >= root.childCount)
                    return null;
                root = root.GetChild(index);
            }
            return root;
        }

        /// <summary>Records child indices and names so Apply can detect a changed hierarchy.</summary>
        /// <param name="root">Prefab object whose hierarchy belongs to the draft.</param>
        /// <returns>Hierarchy signature based on index paths and names.</returns>
        internal static string Signature(Transform root)
        {
            System.Text.StringBuilder signature = new System.Text.StringBuilder();
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                signature.Append(Path(root, child)).Append(':').Append(child.name.Length).Append(':').Append(child.name).Append(';');
            return signature.ToString();
        }

        #endregion

        #endregion
    }
}
