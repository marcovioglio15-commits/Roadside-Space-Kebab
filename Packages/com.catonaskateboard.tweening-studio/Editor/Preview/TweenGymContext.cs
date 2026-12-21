using System;
using UnityEngine;

namespace CatOnASkateboard.TweeningStudio.Editor
{
    /// <summary>Saves prefab placement and bindings for an editor preview.</summary>
    internal sealed class TweenGymContext : ScriptableObject
    {
        #region Fields

        [Header("Gym")]
        [Tooltip("Prefab animated as Root. Leave empty to use the gym target.")]
        public GameObject SubjectPrefab;
        [Tooltip("Prefabs and their positions in the preview gym.")]
        public TweenGymObject[] Objects = Array.Empty<TweenGymObject>();

        #endregion
    }
}
