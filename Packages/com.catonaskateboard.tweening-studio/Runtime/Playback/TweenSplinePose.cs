using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.TweeningStudio
{
    /// <summary>Samples local rotation and scale from a frozen spline and its arrival times.</summary>
    public sealed class TweenSplinePose
    {
        #region Fields

        private readonly TweenSpline spline;
        /// <summary>Source path used to build this playback snapshot.</summary>
        public TweenSpline Source { get; }
        private readonly PoseKey[] rotation;
        private readonly PoseKey[] scale;

        private struct PoseKey
        {
            public float Start;
            public float End;
            public float Arrival;
            public Vector3 Value;
            public bool Stationary;
            public TweenPoseEase Easing;
            public TweenPoseTurn Turn;
        }

        #endregion

        #region Properties

        /// <summary>Whether this path drives local rotation.</summary>
        public bool HasRotation => rotation.Length > 0;
        /// <summary>Whether this path drives local scale.</summary>
        public bool HasScale => scale.Length > 0;

        #endregion

        #region Methods

        /// <summary>Builds the pose keys and transition ranges used throughout a run.</summary>
        /// <param name="source">Validated spline with optional pose overrides.</param>
        /// <param name="initialPosition">Optional runtime start used by paths that capture the initial position.</param>
        public TweenSplinePose(TweenSpline source, Vector3? initialPosition = null)
        {
            Source = source;
            spline = source.Copy();
            if (initialPosition.HasValue)
                spline.CapturePosition(initialPosition.Value);
            rotation = BuildKeys(spline, true);
            scale = BuildKeys(spline, false);
        }

        /// <summary>Samples position using the same clock as the stationary pose steps.</summary>
        /// <param name="time">Playback time in seconds.</param>
        /// <returns>Position in spline coordinates.</returns>
        public Vector3 SamplePosition(float time) => spline.Sample(time);

        /// <summary>Samples local rotation using the captured orientation before the first override.</summary>
        /// <param name="time">Playback time in seconds.</param>
        /// <param name="initial">Local orientation at capture.</param>
        /// <returns>Sampled local orientation.</returns>
        public Quaternion SampleRotation(float time, Quaternion initial)
        {
            int previous = FindPrevious(rotation, time, out float amount);
            Vector3 angles = previous < 0 ? initial.eulerAngles : rotation[previous].Value;
            Quaternion from = previous < 0 ? initial : Quaternion.Euler(angles);
            if (amount == 0f)
                return from;
            PoseKey next = rotation[previous + 1];
            if (next.Turn == TweenPoseTurn.ShortestPath)
                return Quaternion.Slerp(from, Quaternion.Euler(next.Value), amount);
            bool clockwise = next.Turn == TweenPoseTurn.Clockwise;
            Vector3 delta = new Vector3(Turn(angles.x, next.Value.x, clockwise), Turn(angles.y, next.Value.y, clockwise),
                Turn(angles.z, next.Value.z, clockwise));
            return Quaternion.Euler(angles + delta * amount);
        }

        /// <summary>Samples local scale using the captured scale before the first override.</summary>
        /// <param name="time">Playback time in seconds.</param>
        /// <param name="initial">Local scale at capture.</param>
        /// <returns>Sampled local scale.</returns>
        public Vector3 SampleScale(float time, Vector3 initial)
        {
            int previous = FindPrevious(scale, time, out float amount);
            Vector3 from = previous < 0 ? initial : scale[previous].Value;
            return amount == 0f ? from : Vector3.Lerp(from, scale[previous + 1].Value, amount);
        }

        /// <summary>Finds the last reached key and progress toward the next one.</summary>
        /// <param name="keys">Ordered overrides for one property.</param>
        /// <param name="time">Playback time in seconds.</param>
        /// <param name="amount">Blend toward the next key, or zero during a hold.</param>
        /// <returns>Index of the last reached key, or minus one for the captured pose.</returns>
        private int FindPrevious(PoseKey[] keys, float time, out float amount)
        {
            amount = 0f;
            if (time < spline.Timing[0].Time)
                return -1;
            int low = 0;
            int high = keys.Length;
            while (low < high)
            {
                int middle = low + (high - low) / 2;
                if (keys[middle].Arrival <= time)
                    low = middle + 1;
                else
                    high = middle;
            }
            if (low < keys.Length)
            {
                PoseKey next = keys[low];
                amount = next.Stationary ? Mathf.InverseLerp(next.Start, next.Arrival, time)
                    : Mathf.InverseLerp(next.Start, next.End, spline.PlaybackLocation(time));
                amount = next.Easing switch
                {
                    TweenPoseEase.SmoothStep => Mathf.SmoothStep(0f, 1f, amount),
                    TweenPoseEase.EaseIn => amount * amount,
                    TweenPoseEase.EaseOut => amount * (2f - amount),
                    _ => amount
                };
            }
            return low - 1;
        }

        /// <summary>Compiles each override with a transition that preserves prior authored poses.</summary>
        /// <param name="path">Spline with ordered control points and arrival keys.</param>
        /// <param name="useRotation">Whether to compile rotation or scale.</param>
        /// <returns>Overrides in ascending spline order.</returns>
        private static PoseKey[] BuildKeys(TweenSpline path, bool useRotation)
        {
            TweenSplinePoint[] points = path.Points;
            List<PoseKey> keys = new List<PoseKey>();
            float delay = 0f;
            for (int index = 0; index < points.Length; index++)
            {
                TweenSplinePoint point = points[index];
                float arrival = path.TimeAt(point.Location) + delay;
                if (useRotation ? point.OverrideRotation : point.OverrideScale)
                {
                    TweenPoseTransition transition = useRotation ? point.RotationTransition : point.ScaleTransition;
                    float start = transition switch
                    {
                        TweenPoseTransition.Instant => point.Location,
                        TweenPoseTransition.FromStart => keys.Count == 0 ? 0f : keys[keys.Count - 1].End,
                        _ => points[Math.Max(0, index - 1)].Location
                    };
                    keys.Add(new PoseKey
                    {
                        Start = start, End = point.Location, Arrival = arrival,
                        Value = useRotation ? point.Rotation : point.Scale,
                        Easing = useRotation ? point.RotationEasing : point.ScaleEasing
                    });
                }
                if (point.PoseSteps == null)
                    continue;
                float elapsed = 0f;
                foreach (TweenPoseStep step in point.PoseSteps)
                {
                    if (useRotation ? step.Rotate : step.Resize)
                        keys.Add(new PoseKey
                        {
                            Start = arrival + elapsed, End = point.Location, Arrival = arrival + (elapsed + step.Duration),
                            Value = useRotation ? step.Rotation : step.Scale, Stationary = true, Easing = step.Easing, Turn = step.Turn
                        });
                    elapsed += step.Duration + step.Wait;
                }
                delay += elapsed;
            }
            return keys.ToArray();
        }

        /// <summary>Calculates an axis turn with the requested sign, keeping full saved revolutions.</summary>
        /// <param name="from">Starting local angle in degrees.</param>
        /// <param name="to">Destination local angle in degrees.</param>
        /// <param name="clockwise">Whether to turn in the negative direction.</param>
        /// <returns>Signed degrees of travel.</returns>
        private static float Turn(float from, float to, bool clockwise)
        {
            double delta = (double)to - from;
            double directed = clockwise ? -delta : delta;
            if (directed >= 0d)
                return (float)delta;
            double remainder = -directed % 360d;
            double travel = remainder == 0d ? -directed : -directed + 360d - 2d * remainder;
            return (float)(clockwise ? -travel : travel);
        }

        #endregion
    }
}
