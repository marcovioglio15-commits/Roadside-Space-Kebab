using System;
using CatOnASkateboard.PlayerStudio;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Lets a Day Flow plan find a scene card by object path and card ID.</summary>
    [Serializable]
    public sealed class SceneInteractionReference
    {
        #region Fields

        [Tooltip("Path from the scene root to the object that owns the card. Names along the path must be unique among siblings.")]
        public string Path = string.Empty;
        [Tooltip("Card to find on the scene object at that path.")]
        public LocalInteractionReference Interaction = new LocalInteractionReference();

        #endregion

        #region Properties

        /// <summary>True if the plan has both an object path and a card selection.</summary>
        public bool IsValid => !string.IsNullOrWhiteSpace(Path) && Interaction is { IsValid: true };

        #endregion

        #region Methods
        #region Resolution

        /// <summary>Looks for the card when Day Flow enters the selected scene.</summary>
        /// <param name="scene">Loaded gameplay scene that owns the object.</param>
        /// <returns>Matching card, or null if the path or card cannot be found uniquely.</returns>
        public ObjectInteraction Resolve(Scene scene)
        {
            if (!IsValid || !scene.IsValid() || !scene.isLoaded)
                return null;
            int separator = Path.IndexOf('/');
            string rootName = separator < 0 ? Path : Path.Substring(0, separator);
            Transform root = null;
            // Stop if two scene roots have the same saved name.
            foreach (GameObject candidate in scene.GetRootGameObjects())
                if (candidate.name == rootName)
                {
                    if (root != null)
                        return null;
                    root = candidate.transform;
                }
            Transform target = PlayerHierarchy.Resolve(root, separator < 0 ? string.Empty : Path.Substring(separator + 1));
            return target != null ? Interaction.Resolve(target.gameObject) : null;
        }

        #endregion
        #endregion
    }
}
