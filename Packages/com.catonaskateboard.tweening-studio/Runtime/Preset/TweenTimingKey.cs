using System;
using UnityEngine;

namespace CatOnASkateboard.TweeningStudio
{
    /// <summary>Assigns an arrival time to a location on a position spline.</summary>
    [Serializable]
    public struct TweenTimingKey
    {
        [Tooltip("Arrival time in seconds.")]
        public float Time;
        [Tooltip("Seconds to hold this position before continuing toward the next arrival.")]
        [Min(0f)]
        public float Wait;
        [Tooltip("Location along the spline, independent of the number of control points.")]
        public float Location;
    }
}
