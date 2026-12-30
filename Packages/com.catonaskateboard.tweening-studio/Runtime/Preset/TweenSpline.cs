using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.TweeningStudio
{
    /// <summary>Chooses how the first positional segment starts.</summary>
    public enum TweenSplineStart { Saved, CapturePosition, CaptureContinuousPosition }

    /// <summary>Stores spatial control points separately from arrival times.</summary>
    [Serializable]
    public sealed class TweenSpline
    {
        #region Fields

        [Tooltip("Control points on the path.")]
        public TweenSplinePoint[] Points = Array.Empty<TweenSplinePoint>();
        [Tooltip("Arrival times ordered by both path location and time.")]
        public TweenTimingKey[] Timing = Array.Empty<TweenTimingKey>();
        [Tooltip("Start at the target's position when playback begins. Continuous also rebuilds the first tangent join.")]
        public TweenSplineStart Start;
        private Station[] stations;

        private struct Station
        {
            public float Arrival;
            public float Departure;
            public float Delay;
            public float Location;
        }

        #endregion

        #region Properties

        /// <summary>Whether any point drives local rotation.</summary>
        public bool HasRotationOverrides => Points != null && Array.Exists(Points, point => point.OverrideRotation
            || point.PoseSteps != null && Array.Exists(point.PoseSteps, step => step.Rotate));
        /// <summary>Whether any point drives local scale.</summary>
        public bool HasScaleOverrides => Points != null && Array.Exists(Points, point => point.OverrideScale
            || point.PoseSteps != null && Array.Exists(point.PoseSteps, step => step.Resize));
        /// <summary>Time of the last arrival, wait or stationary step in playback seconds.</summary>
        public float EndTime => Timing is { Length: > 0 } ? Timing[Timing.Length - 1].Time + Timing[Timing.Length - 1].Wait
            + PoseDelay(float.PositiveInfinity) : 0f;

        #endregion

        #region Methods

        /// <summary>Samples position by interpolating between arrival times.</summary>
        /// <param name="time">Playback time in seconds.</param>
        /// <returns>Position in the track's space.</returns>
        public Vector3 Sample(float time) => Evaluate(PlaybackLocation(time));

        /// <summary>Finds the position coordinate, holding it for every stationary sequence.</summary>
        /// <param name="time">Playback time in seconds, including stationary steps.</param>
        /// <returns>Spline coordinate ready to evaluate.</returns>
        internal float PlaybackLocation(float time)
        {
            if (stations == null)
            {
                // Editable paths can change in place. Frozen playback paths use the cached stations below.
                float delay = 0f;
                foreach (TweenSplinePoint point in Points)
                {
                    if (point.PoseSteps is not { Length: > 0 })
                        continue;
                    float arrival = TimeAt(point.Location) + delay;
                    if (time < arrival)
                        break;
                    float hold = point.PoseDuration;
                    if (time <= arrival + hold)
                        return point.Location;
                    delay += hold;
                }
                return LocationAt(time - delay);
            }
            int low = 0;
            int high = stations.Length;
            while (low < high)
            {
                int middle = low + (high - low) / 2;
                if (stations[middle].Arrival <= time)
                    low = middle + 1;
                else
                    high = middle;
            }
            if (low == 0)
                return LocationAt(time);
            Station station = stations[low - 1];
            return time <= station.Departure ? station.Location : LocationAt(time - station.Delay);
        }

        /// <summary>Finds the spline coordinate corresponding to the sample time, including waits.</summary>
        /// <param name="time">Playback time in seconds.</param>
        /// <returns>Coordinate along the spline.</returns>
        internal float LocationAt(float time)
        {
            int low = 0;
            int high = Timing.Length - 1;
            while (low < high)
            {
                int middle = low + (high - low + 1) / 2;
                if (Timing[middle].Time <= time)
                    low = middle;
                else
                    high = middle - 1;
            }
            TweenTimingKey start = Timing[low];
            float departure = start.Time + start.Wait;
            if (low == Timing.Length - 1 || time <= departure)
                return start.Location;
            TweenTimingKey end = Timing[low + 1];
            return Mathf.LerpUnclamped(start.Location, end.Location, (time - departure) / (end.Time - departure));
        }

        /// <summary>Evaluates the spatial path independently of time.</summary>
        /// <param name="location">Coordinate along the spline.</param>
        /// <returns>Position in the track's space.</returns>
        public Vector3 Evaluate(float location)
        {
            int index = PointAtOrBefore(location);
            TweenSplinePoint start = Points[index];
            if (index == Points.Length - 1 || start.Interpolation == TweenInterpolation.Step)
                return start.Position;
            TweenSplinePoint end = Points[index + 1];
            float t = Mathf.InverseLerp(start.Location, end.Location, location);
            if (start.Interpolation == TweenInterpolation.Linear)
                return Vector3.LerpUnclamped(start.Position, end.Position, t);
            Vector3 a = Vector3.LerpUnclamped(start.Position, start.Position + start.Outgoing, t);
            Vector3 b = Vector3.LerpUnclamped(start.Position + start.Outgoing, end.Position + end.Incoming, t);
            Vector3 c = Vector3.LerpUnclamped(end.Position + end.Incoming, end.Position, t);
            return Vector3.LerpUnclamped(Vector3.LerpUnclamped(a, b, t), Vector3.LerpUnclamped(b, c, t), t);
        }

        /// <summary>Finds the control point at or before a spline coordinate.</summary>
        /// <param name="location">Coordinate along the spline.</param>
        /// <returns>Index of the point starting the segment.</returns>
        public int PointAtOrBefore(float location)
        {
            int low = 0;
            int high = Points.Length - 1;
            while (low < high)
            {
                int middle = low + (high - low + 1) / 2;
                if (Points[middle].Location <= location)
                    low = middle;
                else
                    high = middle - 1;
            }
            return low;
        }

        /// <summary>Gets the arrival time implied by the neighboring timing keys.</summary>
        /// <param name="location">Coordinate along the spline.</param>
        /// <returns>Time in seconds.</returns>
        public float TimeAt(float location)
        {
            if (location <= Timing[0].Location)
                return Timing[0].Time;
            int low = 1;
            int high = Timing.Length - 1;
            if (location >= Timing[high].Location)
                return Timing[high].Time;
            while (low < high)
            {
                int middle = low + (high - low) / 2;
                if (location <= Timing[middle].Location)
                    high = middle;
                else
                    low = middle + 1;
            }
            TweenTimingKey start = Timing[low - 1];
            TweenTimingKey end = Timing[low];
            return Mathf.Lerp(start.Time + start.Wait, end.Time, (location - start.Location) / (end.Location - start.Location));
        }

        /// <summary>Gets the time to reach a location including the stationary sequences before it.</summary>
        /// <param name="location">Coordinate along the spline.</param>
        /// <returns>Playback time in seconds at arrival.</returns>
        public float PlaybackTimeAt(float location) => TimeAt(location) + PoseDelay(location);

        /// <summary>Counts the stationary time inserted strictly before a spline location.</summary>
        /// <param name="location">Coordinate along the spline, or infinity for the whole path.</param>
        /// <returns>Inserted playback time in seconds.</returns>
        public float PoseDelay(float location)
        {
            float delay = 0f;
            if (Points != null)
                foreach (TweenSplinePoint point in Points)
                {
                    if (point.Location >= location)
                        break;
                    delay += point.PoseDuration;
                }
            return delay;
        }

        /// <summary>Checks path and arrival ordering before preview, save or playback.</summary>
        /// <param name="duration">Maximum permitted arrival time.</param>
        /// <returns>True when the path and its timing can be sampled.</returns>
        internal bool IsValid(float duration)
        {
            if (Points == null || Points.Length == 0 || Timing == null || Timing.Length == 0
                || Timing[0].Location != 0f || Points[0].Location != 0f
                || Timing[Timing.Length - 1].Location != Points[Points.Length - 1].Location
                || Start is < TweenSplineStart.Saved or > TweenSplineStart.CaptureContinuousPosition)
                return false;
            float location = -1f;
            foreach (TweenSplinePoint point in Points)
            {
                if (!float.IsFinite(point.Location) || point.Location <= location
                    || !TweenSampler.Finite(point.Position) || !TweenSampler.Finite(point.Incoming) || !TweenSampler.Finite(point.Outgoing)
                    || point.Interpolation is < TweenInterpolation.Step or > TweenInterpolation.Cubic
                    || point.OverrideRotation && (!TweenSampler.Finite(point.Rotation)
                        || point.RotationTransition is < TweenPoseTransition.FromPreviousPoint or > TweenPoseTransition.FromStart
                        || point.RotationEasing is < TweenPoseEase.Linear or > TweenPoseEase.EaseOut)
                    || point.OverrideScale && (!TweenSampler.Finite(point.Scale)
                        || point.ScaleTransition is < TweenPoseTransition.FromPreviousPoint or > TweenPoseTransition.FromStart
                        || point.ScaleEasing is < TweenPoseEase.Linear or > TweenPoseEase.EaseOut))
                    return false;
                location = point.Location;
            }
            float time = -1f;
            location = -1f;
            float departure = -1f;
            foreach (TweenTimingKey key in Timing)
            {
                if (!float.IsFinite(key.Time) || !float.IsFinite(key.Location) || key.Time < 0f || key.Time > duration
                    || !float.IsFinite(key.Wait) || key.Wait < 0f || key.Time <= time || key.Time <= departure || key.Location <= location)
                    return false;
                time = key.Time;
                location = key.Location;
                departure = key.Time + key.Wait;
            }
            return departure <= duration;
        }

        /// <summary>Checks that stationary steps have valid pose values and fit the preset clock.</summary>
        /// <param name="duration">Preset duration in playback seconds.</param>
        /// <returns>True when every stationary key can be sampled.</returns>
        internal bool PoseStepsValid(float duration)
        {
            foreach (TweenSplinePoint point in Points)
                if (point.PoseSteps != null)
                    foreach (TweenPoseStep step in point.PoseSteps)
                        if (!step.IsValid())
                            return false;
            float end = EndTime;
            return end <= duration || Mathf.Approximately(end, duration);
        }

        /// <summary>Freezes this path and its timing for one playback.</summary>
        /// <returns>Independent snapshot of spline data.</returns>
        internal TweenSpline Copy()
        {
            TweenSpline copy = new TweenSpline
            {
                Points = (TweenSplinePoint[])Points.Clone(),
                Timing = (TweenTimingKey[])Timing.Clone(),
                Start = Start
            };
            List<Station> capturedStations = new List<Station>();
            float delay = 0f;
            for (int index = 0; index < Points.Length; index++)
            {
                TweenSplinePoint point = copy.Points[index];
                if (point.PoseSteps is not { Length: > 0 })
                    continue;
                point.PoseSteps = (TweenPoseStep[])point.PoseSteps.Clone();
                copy.Points[index] = point;
                float arrival = TimeAt(point.Location) + delay;
                float hold = point.PoseDuration;
                delay += hold;
                capturedStations.Add(new Station
                {
                    Arrival = arrival, Departure = arrival + hold, Delay = delay, Location = point.Location
                });
            }
            copy.stations = capturedStations.ToArray();
            return copy;
        }

        /// <summary>Sets the first point on a playback copy and recalculates its continuous join when requested.</summary>
        /// <param name="position">Captured position in the spline's coordinate space.</param>
        internal void CapturePosition(Vector3 position)
        {
            if (Start == TweenSplineStart.Saved)
                return;
            Points[0].Position = position;
            if (Start != TweenSplineStart.CaptureContinuousPosition || Points.Length < 3)
                return;
            Vector3 first = Points[1].Position;
            Vector3 second = Points[2].Position;
            float firstArrival = TimeAt(Points[1].Location);
            float firstDuration = firstArrival - TimeAt(0f) - Timing[0].Wait;
            int join = Array.FindIndex(Timing, key => key.Location == Points[1].Location);
            float wait = join < 0 ? 0f : Timing[join].Wait;
            float secondDuration = TimeAt(Points[2].Location) - firstArrival - wait;
            Vector3 incoming = first - position;
            Vector3 outgoing = second - first;
            Vector3 velocity = Vector3.zero;
            if (firstDuration > 0f && secondDuration > 0f && wait == 0f
                && incoming.sqrMagnitude >= 0.000001f && outgoing.sqrMagnitude >= 0.000001f && Vector3.Dot(incoming, outgoing) >= 0f)
                velocity = Vector3.ClampMagnitude((second - position) / (firstDuration + secondDuration),
                    2f * Mathf.Min(incoming.magnitude / firstDuration, outgoing.magnitude / secondDuration));
            Points[1].Incoming = -velocity * (firstDuration / 3f);
            Points[1].Outgoing = velocity * (secondDuration / 3f);
        }

        #endregion
    }
}
