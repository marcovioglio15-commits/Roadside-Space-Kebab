using System;
using UnityEngine;

namespace CatOnASkateboard.TweeningStudio.Editor
{
    /// <summary>Places a prefab in the gym and optionally binds its root or a child.</summary>
    [Serializable]
    internal sealed class TweenGymObject
    {
        #region Fields

        [Tooltip("Prefab shown for this entry.")]
        public GameObject Prefab;
        [Tooltip("Optional target slot. Use Root to replace the gym's demo target.")]
        public string Slot = string.Empty;
        [Tooltip("Optional transform path below this prefab's root.")]
        public string Path = string.Empty;
        [Tooltip("Position of the prefab root in the gym.")]
        public Vector3 Position;
        [Tooltip("Rotation of the prefab root in degrees.")]
        public Vector3 Rotation;
        [Tooltip("Local scale of the prefab root in the gym.")]
        public Vector3 Scale = Vector3.one;

        #endregion
    }
}
