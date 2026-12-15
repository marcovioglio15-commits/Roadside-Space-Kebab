using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Routes smooth arrows around blocks and keeps a suitable detour during edits.</summary>
    internal static class DialogueGraphRoute
    {
        #region State

        private const float Clearance = 14f;
        private const float NarrowClearance = 2f;
        private const float NarrowRouteCost = 64f;
        private const float WaypointBlend = 80f;

        /// <summary>Stores the block corners used by the last valid detour.</summary>
        internal readonly struct Hint
        {
            internal readonly int[] Corners;
            internal readonly float Margin;

            /// <summary>Remembers a route so small changes can keep it on the same side of each block.</summary>
            /// <param name="corners">Obstacle corners in travel order.</param>
            /// <param name="margin">Clearance around the blocks and endpoint pins.</param>
            internal Hint(int[] corners, float margin)
            {
                Corners = corners;
                Margin = margin;
            }
        }

        #endregion

        #region Methods

        #region Routing

        /// <summary>Finds a clear curve and reuses a previous detour when it is still nearly as short.</summary>
        /// <param name="from">Output pin in graph coordinates.</param>
        /// <param name="to">Input pin or pointer in graph coordinates.</param>
        /// <param name="blocks">Rectangles to avoid, in the same order used by the previous hint.</param>
        /// <param name="previous">Corners used by this arrow before the latest edit.</param>
        /// <param name="chosen">Corners to reuse if the route needs to be updated again.</param>
        /// <param name="looseEnd">Whether the destination can be approached from any side.</param>
        /// <param name="looseStart">Whether the path can leave a fixed point in any direction.</param>
        /// <returns>Sampled curve, or an empty array when the pin cannot be reached.</returns>
        internal static Vector2[] Find(Vector2 from, Vector2 to, IReadOnlyList<Rect> blocks, Hint previous, out Hint chosen,
            bool looseEnd = false, bool looseStart = false)
        {
            chosen = default;
            Vector2[] route = Array.Empty<Vector2>();
            if (from.Equals(to))
                return route;
            if (to.x > from.x || looseEnd || looseStart)
            {
                Vector2[] curve = Curve(from, to, looseEnd, looseStart);
                if (ClearPath(curve, blocks, from, to))
                    route = curve;
            }

            // Prefer a simple forward curve. Search only for detours that are needed to clear a block.
            if (route.Length == 0)
            {
                route = FindDetour(from, to, blocks, Clearance, looseEnd, looseStart, out chosen);
                float wideLength = route.Length > 0 ? Length(route) : float.PositiveInfinity;
                if (wideLength > Vector2.Distance(from, to) + NarrowRouteCost)
                {
                    Vector2[] tight = FindDetour(from, to, blocks, NarrowClearance, looseEnd, looseStart, out Hint narrow);
                    if (tight.Length > 0 && Length(tight) + NarrowRouteCost < wideLength)
                    {
                        route = tight;
                        chosen = narrow;
                    }
                }
            }

            if (previous.Corners == null || !TryLeads(from, to, blocks, previous.Margin, looseEnd, looseStart, out Vector2 start,
                out Vector2 end, out Rect[] padded))
                return route;
            Vector2[] existing = BuildDetour(from, to, start, end, padded, previous.Corners);
            if (existing.Length == 0)
                return route;
            existing = FinishDetour(existing, blocks, from, to, previous.Margin);
            if (existing.Length > 0 && (route.Length == 0 || Length(existing) <= Length(route) * 1.08f + 12f))
            {
                chosen = previous;
                return existing;
            }
            return route;
        }

        /// <summary>Samples a simple cubic with horizontal tangents at the pins.</summary>
        /// <param name="from">Output pin.</param>
        /// <param name="to">Input pin or pointer.</param>
        /// <param name="looseEnd">Whether the curve follows the pointer without a horizontal end tangent.</param>
        /// <param name="looseStart">Whether the curve leaves a waypoint without a horizontal tangent.</param>
        /// <returns>Polyline sampled along the cubic.</returns>
        private static Vector2[] Curve(Vector2 from, Vector2 to, bool looseEnd, bool looseStart)
        {
            float handle = Mathf.Min(Mathf.Max(0f, to.x - from.x) * 0.44f, 160f);
            Vector2 a = looseStart ? Vector2.Lerp(from, to, 0.35f) : from + Vector2.right * handle;
            Vector2 b = looseEnd ? Vector2.Lerp(from, to, 0.65f) : to - Vector2.right * handle;
            int steps = Mathf.Clamp(Mathf.CeilToInt((Vector2.Distance(from, to) + 2f * handle) / 18f), 12, 72);
            return SampleCubic(from, a, b, to, steps);
        }

        /// <summary>Samples a cubic Bézier including both endpoints.</summary>
        /// <param name="from">First endpoint.</param>
        /// <param name="a">Control point for the departure direction.</param>
        /// <param name="b">Control point for the arrival direction.</param>
        /// <param name="to">Last endpoint.</param>
        /// <param name="steps">Number of segments to sample.</param>
        /// <returns>Sampled polyline.</returns>
        private static Vector2[] SampleCubic(Vector2 from, Vector2 a, Vector2 b, Vector2 to, int steps)
        {
            Vector2[] points = new Vector2[steps + 1];
            for (int index = 0; index <= steps; index++)
            {
                float t = (float)index / steps;
                float s = 1f - t;
                points[index] = s * s * s * from + 3f * s * s * t * a + 3f * s * t * t * b + t * t * t * to;
            }
            return points;
        }

        /// <summary>Finds a short clear detour through the corners of padded blocks.</summary>
        /// <param name="from">Output pin.</param>
        /// <param name="to">Input pin or pointer.</param>
        /// <param name="blocks">Rectangles to avoid.</param>
        /// <param name="margin">Clearance to leave for rounded corners.</param>
        /// <param name="looseEnd">Whether the destination can be approached from any side.</param>
        /// <param name="looseStart">Whether the path can leave a waypoint from any side.</param>
        /// <param name="hint">Corners used by the resulting curve.</param>
        /// <returns>Smoothed detour, or an empty array if the pins cannot be joined.</returns>
        private static Vector2[] FindDetour(Vector2 from, Vector2 to, IReadOnlyList<Rect> blocks, float margin,
            bool looseEnd, bool looseStart, out Hint hint)
        {
            hint = default;
            if (!TryLeads(from, to, blocks, margin, looseEnd, looseStart, out Vector2 start, out Vector2 end, out Rect[] padded))
                return Array.Empty<Vector2>();

            Vector2[] points = new Vector2[2 + 4 * blocks.Count];
            points[0] = start;
            points[1] = end;
            for (int index = 2; index < points.Length; index++)
                points[index] = Corner(padded, index - 2);

            // The same layout always searches the same corners in the same order.
            float[] costs = new float[points.Length];
            int[] previous = new int[points.Length];
            bool[] visited = new bool[points.Length];
            Array.Fill(costs, float.PositiveInfinity);
            Array.Fill(previous, -1);
            costs[0] = 0f;
            SortedSet<(float estimate, int index)> open = new SortedSet<(float, int)> { (Vector2.Distance(start, end), 0) };
            while (open.Count != 0)
            {
                (float _, int current) = open.Min;
                open.Remove(open.Min);
                if (visited[current])
                    continue;
                if (current == 1)
                {
                    List<int> corners = new List<int>();
                    for (int node = previous[current]; node >= 2; node = previous[node])
                        corners.Add(node - 2);
                    corners.Reverse();
                    int[] indices = corners.ToArray();
                    Vector2[] route = BuildDetour(from, to, start, end, padded, indices);
                    if (route.Length == 0)
                        return route;
                    route = FinishDetour(route, blocks, from, to, margin);
                    if (route.Length > 0)
                        hint = new Hint(indices, margin);
                    return route;
                }
                visited[current] = true;
                for (int next = 1; next < points.Length; next++)
                {
                    if (visited[next] || !Clear(points[current], points[next], padded))
                        continue;
                    float cost = costs[current] + Vector2.Distance(points[current], points[next]) + (next == 1 ? 0f : 5f);
                    if (cost >= costs[next])
                        continue;
                    costs[next] = cost;
                    previous[next] = current;
                    open.Add((cost + Vector2.Distance(points[next], end), next));
                }
            }
            return Array.Empty<Vector2>();
        }

        /// <summary>Extends both pins past the padded edge of their blocks.</summary>
        /// <param name="from">Output pin.</param>
        /// <param name="to">Input pin or pointer.</param>
        /// <param name="blocks">Saved block rectangles.</param>
        /// <param name="margin">Size of the padded area and pin extension.</param>
        /// <param name="looseEnd">Whether to skip the horizontal approach at the destination.</param>
        /// <param name="looseStart">Whether to skip the horizontal departure from the start.</param>
        /// <param name="start">Point where the route leaves the output lead.</param>
        /// <param name="end">Point where the route joins the input lead.</param>
        /// <param name="padded">Rectangles used in the path search.</param>
        /// <returns>True when both pin leads are clear.</returns>
        private static bool TryLeads(Vector2 from, Vector2 to, IReadOnlyList<Rect> blocks, float margin, bool looseEnd, bool looseStart,
            out Vector2 start, out Vector2 end, out Rect[] padded)
        {
            start = looseStart ? from : from + Vector2.right * margin;
            end = looseEnd ? to : to - Vector2.right * margin;
            padded = new Rect[blocks.Count];
            for (int index = 0; index < blocks.Count; index++)
            {
                Rect block = blocks[index];
                Rect outer = Expand(block, margin);
                padded[index] = outer;
                if ((!looseStart && !OwnsPin(block, from, block.xMax) && Enters(from, start, outer))
                    || (!looseEnd && !OwnsPin(block, to, block.xMin) && Enters(end, to, outer)))
                    return false;
            }
            return Clear(start, start, padded) && Clear(end, end, padded);
        }

        /// <summary>Connects corner anchors to the current endpoint leads and checks them against the blocks.</summary>
        /// <param name="from">Output pin.</param>
        /// <param name="to">Input pin or pointer.</param>
        /// <param name="start">End of the output lead.</param>
        /// <param name="end">Start of the input lead.</param>
        /// <param name="padded">Padded rectangles used by the search.</param>
        /// <param name="corners">Ordered corner indices.</param>
        /// <returns>Clear polyline through the selected corners, or an empty array.</returns>
        private static Vector2[] BuildDetour(Vector2 from, Vector2 to, Vector2 start, Vector2 end, Rect[] padded, int[] corners)
        {
            List<Vector2> points = new List<Vector2>(corners.Length + 4) { from };
            if (!from.Equals(start))
                points.Add(start);
            Vector2 last = start;
            foreach (int index in corners)
            {
                if (index >= padded.Length * 4)
                    return Array.Empty<Vector2>();
                Vector2 next = Corner(padded, index);
                if (!Clear(last, next, padded))
                    return Array.Empty<Vector2>();
                if (!last.Equals(next))
                    points.Add(next);
                last = next;
            }
            if (!Clear(last, end, padded))
                return Array.Empty<Vector2>();
            if (!last.Equals(end))
                points.Add(end);
            if (!end.Equals(to))
                points.Add(to);
            return points.ToArray();
        }

        /// <summary>Rounds detour corners and retains the straight path in a narrow gap if needed.</summary>
        /// <param name="path">Polyline following clear waypoints.</param>
        /// <param name="blocks">Block rectangles to avoid.</param>
        /// <param name="from">Output pin.</param>
        /// <param name="to">Input pin or pointer.</param>
        /// <param name="margin">Clearance around the detour.</param>
        /// <returns>Safe sample points including the same endpoints.</returns>
        private static Vector2[] FinishDetour(Vector2[] path, IReadOnlyList<Rect> blocks, Vector2 from, Vector2 to, float margin)
        {
            List<Vector2> curve = new List<Vector2> { path[0] };
            for (int index = 1; index < path.Length - 1; index++)
            {
                Vector2 corner = path[index];
                Vector2 incoming = path[index - 1] - corner;
                Vector2 outgoing = path[index + 1] - corner;
                float trim = Mathf.Min(margin * 1.5f, Mathf.Min(incoming.magnitude, outgoing.magnitude) * 0.45f);
                Vector2 start = corner + incoming.normalized * trim;
                Vector2 end = corner + outgoing.normalized * trim;
                for (int sample = 0; sample <= 6; sample++)
                {
                    float t = sample / 6f;
                    float s = 1f - t;
                    curve.Add(s * s * start + 2f * s * t * corner + t * t * end);
                }
            }
            curve.Add(path[path.Length - 1]);
            Vector2[] rounded = curve.ToArray();
            if (ClearPath(rounded, blocks, from, to))
                return rounded;
            return ClearPath(path, blocks, from, to) ? path : Array.Empty<Vector2>();
        }

        #endregion

        #region Manual Waypoints

        /// <summary>Joins the curves on either side of a fixed waypoint with a shared tangent.</summary>
        /// <param name="before">Routed section ending at the fixed point.</param>
        /// <param name="after">Routed section starting at the fixed point.</param>
        /// <param name="blocks">Block rectangles that the joined curves must clear.</param>
        internal static void SmoothWaypoint(ref Vector2[] before, ref Vector2[] after, IReadOnlyList<Rect> blocks)
        {
            if (before.Length < 2 || after.Length < 2)
                return;
            Vector2 point = before[^1];
            // Leave room for the pin or the next waypoint's own curve.
            float reach = Mathf.Min(WaypointBlend, Mathf.Min(Length(before), Length(after)) * 0.38f);
            for (; reach >= 1f; reach *= 0.5f)
            {
                int head = CutAtDistance(before, reach, -1, out Vector2 entry, out Vector2 enterDirection);
                int tail = CutAtDistance(after, reach, 1, out Vector2 exit, out Vector2 exitDirection);
                Vector2 incoming = (point - entry).normalized;
                Vector2 outgoing = (exit - point).normalized;
                Vector2 bisector = incoming + outgoing;
                if (bisector.sqrMagnitude < 0.001f)
                    continue;

                float lead = Vector2.Distance(entry, point) * 0.36f;
                float leave = Vector2.Distance(point, exit) * 0.36f;
                Vector2 tangent = bisector.normalized * Mathf.Min(lead, leave);
                Vector2[] entryCurve = SampleCubic(entry, entry + enterDirection * lead, point - tangent, point, 16);
                Vector2[] exitCurve = SampleCubic(point, point + tangent, exit - exitDirection * leave, exit, 16);
                if (!ClearPath(entryCurve, blocks, before[0], point) || !ClearPath(exitCurve, blocks, point, after[^1]))
                    continue;

                Vector2[] joinedBefore = new Vector2[head + 1 + entryCurve.Length];
                Vector2[] joinedAfter = new Vector2[exitCurve.Length + after.Length - tail];
                Array.Copy(before, joinedBefore, head + 1);
                Array.Copy(entryCurve, 0, joinedBefore, head + 1, entryCurve.Length);
                Array.Copy(exitCurve, joinedAfter, exitCurve.Length);
                Array.Copy(after, tail, joinedAfter, exitCurve.Length, after.Length - tail);
                before = joinedBefore;
                after = joinedAfter;
                return;
            }
        }

        /// <summary>Finds where a waypoint curve joins the existing section.</summary>
        /// <param name="path">Section with the waypoint at one end.</param>
        /// <param name="distance">Distance along the section from the waypoint.</param>
        /// <param name="step">Direction to walk from the waypoint, either forward or backward.</param>
        /// <param name="cut">Position at the measured distance along the section.</param>
        /// <param name="direction">Direction from the source toward the destination at the cut.</param>
        /// <returns>Index of the first sample outside the replacement curve.</returns>
        private static int CutAtDistance(Vector2[] path, float distance, int step, out Vector2 cut, out Vector2 direction)
        {
            int current = step > 0 ? 0 : path.Length - 1;
            for (int next = current + step; next >= 0 && next < path.Length; next += step)
            {
                Vector2 delta = path[next] - path[current];
                float length = delta.magnitude;
                if (distance < length)
                {
                    cut = path[current] + delta * (distance / length);
                    direction = delta * (step / length);
                    return next;
                }
                distance -= length;
                current = next;
            }
            cut = path[current];
            direction = Vector2.zero;
            return current;
        }

        #endregion

        #region Geometry

        /// <summary>Finds the position of an obstacle corner used as a route waypoint.</summary>
        /// <param name="blocks">Padded obstacle rectangles in stable order.</param>
        /// <param name="index">Corner index, with four indices per block.</param>
        /// <returns>Corner in graph coordinates.</returns>
        private static Vector2 Corner(Rect[] blocks, int index)
        {
            Rect block = blocks[index / 4];
            return new Vector2((index & 2) == 0 ? block.xMin : block.xMax, (index & 1) == 0 ? block.yMin : block.yMax);
        }

        /// <summary>Exposes the obstacle corners that can be turned into fixed waypoints.</summary>
        /// <param name="blocks">Current graph blocks, in the order used to build the route.</param>
        /// <param name="hint">Detour used by the current arrow.</param>
        /// <returns>Automatic bend positions in source-to-target order.</returns>
        internal static Vector2[] AutomaticPoints(IReadOnlyList<Rect> blocks, Hint hint)
        {
            if (hint.Corners == null)
                return Array.Empty<Vector2>();
            Vector2[] points = new Vector2[hint.Corners.Length];
            for (int index = 0; index < points.Length; index++)
            {
                int corner = hint.Corners[index];
                Rect padded = Expand(blocks[corner / 4], hint.Margin);
                points[index] = new Vector2((corner & 2) == 0 ? padded.xMin : padded.xMax, (corner & 1) == 0 ? padded.yMin : padded.yMax);
            }
            return points;
        }

        /// <summary>Measures the travel distance along a route.</summary>
        /// <param name="path">Sampled route points.</param>
        /// <returns>Total length in graph units.</returns>
        private static float Length(Vector2[] path)
        {
            float length = 0f;
            for (int index = 1; index < path.Length; index++)
                length += Vector2.Distance(path[index - 1], path[index]);
            return length;
        }

        /// <summary>Checks every segment against the blocks and leaves space for the stroke.</summary>
        /// <param name="path">Route being checked.</param>
        /// <param name="blocks">Rectangles to avoid.</param>
        /// <param name="from">Output pin used to identify its owning block.</param>
        /// <param name="to">Input pin used to identify its owning block.</param>
        /// <returns>True when the route stays clear of the blocks.</returns>
        private static bool ClearPath(Vector2[] path, IReadOnlyList<Rect> blocks, Vector2 from, Vector2 to)
        {
            foreach (Rect block in blocks)
            {
                Rect obstacle = OwnsPin(block, from, block.xMax) || OwnsPin(block, to, block.xMin) ? block : Expand(block, 1.5f);
                for (int index = 1; index < path.Length; index++)
                    if (Enters(path[index - 1], path[index], obstacle))
                        return false;
            }
            return true;
        }

        /// <summary>Checks that a segment clears every padded block.</summary>
        /// <param name="a">First endpoint.</param>
        /// <param name="b">Last endpoint.</param>
        /// <param name="blocks">Padded rectangles.</param>
        /// <returns>True when the segment remains outside their interiors.</returns>
        private static bool Clear(Vector2 a, Vector2 b, IReadOnlyList<Rect> blocks)
        {
            foreach (Rect block in blocks)
                if (Enters(a, b, block))
                    return false;
            return true;
        }

        /// <summary>Tests a segment against the interior of a rectangle.</summary>
        /// <param name="a">First endpoint.</param>
        /// <param name="b">Last endpoint.</param>
        /// <param name="block">Rectangle being tested.</param>
        /// <returns>True when the segment enters the block interior.</returns>
        private static bool Enters(Vector2 a, Vector2 b, Rect block)
        {
            float enter = 0f;
            float exit = 1f;
            return ClipAxis(a.x, b.x - a.x, block.xMin + 0.001f, block.xMax - 0.001f, ref enter, ref exit)
                && ClipAxis(a.y, b.y - a.y, block.yMin + 0.001f, block.yMax - 0.001f, ref enter, ref exit);
        }

        /// <summary>Restricts the intersecting part of the segment along one axis.</summary>
        /// <param name="origin">Starting coordinate along the axis.</param>
        /// <param name="delta">Change along the axis.</param>
        /// <param name="min">First rectangle bound.</param>
        /// <param name="max">Second rectangle bound.</param>
        /// <param name="enter">Earliest point inside the rectangle so far.</param>
        /// <param name="exit">Latest point inside the rectangle so far.</param>
        /// <returns>True when part of the segment intersects the axis interval.</returns>
        private static bool ClipAxis(float origin, float delta, float min, float max, ref float enter, ref float exit)
        {
            if (Mathf.Abs(delta) < 0.0001f)
                return origin >= min && origin <= max;
            float first = (min - origin) / delta;
            float last = (max - origin) / delta;
            enter = Mathf.Max(enter, Mathf.Min(first, last));
            exit = Mathf.Min(exit, Mathf.Max(first, last));
            return exit >= enter;
        }

        /// <summary>Checks whether a block owns a pin along the specified side.</summary>
        /// <param name="block">Candidate block.</param>
        /// <param name="pin">Pin in graph coordinates.</param>
        /// <param name="side">Horizontal coordinate of the left or right edge.</param>
        /// <returns>True if the pin is on the block edge.</returns>
        private static bool OwnsPin(Rect block, Vector2 pin, float side) => pin.x == side && pin.y > block.yMin && pin.y < block.yMax;

        /// <summary>Adds clearance to each side of a rectangle.</summary>
        /// <param name="rect">Original rectangle.</param>
        /// <param name="margin">Space to add in graph units.</param>
        /// <returns>Expanded rectangle.</returns>
        private static Rect Expand(Rect rect, float margin) => Rect.MinMaxRect(rect.xMin - margin, rect.yMin - margin, rect.xMax + margin, rect.yMax + margin);

        #endregion

        #endregion
    }
}
