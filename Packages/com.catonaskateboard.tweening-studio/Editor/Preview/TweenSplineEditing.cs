using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.TweeningStudio.Editor
{
    /// <summary>Edits spline points and their arrival times while supporting presets with independent keys.</summary>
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
            if (spline.Points[index].Location == location)
                return index;
            TweenSplinePoint point = SplitPoint(spline, index, location, out TweenSplinePoint start, out TweenSplinePoint end);
            int inserted = index + 1;
            SetArrival(spline, location, spline.TimeAt(location), 0f, keepExisting: true);
            Insert(ref spline.Points, inserted, point);
            spline.Points[index] = start;
            spline.Points[inserted + 1] = end;
            return inserted;
        }

        /// <summary>Lists geometry and older timing-only locations in playback order, once per location.</summary>
        /// <param name="spline">Spline containing ordered points and timing keys.</param>
        /// <returns>Locations displayed as numbered pins.</returns>
        internal static IEnumerable<float> PinLocations(TweenSpline spline)
        {
            int point = 0;
            int timing = 0;
            while (point < spline.Points.Length || timing < spline.Timing.Length)
            {
                float pointLocation = point < spline.Points.Length ? spline.Points[point].Location : float.PositiveInfinity;
                float timeLocation = timing < spline.Timing.Length ? spline.Timing[timing].Location : float.PositiveInfinity;
                yield return Mathf.Min(pointLocation, timeLocation);
                if (pointLocation <= timeLocation)
                    point++;
                if (timeLocation <= pointLocation)
                    timing++;
            }
        }

        /// <summary>Reads the actual control point or the shape-preserving point at an older timing location.</summary>
        /// <param name="spline">Spline displayed in the viewport.</param>
        /// <param name="location">Location selected by the user.</param>
        /// <param name="index">Index of its saved point, or minus one for a timing-only location.</param>
        /// <returns>Point settings for the selected location.</returns>
        internal static TweenSplinePoint PointAt(TweenSpline spline, float location, out int index)
        {
            int start = spline.PointAtOrBefore(location);
            bool exists = spline.Points[start].Location == location;
            index = exists ? start : -1;
            return exists ? spline.Points[start] : SplitPoint(spline, start, location, out _, out _);
        }

        /// <summary>Computes the Bézier controls before committing a new point.</summary>
        /// <param name="spline">Spline containing the original segment.</param>
        /// <param name="index">Point starting the segment.</param>
        /// <param name="location">Location at which to split it.</param>
        /// <param name="start">Updated start of the first segment.</param>
        /// <param name="end">Updated end of the second segment.</param>
        /// <returns>New point between the two segments.</returns>
        private static TweenSplinePoint SplitPoint(TweenSpline spline, int index, float location, out TweenSplinePoint start, out TweenSplinePoint end)
        {
            start = spline.Points[index];
            end = spline.Points[index + 1];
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
            return point;
        }

        /// <summary>Finds the first arrival at or beyond a pin's location.</summary>
        /// <param name="spline">Spline containing the arrival keys.</param>
        /// <param name="location">Location of the selected pin.</param>
        /// <returns>Index of the key at that location or the next key.</returns>
        internal static int ArrivalIndex(TweenSpline spline, float location) =>
            Array.FindIndex(spline.Timing, key => key.Location >= location);

        /// <summary>Reads playback time using the exact saved value at a timed point.</summary>
        /// <param name="spline">Spline containing the point.</param>
        /// <param name="location">Point location.</param>
        /// <returns>Arrival in seconds, including earlier stationary steps.</returns>
        internal static float ArrivalAt(TweenSpline spline, float location)
        {
            int index = ArrivalIndex(spline, location);
            float arrival = index >= 0 && spline.Timing[index].Location == location ? spline.Timing[index].Time : spline.TimeAt(location);
            return arrival + spline.PoseDelay(location);
        }

        /// <summary>Writes the arrival at a visible point, adding a key where the time was previously implied.</summary>
        /// <param name="spline">Spline receiving the arrival and wait.</param>
        /// <param name="location">Point location.</param>
        /// <param name="time">Arrival in path time before stationary sequences.</param>
        /// <param name="wait">Seconds to hold before continuing.</param>
        /// <param name="keepExisting">Preserve an existing key and skip an unrepresentably close interpolated arrival.</param>
        internal static void SetArrival(TweenSpline spline, float location, float time, float wait, bool keepExisting = false)
        {
            int index = ArrivalIndex(spline, location);
            if (spline.Timing[index].Location == location)
            {
                if (!keepExisting)
                    spline.Timing[index] = new TweenTimingKey { Location = location, Time = time, Wait = wait };
                return;
            }
            if (keepExisting && (index <= 0 || time <= spline.Timing[index - 1].Time + spline.Timing[index - 1].Wait
                || time >= spline.Timing[index].Time))
                return;
            Insert(ref spline.Timing, index, new TweenTimingKey { Location = location, Time = time, Wait = wait });
        }

        /// <summary>Removes the selected knot and arrival, retaining other visible points.</summary>
        /// <param name="spline">Path containing the knot.</param>
        /// <param name="location">Location of the pin being removed.</param>
        /// <returns>Location of the next surviving selection.</returns>
        internal static float RemovePin(TweenSpline spline, float location)
        {
            PointAt(spline, location, out int index);
            int arrivalIndex = ArrivalIndex(spline, location);
            if (index < 0)
            {
                Remove(ref spline.Timing, arrivalIndex);
                return spline.Points[spline.PointAtOrBefore(location)].Location;
            }
            if (spline.Points.Length <= 1)
                return location;
            if (index == 0)
            {
                if (spline.Timing[1].Location < spline.Points[1].Location)
                    InsertPoint(spline, spline.Timing[1].Location);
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
                int previous = spline.Timing.Length - 2;
                if (spline.Timing[previous].Location > spline.Points[index - 1].Location)
                {
                    InsertPoint(spline, spline.Timing[previous].Location);
                    index++;
                }
                float end = spline.Points[index - 1].Location;
                float arrival = spline.TimeAt(end);
                int next = Array.FindIndex(spline.Timing, key => key.Location >= end);
                Array.Resize(ref spline.Timing, next + 1);
                if (spline.Timing[next].Location != end)
                    spline.Timing[next] = new TweenTimingKey { Location = end, Time = arrival };
            }
            else if (index > 0 && spline.Timing[arrivalIndex].Location == location)
                Remove(ref spline.Timing, arrivalIndex);
            Remove(ref spline.Points, index);
            return spline.Points[Mathf.Min(index, spline.Points.Length - 1)].Location;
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
