using System;
using UnityEngine;

namespace CatOnASkateboard.TweeningStudio
{
    /// <summary>One local rotation or scale change while a spline waits at a point.</summary>
    [Serializable]
    public struct TweenPoseStep
    {
        [Tooltip("Seconds used to reach the new pose while position stays fixed.")]
        public float Duration;
        [Tooltip("Seconds to hold the finished pose before the next step or departure.")]
        public float Wait;
        [Tooltip("How quickly the pose changes over the step.")]
        public TweenPoseEase Easing;
        [Tooltip("Change local rotation in this step.")]
        public bool Rotate;
        [Tooltip("Local Euler angles to reach, in degrees.")]
        public Vector3 Rotation;
        [Tooltip("Turn by the shortest path or in the chosen direction around each changing local axis.")]
        public TweenPoseTurn Turn;
        [Tooltip("Change local scale in this step.")]
        public bool Resize;
        [Tooltip("Local scale to reach.")]
        public Vector3 Scale;

        #region Methods

        /// <summary>Checks step timing and the values for each enabled property.</summary>
        /// <returns>True when the step can be sampled.</returns>
        internal bool IsValid() => float.IsFinite(Duration) && Duration >= 0f && float.IsFinite(Wait) && Wait >= 0f
            && Easing is >= TweenPoseEase.Linear and <= TweenPoseEase.EaseOut && (Rotate || Resize)
            && (!Rotate || TweenSampler.Finite(Rotation) && Turn is >= TweenPoseTurn.ShortestPath and <= TweenPoseTurn.Counterclockwise)
            && (!Resize || TweenSampler.Finite(Scale));

        #endregion
    }

    /// <summary>Interpolation curves for a stationary pose step.</summary>
    public enum TweenPoseEase { Linear, SmoothStep, EaseIn, EaseOut }

    /// <summary>Rotation policies for a stationary pose step.</summary>
    public enum TweenPoseTurn { ShortestPath, Clockwise, Counterclockwise }
}
