using System;
using UnityEngine;

namespace CatOnASkateboard.TweeningStudio.Editor
{
    /// <summary>Edits spatial knots and arrival times without coupling the two.</summary>
    internal static class TweenSplineEditing
    {
        #region Methods

        /// <summary>Shows older position tracks as splines without writing to the draft.</summary>
        /// <param name="track">Position track containing legacy keys.</param>
        /// <returns>Equivalent spline with the original sampling and arrival times.</returns>
        internal static TweenSpline FromTrack(TweenTrack track)
        {
            if (track.HasSpline)
                return track.Spline;
            if (track.Keys == null || track.Keys.Length == 0)
                return null;
            TweenSplinePoint[] points = new TweenSplinePoint[track.Keys.Length];
            TweenTimingKey[] timing = new TweenTimingKey[points.Length];
            for (int index = 0; index < points.Length; index++)
            {
                TweenKey key = track.Keys[index];
                float before = index > 0 ? (key.Time - track.Keys[index - 1].Time) / 3f : 0f;
                float after = index + 1 < points.Length ? (track.Keys[index + 1].Time - key.Time) / 3f : 0f;
                points[index] = new TweenSplinePoint
                {
                    Location = index, Position = key.Value, Interpolation = key.Interpolation,
                    Incoming = -key.InTangent * before, Outgoing = key.OutTangent * after
                };
                timing[index] = new TweenTimingKey { Time = key.Time, Location = index };
            }
            return new TweenSpline { Points = points, Timing = timing };
        }

        /// <summary>Creates a visible starter curve.</summary>
        /// <param name="planar">Whether the position track uses the XY plane.</param>
        /// <param name="slot">Binding slot the caller will supply.</param>
        /// <param name="duration">Time at the end of the new path.</param>
        /// <returns>Position track in relative local coordinates.</returns>
        internal static TweenTrack Create(bool planar, string slot, float duration)
        {
            Vector3 end = new Vector3(2f, 0.6f, planar ? 0f : 0.5f);
            return new TweenTrack
            {
                Slot = slot,
                Axes = planar ? TweenAxes.XY : TweenAxes.XYZ,
                Relative = true,
                Spline = new TweenSpline
                {
                    Points = new[]
                    {
                        new TweenSplinePoint { Outgoing = new Vector3(0.7f, 0.55f, 0f), Interpolation = TweenInterpolation.Cubic },
                        new TweenSplinePoint { Location = 1f, Position = end, Incoming = new Vector3(-0.7f, 0.1f, 0f), Interpolation = TweenInterpolation.Cubic }
                    },
                    Timing = new[] { new TweenTimingKey(), new TweenTimingKey { Location = 1f, Time = duration } }
                }
            };
        }

        /// <summary>Inserts a knot while preserving the original curve and arrival times.</summary>
        /// <param name="spline">Path to split.</param>
        /// <param name="location">Interior location within a segment.</param>
        /// <returns>Index of the inserted point.</returns>
        internal static int InsertPoint(TweenSpline spline, float location)
        {
            int index = spline.PointAtOrBefore(location);
            TweenSplinePoint start = spline.Points[index];
            TweenSplinePoint end = spline.Points[index + 1];
            float fraction = Mathf.InverseLerp(start.Location, end.Location, location);
            TweenSplinePoint point = new TweenSplinePoint { Location = location, Position = spline.Evaluate(location), Interpolation = start.Interpolation };
            if (start.Interpolation == TweenInterpolation.Cubic)
            {
                Vector3 a = Vector3.Lerp(start.Position, start.Position + start.Outgoing, fraction);
                Vector3 b = Vector3.Lerp(start.Position + start.Outgoing, end.Position + end.Incoming, fraction);
                Vector3 c = Vector3.Lerp(end.Position + end.Incoming, end.Position, fraction);
                point.Incoming = Vector3.Lerp(a, b, fraction) - point.Position;
                point.Outgoing = Vector3.Lerp(b, c, fraction) - point.Position;
                start.Outgoing = a - start.Position;
                end.Incoming = c - end.Position;
            }
            int inserted = index + 1;
            Insert(ref spline.Points, inserted, point);
            spline.Points[index] = start;
            spline.Points[inserted + 1] = end;
            return inserted;
        }

        /// <summary>Removes a knot and keeps the remaining geometry and arrival keys.</summary>
        /// <param name="spline">Path containing the knot.</param>
        /// <param name="index">Point to remove from a path with at least two points.</param>
        internal static void RemovePoint(TweenSpline spline, int index)
        {
            if (spline.Points.Length <= 1)
                return;
            if (index == 0)
            {
                float start = spline.Points[1].Location;
                int first = Array.FindIndex(spline.Timing, key => key.Location >= start);
                float time = spline.Timing[first].Location == start ? spline.Timing[first].Time : spline.TimeAt(start);
                if (spline.Timing[first].Location != start)
                {
                    first--;
                    spline.Timing[first] = new TweenTimingKey { Location = start, Time = time };
                }
                int count = spline.Timing.Length - first;
                Array.Copy(spline.Timing, first, spline.Timing, 0, count);
                Array.Resize(ref spline.Timing, count);
                for (int marker = 0; marker < count; marker++)
                {
                    spline.Timing[marker].Location -= start;
                    spline.Timing[marker].Time -= time;
                }
                for (int point = 1; point < spline.Points.Length; point++)
                    spline.Points[point].Location -= start;
            }
            if (index == spline.Points.Length - 1)
            {
                float end = spline.Points[index - 1].Location;
                float arrival = spline.TimeAt(end);
                int next = Array.FindIndex(spline.Timing, key => key.Location >= end);
                Array.Resize(ref spline.Timing, next + 1);
                if (spline.Timing[next].Location != end)
                    spline.Timing[next] = new TweenTimingKey { Location = end, Time = arrival };
            }
            Remove(ref spline.Points, index);
        }

        /// <summary>Adds an arrival key at the currently implied time.</summary>
        /// <param name="spline">Path receiving the marker.</param>
        /// <param name="location">Location selected in the viewport.</param>
        /// <returns>Index of the inserted marker.</returns>
        internal static int InsertTiming(TweenSpline spline, float location)
        {
            float time = spline.TimeAt(location);
            int index = Array.FindIndex(spline.Timing, key => key.Location >= location);
            if (index <= 0 || time <= spline.Timing[index - 1].Time || time >= spline.Timing[index].Time)
                return Mathf.Max(0, index);
            Insert(ref spline.Timing, index, new TweenTimingKey { Time = time, Location = location });
            return index;
        }

        /// <summary>Inserts an element in a serialized array.</summary>
        /// <param name="array">Array receiving the element.</param>
        /// <param name="index">Index of the new element.</param>
        /// <param name="item">Element to insert.</param>
        private static void Insert<T>(ref T[] array, int index, T item)
        {
            Array.Resize(ref array, array.Length + 1);
            Array.Copy(array, index, array, index + 1, array.Length - index - 1);
            array[index] = item;
        }

        /// <summary>Removes an element from a serialized array.</summary>
        /// <param name="array">Array containing the element.</param>
        /// <param name="index">Index to remove.</param>
        internal static void Remove<T>(ref T[] array, int index)
        {
            Array.Copy(array, index + 1, array, index, array.Length - index - 1);
            Array.Resize(ref array, array.Length - 1);
        }

        #endregion
    }
}
