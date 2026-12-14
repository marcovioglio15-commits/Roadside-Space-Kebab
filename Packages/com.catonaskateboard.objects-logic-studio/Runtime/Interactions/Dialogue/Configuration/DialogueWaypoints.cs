using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Stores points that an arrow must pass through when its route changes.</summary>
    [Serializable]
    public struct DialogueWaypoints
    {
        [Tooltip("Keep the arrow's edited points and show those points as the route handles.")]
        public bool Edited;
        [Tooltip("Fixed points along the arrow, in graph coordinates and source-to-target order.")]
        public Vector2[] Points;
    }
}
