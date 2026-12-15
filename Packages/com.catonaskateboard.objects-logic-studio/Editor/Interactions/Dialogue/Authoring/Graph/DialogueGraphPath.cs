using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Caches the sections and editing handles of one graph connection.</summary>
    internal sealed class DialogueGraphPath
    {
        #region State

        private DialogueGraphRoute.Hint[] hints = Array.Empty<DialogueGraphRoute.Hint>();
        private Vector2 from;
        private Vector2 to;
        private bool edited;
        private Vector2[] anchors = Array.Empty<Vector2>();

        #endregion

        #region Properties

        /// <summary>Separate curves between the pins and fixed points.</summary>
        internal Vector2[][] Sections { get; private set; } = Array.Empty<Vector2[]>();
        /// <summary>Current handles, either fixed waypoints or computed obstacle corners.</summary>
        internal Vector2[] Handles { get; private set; } = Array.Empty<Vector2>();

        #endregion

        #region Methods

        #region Routing

        /// <summary>Checks whether cached curves still match the endpoints and saved routing state.</summary>
        /// <param name="start">Source port position.</param>
        /// <param name="end">Destination port position.</param>
        /// <param name="route">Current manual layout of the connection.</param>
        /// <returns>True when the route has the same inputs as the cache.</returns>
        internal bool Matches(Vector2 start, Vector2 end, DialogueWaypoints route)
        {
            if (!start.Equals(from) || !end.Equals(to) || edited != route.Edited || anchors.Length != (route.Points?.Length ?? 0))
                return false;
            for (int index = 0; index < anchors.Length; index++)
                if (!anchors[index].Equals(route.Points[index]))
                    return false;
            return true;
        }

        /// <summary>Reroutes each section through its fixed endpoints and returns handles for the current editing mode.</summary>
        /// <param name="start">Source port position.</param>
        /// <param name="end">Destination port position.</param>
        /// <param name="route">Saved manual points, in travel order.</param>
        /// <param name="obstacles">Graph block rectangles used by the router.</param>
        internal void Build(Vector2 start, Vector2 end, DialogueWaypoints route, IReadOnlyList<Rect> obstacles)
        {
            from = start;
            to = end;
            edited = route.Edited;
            anchors = route.Points is { Length: > 0 } ? (Vector2[])route.Points.Clone() : Array.Empty<Vector2>();
            Sections = new Vector2[anchors.Length + 1][];
            if (hints.Length != Sections.Length)
                hints = new DialogueGraphRoute.Hint[Sections.Length];
            for (int index = 0; index < Sections.Length; index++)
            {
                bool looseStart = index > 0;
                bool looseEnd = index < anchors.Length;
                Vector2 a = looseStart ? anchors[index - 1] : from;
                Vector2 b = looseEnd ? anchors[index] : to;
                Sections[index] = DialogueGraphRoute.Find(a, b, obstacles, hints[index], out hints[index], looseEnd, looseStart);
            }
            for (int index = 0; index < anchors.Length; index++)
                DialogueGraphRoute.SmoothWaypoint(ref Sections[index], ref Sections[index + 1], obstacles);
            Handles = edited ? anchors : DialogueGraphRoute.AutomaticPoints(obstacles, hints[0]);
        }

        /// <summary>Finds the closest point on the visible connection and the section containing it.</summary>
        /// <param name="pointer">Pointer in graph coordinates.</param>
        /// <param name="radius">Maximum picking distance in graph coordinates.</param>
        /// <param name="section">Index for inserting a waypoint in source-to-target order.</param>
        /// <param name="point">Closest point on the selected curve section.</param>
        /// <returns>True when the pointer is close enough to edit the route.</returns>
        internal bool Pick(Vector2 pointer, float radius, out int section, out Vector2 point)
        {
            section = -1;
            point = default;
            float closest = radius * radius;
            for (int index = 0; index < Sections.Length; index++)
            {
                Vector2[] curve = Sections[index];
                for (int sample = 1; sample < curve.Length; sample++)
                {
                    Vector2 start = curve[sample - 1];
                    Vector2 delta = curve[sample] - start;
                    if (delta.sqrMagnitude == 0f)
                        continue;
                    Vector2 projected = start + delta * Mathf.Clamp01(Vector2.Dot(pointer - start, delta) / delta.sqrMagnitude);
                    float distance = (pointer - projected).sqrMagnitude;
                    if (distance > closest)
                        continue;
                    section = index;
                    point = projected;
                    closest = distance;
                }
            }
            return section >= 0;
        }

        /// <summary>Creates a manual route by inserting a fixed point between the chosen endpoints.</summary>
        /// <param name="route">Existing manual points.</param>
        /// <param name="index">Insertion index in the route.</param>
        /// <param name="point">Position to keep fixed.</param>
        /// <returns>Updated manual route.</returns>
        internal static DialogueWaypoints Insert(DialogueWaypoints route, int index, Vector2 point)
        {
            List<Vector2> points = new List<Vector2>(route.Points ?? Array.Empty<Vector2>());
            points.Insert(index, point);
            return new DialogueWaypoints { Edited = true, Points = points.ToArray() };
        }

        /// <summary>Keeps the other points after a handle is removed.</summary>
        /// <param name="index">Index of the handle to remove.</param>
        /// <returns>Manual layout that no longer uses the removed point.</returns>
        internal DialogueWaypoints RemoveHandle(int index)
        {
            List<Vector2> points = new List<Vector2>(Handles);
            points.RemoveAt(index);
            return new DialogueWaypoints { Edited = true, Points = points.ToArray() };
        }

        #endregion

        #endregion
    }
}
