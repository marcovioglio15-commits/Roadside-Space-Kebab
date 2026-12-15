using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Finds tool and animation targets using names saved in presets.</summary>
    public static class PlayerHierarchy
    {
        #region Methods

        #region Resolution

        /// <summary>Walks a saved child path when preparing the tool.</summary>
        /// <param name="model">Bound model root.</param>
        /// <param name="path">Relative child path, or empty for the model.</param>
        /// <returns>The target transform, or null if a path segment is missing or ambiguous.</returns>
        public static Transform Resolve(Transform model, string path)
        {
            if (model == null || string.IsNullOrEmpty(path))
                return model;
            foreach (string segment in path.Split('/'))
            {
                // Require a single child with this name so sibling order cannot change the target.
                Transform match = null;
                for (int index = 0; index < model.childCount; index++)
                    if (model.GetChild(index).name == segment)
                    {
                        if (match != null)
                            return null;
                        match = model.GetChild(index);
                    }
                if (match == null)
                    return null;
                model = match;
            }
            return model;
        }

        #endregion

        #endregion
    }
}
