using UnityEngine;

namespace CatOnASkateboard.TweeningStudio
{
    /// <summary>Evaluates tween tracks for the editor and runtime using the same interpolation.</summary>
    public static class TweenSampler
    {
        #region Methods

        /// <summary>Samples a vector track in its authored coordinates.</summary>
        /// <param name="track">Validated track with ordered keys.</param>
        /// <param name="time">Time in seconds from the start of the tween.</param>
        /// <returns>The interpolated value or the nearest endpoint outside the track.</returns>
        public static Vector3 Sample(TweenTrack track, float time)
        {
            if (track.HasSpline)
                return track.Spline.Sample(time);
            Segment(track.Keys, time, out TweenKey start, out TweenKey end, out float fraction);
            if (track.Channel == TweenChannel.Rotation && track.Rotation == TweenRotation.Quaternion)
                return Rotation(start, end, fraction).eulerAngles;
            return Vector(start, end, fraction);
        }

        /// <summary>Samples a rotation without round-tripping a quaternion through Euler angles.</summary>
        /// <param name="track">Validated rotation track.</param>
        /// <param name="time">Time in seconds from the start of the tween.</param>
        /// <returns>Interpolated orientation in track space.</returns>
        internal static Quaternion SampleRotation(TweenTrack track, float time)
        {
            Segment(track.Keys, time, out TweenKey start, out TweenKey end, out float fraction);
            return Rotation(start, end, fraction);
        }

        /// <summary>Checks whether all vector components are finite.</summary>
        /// <param name="value">Value read from a key or handle.</param>
        /// <returns>True when the vector contains neither infinity nor NaN.</returns>
        internal static bool Finite(Vector3 value) => float.IsFinite(value.x) && float.IsFinite(value.y) && float.IsFinite(value.z);

        /// <summary>Finds the keys that enclose the requested time.</summary>
        /// <param name="keys">Keys in ascending order.</param>
        /// <param name="time">Requested sample time.</param>
        /// <param name="start">Key at or before the sample.</param>
        /// <param name="end">Key after the sample, or the same key at an endpoint.</param>
        /// <param name="fraction">Time as a fraction of this segment.</param>
        private static void Segment(TweenKey[] keys, float time, out TweenKey start, out TweenKey end, out float fraction)
        {
            int low = 0;
            int high = keys.Length - 1;
            while (low < high)
            {
                int middle = low + (high - low + 1) / 2;
                if (keys[middle].Time <= time)
                    low = middle;
                else
                    high = middle - 1;
            }
            start = keys[low];
            end = time <= start.Time || low == keys.Length - 1 ? start : keys[low + 1];
            fraction = end.Time > start.Time ? (time - start.Time) / (end.Time - start.Time) : 0f;
        }

        /// <summary>Evaluates the outgoing vector segment using its interpolation.</summary>
        /// <param name="start">Segment's start key.</param>
        /// <param name="end">Segment's end key.</param>
        /// <param name="t">Time fraction between zero and one.</param>
        /// <returns>Vector at this fraction of the segment.</returns>
        private static Vector3 Vector(TweenKey start, TweenKey end, float t)
        {
            if (start.Interpolation == TweenInterpolation.Step || t == 0f)
                return start.Value;
            if (start.Interpolation == TweenInterpolation.Linear)
                return Vector3.LerpUnclamped(start.Value, end.Value, t);
            float seconds = end.Time - start.Time;
            float square = t * t;
            float cube = square * t;
            return (2f * cube - 3f * square + 1f) * start.Value
                + (cube - 2f * square + t) * seconds * start.OutTangent
                + (3f * square - 2f * cube) * end.Value
                + (cube - square) * seconds * end.InTangent;
        }

        /// <summary>Interpolates orientations along the shortest arc.</summary>
        /// <param name="start">Segment's start key.</param>
        /// <param name="end">Segment's end key.</param>
        /// <param name="t">Time fraction between zero and one.</param>
        /// <returns>Orientation at this fraction of the segment.</returns>
        private static Quaternion Rotation(TweenKey start, TweenKey end, float t)
        {
            Quaternion from = Quaternion.Euler(start.Value);
            if (start.Interpolation == TweenInterpolation.Step || t == 0f)
                return from;
            if (start.Interpolation == TweenInterpolation.Cubic)
                t = Mathf.SmoothStep(0f, 1f, t);
            return Quaternion.SlerpUnclamped(from, Quaternion.Euler(end.Value), t);
        }

        #endregion
    }
}
