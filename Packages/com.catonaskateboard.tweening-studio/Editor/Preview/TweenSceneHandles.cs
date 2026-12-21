using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CatOnASkateboard.TweeningStudio.Editor
{
    /// <summary>Draws the spline, its editable Bézier controls and independent arrival markers.</summary>
    internal sealed class TweenSceneHandles
    {
        #region Fields

        private static readonly Color pathColor = new Color(0.27f, 0.88f, 0.90f);
        private static readonly Color timeColor = new Color(1f, 0.73f, 0.35f);
        private static readonly Color poseColor = new Color(0.82f, 0.58f, 1f);
        private int undoControl;
        private int pointControl;
        private int releasedControl;
        private Plane pointPlane;
        private Vector3 pointOffset;
        private bool pointMoved;

        #endregion

        #region Methods

        /// <summary>Handles spline input using the active gym's camera and binding.</summary>
        /// <param name="window">Window holding the transient editing selection.</param>
        /// <param name="track">Position track in view.</param>
        /// <param name="path">Path in the track's authored coordinates.</param>
        /// <param name="target">Animated preview target.</param>
        /// <param name="pose">Captured binding reference.</param>
        /// <param name="planar">Use XY handles.</param>
        /// <param name="editable">Whether to accept input.</param>
        /// <param name="contextClick">Whether navigation approved the current right-button release.</param>
        internal void Draw(TweenStudioWindow window, TweenTrack track, TweenSpline path, Transform target, TweenPreviewPose pose,
            bool planar, bool editable, bool contextClick)
        {
            if (editable)
                ClearReleasedControl();
            if (GUIUtility.hotControl == 0)
                undoControl = 0;
            Event current = Event.current;
            bool menu = editable && GUIUtility.hotControl == 0 && current.button == 1 && !current.alt
                && (current.type == EventType.MouseDown || current.type == EventType.MouseUp && contextClick);
            bool draw = current.type == EventType.Repaint;
            CompareFunction depth = Handles.zTest;
            Handles.zTest = CompareFunction.Always;
            try
            {
                float location = -1f;
                int segment = -1;
                if (draw || menu)
                    DrawCurve(track, path, target, pose, menu, out location, out segment);
                if (editable && !track.PoseOnly && pointControl == 0 && window.Point >= 0 && window.Point < path.Points.Length)
                    DrawControls(window, track, path, target, pose, planar);
                DrawMarkers(window, track, path, target, pose, editable, menu, location, segment);
                DragPoint(window, track, path, target, pose, planar, editable);
            }
            finally
            {
                Handles.zTest = depth;
            }
        }

        /// <summary>Lets a knot be selected and dragged directly in the view plane.</summary>
        /// <param name="window">Window holding the selection and working copy.</param>
        /// <param name="track">Position track in view.</param>
        /// <param name="path">Path in the track's authored coordinates.</param>
        /// <param name="target">Animated preview target.</param>
        /// <param name="pose">Captured binding reference.</param>
        /// <param name="planar">Whether the drag plane is XY.</param>
        /// <param name="editable">Whether to accept input.</param>
        private void DragPoint(TweenStudioWindow window, TweenTrack track, TweenSpline path, Transform target,
            TweenPreviewPose pose, bool planar, bool editable)
        {
            int identifier = GUIUtility.GetControlID(FocusType.Passive);
            if (!editable)
                return;
            Event current = Event.current;
            if (current.type == EventType.MouseDown && current.button == 0 && !current.alt && GUIUtility.hotControl == 0)
            {
                int picked = -1;
                float nearest = 64f;
                Vector3 world = default;
                for (int index = 0; index < path.Points.Length; index++)
                {
                    Vector3 candidate = track.PoseOnly ? target.position : pose.ToWorld(track, target, path.Points[index].Position);
                    float distance = (HandleUtility.WorldToGUIPoint(candidate) - current.mousePosition).sqrMagnitude;
                    if (distance > nearest)
                        continue;
                    picked = index;
                    nearest = distance;
                    world = candidate;
                }
                if (picked < 0)
                    return;
                window.SelectPoint(picked);
                if (track.PoseOnly)
                {
                    current.Use();
                    return;
                }
                Ray ray = HandleUtility.GUIPointToWorldRay(current.mousePosition);
                pointPlane = new Plane(planar ? PositionOrientation(track, target) * Vector3.forward : ray.direction, world);
                if (!pointPlane.Raycast(ray, out float distanceAlongRay))
                    return;
                pointOffset = world - ray.GetPoint(distanceAlongRay);
                pointMoved = false;
                pointControl = identifier;
                GUIUtility.hotControl = pointControl;
                current.Use();
            }
            else if (pointControl != 0 && GUIUtility.hotControl == pointControl)
            {
                if (current.type == EventType.MouseUp && current.button == 0)
                {
                    Release();
                    ClearReleasedControl();
                    current.Use();
                }
                else if (current.type == EventType.MouseDrag && window.Point >= 0 && window.Point < path.Points.Length)
                {
                    Ray ray = HandleUtility.GUIPointToWorldRay(current.mousePosition);
                    if (pointPlane.Raycast(ray, out float distanceAlongRay))
                    {
                        TweenSplinePoint point = path.Points[window.Point];
                        Vector3 moved = pose.FromWorld(track, target, ray.GetPoint(distanceAlongRay) + pointOffset);
                        point.Position = Mask(point.Position, moved, planar ? track.Axes & TweenAxes.XY : track.Axes);
                        window.SetPoint(path, point, !pointMoved);
                        pointMoved = true;
                    }
                    current.Use();
                }
            }
        }

        /// <summary>Releases a direct knot drag when the window loses input.</summary>
        internal void Release()
        {
            if (pointControl != 0)
                releasedControl = pointControl;
            pointControl = 0;
        }

        /// <summary>Clears a cancelled drag only while the Tweening Studio window owns input.</summary>
        private void ClearReleasedControl()
        {
            if (releasedControl != 0 && GUIUtility.hotControl == releasedControl)
                GUIUtility.hotControl = 0;
            releasedControl = 0;
        }

        /// <summary>Draws sampled curve segments or finds the closest one to a context click.</summary>
        /// <param name="track">Displayed position track.</param>
        /// <param name="path">Spline to draw or pick.</param>
        /// <param name="target">Preview target defining track coordinates.</param>
        /// <param name="pose">Captured binding reference.</param>
        /// <param name="menu">Whether to pick a context location.</param>
        /// <param name="location">Coordinate picked on the curve, or minus one.</param>
        /// <param name="segment">Index of the picked segment, or minus one.</param>
        private static void DrawCurve(TweenTrack track, TweenSpline path, Transform target, TweenPreviewPose pose,
            bool menu, out float location, out int segment)
        {
            using Handles.DrawingScope color = new Handles.DrawingScope(pathColor);
            float closest = 9f;
            location = -1f;
            segment = -1;
            for (int index = 0; index + 1 < path.Points.Length; index++)
            {
                float segmentStart = path.Points[index].Location;
                float segmentEnd = path.Points[index + 1].Location;
                Vector3 previous = pose.ToWorld(track, target, path.Points[index].Position);
                TweenInterpolation interpolation = path.Points[index].Interpolation;
                int steps = interpolation == TweenInterpolation.Cubic ? 24 : 1;
                for (int sample = 1; sample <= steps; sample++)
                {
                    Vector3 value = steps == 1 ? path.Points[index + 1].Position
                        : path.Evaluate(Mathf.Lerp(segmentStart, segmentEnd, (float)sample / steps));
                    Vector3 next = pose.ToWorld(track, target, value);
                    if (!menu)
                    {
                        if (interpolation == TweenInterpolation.Step)
                            Handles.DrawDottedLine(previous, next, 4f);
                        else
                            Handles.DrawLine(previous, next, 3f);
                    }
                    else
                    {
                        Vector2 start = HandleUtility.WorldToGUIPoint(previous);
                        Vector2 delta = HandleUtility.WorldToGUIPoint(next) - start;
                        Vector2 from = Event.current.mousePosition - start;
                        float t = delta.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(delta, from) / delta.sqrMagnitude) : 0f;
                        float distance = (from - t * delta).magnitude;
                        if (distance < closest)
                        {
                            closest = distance;
                            location = Mathf.Lerp(segmentStart, segmentEnd, (sample - 1 + t) / steps);
                            segment = index;
                        }
                    }
                    previous = next;
                }
            }
        }

        /// <summary>Draws and picks the separate spatial and arrival markers.</summary>
        /// <param name="window">Window owning point and arrival selection.</param>
        /// <param name="track">Displayed position track.</param>
        /// <param name="path">Spline containing the markers.</param>
        /// <param name="target">Preview target defining track coordinates.</param>
        /// <param name="pose">Captured binding reference.</param>
        /// <param name="editable">Whether left clicks can select points.</param>
        /// <param name="menu">Whether to interpret a right click.</param>
        /// <param name="location">Coordinate picked on a curve segment, or minus one.</param>
        /// <param name="segment">Picked segment or minus one.</param>
        private static void DrawMarkers(TweenStudioWindow window, TweenTrack track, TweenSpline path, Transform target,
            TweenPreviewPose pose, bool editable, bool menu, float location, int segment)
        {
            int pointMenu = -1;
            int timingMenu = -1;
            int poseMenu = -1;
            Quaternion cameraRotation = Camera.current != null ? Camera.current.transform.rotation : Quaternion.identity;
            for (int index = 0; index < path.Points.Length; index++)
            {
                Vector3 point = track.PoseOnly ? target.position : pose.ToWorld(track, target, path.Points[index].Position);
                using Handles.DrawingScope color = new Handles.DrawingScope(window.Point == index ? Color.white : pathColor);
                Marker(point, cameraRotation, 0.065f, Handles.DotHandleCap, false);
                if (menu && (HandleUtility.WorldToGUIPoint(point) - Event.current.mousePosition).sqrMagnitude <= 64f)
                    pointMenu = index;
                if (path.Points[index].PoseSteps is { Length: > 0 })
                {
                    Vector3 badge = point + cameraRotation * Vector3.down * HandleUtility.GetHandleSize(point) * 0.23f;
                    using Handles.DrawingScope poseMarker = new Handles.DrawingScope(window.PosePoint == index ? Color.white : poseColor);
                    if (Event.current.type == EventType.Repaint)
                        Handles.DrawLine(point, badge, 1f);
                    if (Marker(badge, cameraRotation, 0.05f, Handles.RectangleHandleCap, editable))
                        window.SelectPoseKey(index);
                    if (menu && (HandleUtility.WorldToGUIPoint(badge) - Event.current.mousePosition).sqrMagnitude <= 64f)
                        poseMenu = index;
                }
            }
            for (int index = 0; index < path.Timing.Length; index++)
            {
                Vector3 point = track.PoseOnly ? target.position : pose.ToWorld(track, target, path.Evaluate(path.Timing[index].Location));
                Vector3 badge = point + cameraRotation * Vector3.up * HandleUtility.GetHandleSize(point) * 0.20f;
                Quaternion diamond = cameraRotation * Quaternion.Euler(0f, 0f, 45f);
                using Handles.DrawingScope color = new Handles.DrawingScope(window.Timing == index ? Color.white : timeColor);
                if (Event.current.type == EventType.Repaint)
                    Handles.DrawLine(point, badge, 1f);
                if (Marker(badge, diamond, 0.045f, Handles.RectangleHandleCap, editable))
                    window.SelectTiming(index);
                if (menu && (HandleUtility.WorldToGUIPoint(badge) - Event.current.mousePosition).sqrMagnitude <= 64f)
                    timingMenu = index;
            }
            if (!menu || timingMenu < 0 && pointMenu < 0 && poseMenu < 0 && segment < 0)
                return;
            if (Event.current.type == EventType.MouseDown)
            {
                window.PathMenuHit = true;
                return;
            }
            window.ShowPathMenu(path, pointMenu, timingMenu, poseMenu, location, segment);
            Event.current.Use();
        }

        /// <summary>Draws a constant-sized cap and optionally gives it a hit target.</summary>
        /// <param name="point">Marker position in the gym.</param>
        /// <param name="rotation">Marker orientation.</param>
        /// <param name="radius">Fraction of the default handle size.</param>
        /// <param name="cap">Native handle shape.</param>
        /// <param name="editable">Whether the marker can receive clicks.</param>
        /// <returns>True when the marker was clicked.</returns>
        private static bool Marker(Vector3 point, Quaternion rotation, float radius, Handles.CapFunction cap, bool editable)
        {
            float size = HandleUtility.GetHandleSize(point) * radius;
            if (editable)
                return Handles.Button(point, rotation, size, size, cap);
            if (Event.current.type == EventType.Repaint)
                cap(0, point, rotation, size, EventType.Repaint);
            return false;
        }

        /// <summary>Moves the selected knot and its incoming and outgoing controls.</summary>
        /// <param name="window">Window accepting the edited point.</param>
        /// <param name="track">Displayed position track.</param>
        /// <param name="path">Spline containing the selected point.</param>
        /// <param name="target">Preview target defining track coordinates.</param>
        /// <param name="pose">Captured binding reference.</param>
        /// <param name="planar">Whether depth is kept fixed.</param>
        private void DrawControls(TweenStudioWindow window, TweenTrack track, TweenSpline path, Transform target,
            TweenPreviewPose pose, bool planar)
        {
            int index = window.Point;
            TweenSplinePoint point = path.Points[index];
            Vector3 world = pose.ToWorld(track, target, point.Position);
            TweenAxes axes = planar ? track.Axes & TweenAxes.XY : track.Axes;
            EditorGUI.BeginChangeCheck();
            Vector3 moved = MoveHandle(world, PositionOrientation(track, target), axes);
            point.Position = Mask(point.Position, pose.FromWorld(track, target, moved), axes);
            if (index > 0 && path.Points[index - 1].Interpolation == TweenInterpolation.Cubic)
                point.Incoming = Control(track, target, pose, point.Position, point.Incoming, axes);
            if (index + 1 < path.Points.Length && point.Interpolation == TweenInterpolation.Cubic)
                point.Outgoing = Control(track, target, pose, point.Position, point.Outgoing, axes);
            if (EditorGUI.EndChangeCheck())
            {
                window.SetPoint(path, point, undoControl == 0);
                undoControl = GUIUtility.hotControl;
            }
        }

        /// <summary>Shows move arrows for the axes that can actually change this position.</summary>
        /// <param name="position">Handle origin in the preview.</param>
        /// <param name="orientation">Frame of reference for the saved coordinates.</param>
        /// <param name="axes">Axes editable with the current track or object.</param>
        /// <returns>Position returned by the native drag handle.</returns>
        internal static Vector3 MoveHandle(Vector3 position, Quaternion orientation, TweenAxes axes)
        {
            if (axes == TweenAxes.XYZ)
                return Handles.PositionHandle(position, orientation);
            float size = HandleUtility.GetHandleSize(position);
            if ((axes & TweenAxes.X) != 0)
                position = Axis(position, orientation * Vector3.right, size, Handles.xAxisColor);
            if ((axes & TweenAxes.Y) != 0)
                position = Axis(position, orientation * Vector3.up, size, Handles.yAxisColor);
            if ((axes & TweenAxes.Z) != 0)
                position = Axis(position, orientation * Vector3.forward, size, Handles.zAxisColor);
            return position;
        }

        /// <summary>Draws a native move arrow for one editable direction.</summary>
        /// <param name="position">Starting point in preview coordinates.</param>
        /// <param name="axis">Direction of travel in preview coordinates.</param>
        /// <param name="size">Size of the arrow.</param>
        /// <param name="color">Unity's color for the axis.</param>
        /// <returns>Point moved along the axis.</returns>
        private static Vector3 Axis(Vector3 position, Vector3 axis, float size, Color color)
        {
            using Handles.DrawingScope scope = new Handles.DrawingScope(color);
            return Handles.Slider(position, axis, size, Handles.ArrowHandleCap, 0f);
        }

        /// <summary>Finds the world orientation of the saved position axes.</summary>
        /// <param name="track">Position track defining its coordinate space.</param>
        /// <param name="target">Preview transform bound to it.</param>
        /// <returns>Orientation of the position handles.</returns>
        private static Quaternion PositionOrientation(TweenTrack track, Transform target)
            => track.Space == TweenSpace.World || target.parent == null ? Quaternion.identity : target.parent.rotation;

        /// <summary>Draws and moves one Bézier control.</summary>
        /// <param name="track">Displayed position track.</param>
        /// <param name="target">Preview target defining track coordinates.</param>
        /// <param name="pose">Captured binding reference.</param>
        /// <param name="origin">Knot in authored coordinates.</param>
        /// <param name="offset">Control offset in authored coordinates.</param>
        /// <param name="axes">Axes editable in the current mode.</param>
        /// <returns>Updated control offset.</returns>
        private static Vector3 Control(TweenTrack track, Transform target, TweenPreviewPose pose, Vector3 origin, Vector3 offset, TweenAxes axes)
        {
            using Handles.DrawingScope color = new Handles.DrawingScope(pathColor);
            Vector3 point = pose.ToWorld(track, target, origin + offset);
            Handles.DrawDottedLine(pose.ToWorld(track, target, origin), point, 4f);
            Vector3 moved = Handles.FreeMoveHandle(point, HandleUtility.GetHandleSize(point) * 0.045f, Vector3.zero, Handles.DotHandleCap);
            return Mask(offset, pose.FromWorld(track, target, moved) - origin, axes);
        }

        /// <summary>Keeps unedited coordinates unchanged.</summary>
        /// <param name="old">Value before the edit.</param>
        /// <param name="value">Candidate value after the edit.</param>
        /// <param name="axes">Editable axes.</param>
        /// <returns>Combined value.</returns>
        private static Vector3 Mask(Vector3 old, Vector3 value, TweenAxes axes) => new Vector3(
            (axes & TweenAxes.X) != 0 ? value.x : old.x,
            (axes & TweenAxes.Y) != 0 ? value.y : old.y,
            (axes & TweenAxes.Z) != 0 ? value.z : old.z);

        #endregion
    }
}
