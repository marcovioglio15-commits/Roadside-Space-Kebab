using System;
using UnityEngine;

namespace CatOnASkateboard.TweeningStudio
{
    /// <summary>Animates one property on a target supplied by the caller.</summary>
    [Serializable]
    public sealed class TweenTrack
    {
        #region Fields

        [Tooltip("Binding slot supplied by the caller. Root uses its main target.")]
        public string Slot = TweenPreset.Root;
        [Tooltip("Transform property to animate.")]
        public TweenChannel Channel;
        [Tooltip("Space used to read and write the target. Anchored needs a RectTransform. Scale is always local.")]
        public TweenSpace Space;
        [Tooltip("Only these axes receive animated values.")]
        public TweenAxes Axes = TweenAxes.XYZ;
        [Tooltip("Add position or rotation to the starting pose, or multiply the starting scale.")]
        public bool Relative;
        [Tooltip("Quaternion takes the shortest turn. Euler keeps signed angles and full turns.")]
        public TweenRotation Rotation;
        [Tooltip("Ordered keys sampled over the preset's duration.")]
        public TweenKey[] Keys = Array.Empty<TweenKey>();
        [Tooltip("Optional spatial path with independent arrival times for position tracks.")]
        public TweenSpline Spline;
        [Tooltip("Play a single point's rotation and scale while leaving the target's position untouched.")]
        public bool PoseOnly;

        /// <summary>Whether this track samples a spatial path.</summary>
        public bool HasSpline => Channel == TweenChannel.Position && Spline?.Points != null && Spline.Points.Length > 0;
        /// <summary>Axes written by this track, including the Everything value saved by older editors.</summary>
        public TweenAxes EnabledAxes => (int)Axes == -1 ? TweenAxes.XYZ : Axes;

        #endregion
    }
}
