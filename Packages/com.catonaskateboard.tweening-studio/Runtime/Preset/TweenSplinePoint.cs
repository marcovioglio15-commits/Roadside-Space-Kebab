using System;
using UnityEngine;

namespace CatOnASkateboard.TweeningStudio
{
    /// <summary>A point on a transform spline, with Bézier controls and optional local pose overrides.</summary>
    [Serializable]
    public struct TweenSplinePoint
    {
        [Tooltip("Ordered spline coordinate at this point.")]
        public float Location;
        [Tooltip("Position in the track's coordinate space.")]
        public Vector3 Position;
        [Tooltip("Offset from this point to the incoming Bézier control.")]
        public Vector3 Incoming;
        [Tooltip("Offset from this point to the outgoing Bézier control.")]
        public Vector3 Outgoing;
        [Tooltip("Interpolation from this point to the next point.")]
        public TweenInterpolation Interpolation;
        [Tooltip("Set the target's local rotation at this point.")]
        public bool OverrideRotation;
        [Tooltip("Local Euler angles in degrees.")]
        public Vector3 Rotation;
        [Tooltip("When the local rotation starts to change.")]
        public TweenPoseTransition RotationTransition;
        [Tooltip("How the rotation changes while traveling to this point.")]
        public TweenPoseEase RotationEasing;
        [HideInInspector]
        public bool HasRotationValue;
        [Tooltip("Set the target's local scale at this point.")]
        public bool OverrideScale;
        [Tooltip("Local scale reached at this point.")]
        public Vector3 Scale;
        [Tooltip("When the local scale starts to change.")]
        public TweenPoseTransition ScaleTransition;
        [Tooltip("How the scale changes while traveling to this point.")]
        public TweenPoseEase ScaleEasing;
        [HideInInspector]
        public bool HasScaleValue;
        [Tooltip("Ordered rotation and scale steps played at this point before moving on.")]
        public TweenPoseStep[] PoseSteps;

        #region Properties

        /// <summary>Seconds spent in this point's stationary steps and their waits.</summary>
        public float PoseDuration
        {
            get
            {
                float duration = 0f;
                if (PoseSteps != null)
                    foreach (TweenPoseStep step in PoseSteps)
                        duration += step.Duration + step.Wait;
                return duration;
            }
        }

        #endregion
    }
}
