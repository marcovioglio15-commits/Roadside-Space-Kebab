using System;
using UnityEngine;

namespace CatOnASkateboard.TweeningStudio
{
    /// <summary>One key on a Transform track.</summary>
    [Serializable]
    public struct TweenKey
    {
        #region Fields

        [Tooltip("Seconds after the start of the preset.")]
        public float Time;
        [Tooltip("Position, Euler angles in degrees, or scale at this time.")]
        public Vector3 Value;
        [Tooltip("How the track moves from this key to the next.")]
        public TweenInterpolation Interpolation;
        [Tooltip("Rate entering this key in units per second, used by Cubic segments.")]
        public Vector3 InTangent;
        [Tooltip("Rate leaving this key in units per second, used by Cubic segments.")]
        public Vector3 OutTangent;

        #endregion
    }
}
