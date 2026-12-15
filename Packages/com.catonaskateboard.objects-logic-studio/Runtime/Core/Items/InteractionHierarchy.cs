using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Checks which branches are enabled inside an item or staged prefab.</summary>
    public static class InteractionHierarchy
    {
        #region Methods
        #region Activation

        /// <summary>Reads local activation from the branch up to the supplied root.</summary>
        /// <param name="branch">Branch whose local activation is inspected.</param>
        /// <param name="root">Owner boundary, which may be inactive during validation.</param>
        /// <returns>True when every descendant is locally active and belongs to the root.</returns>
        public static bool ActiveWithin(Transform branch, Transform root)
        {
            // Stop before checking the root so staging can keep the whole prefab inactive.
            while (branch != null && branch != root)
            {
                if (!branch.gameObject.activeSelf)
                    return false;
                branch = branch.parent;
            }
            return root != null && branch == root;
        }

        #endregion
        #endregion
    }
}
