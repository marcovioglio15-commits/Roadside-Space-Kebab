using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CatOnASkateboard.TweeningStudio.Editor
{
    /// <summary>Draws the spline, its numbered points and editable Bézier controls.</summary>
    internal sealed class TweenSceneHandles
    {
        #region Fields

        private static readonly Color pathColor = new Color(0.27f, 0.88f, 0.90f);
        private static readonly Color poseColor = new Color(0.82f, 0.58f, 1f);
        private readonly TweenSplinePins pins = new TweenSplinePins();
        private int undoControl;
        private int pointControl;
        private int releasedControl;
        private Plane pointPlane;
        private Vector3 pointOffset;
        private Vector3 dragDisplayOffset;
        private bool pointMoved;

        #endregion

        #region Methods

        /// <summary>Draws pin numbers over the preview after its texture has been painted.</summary>
        /// <param name="viewport">Preview rectangle used by the shared camera.</param>
        internal void DrawPinOverlay(Rect viewport) => pins.DrawOverlay(viewport);

        /// <summary>Handles spline input using the active gym's camera and binding.</summary>
        /// <param name="window">Window holding the transient editing selection.</param>
        /// <param name="track">Track representing the animated target.</param>
        /// <param name="path">Path in the track's authored coordinates, when present.</param>
        /// <param name="target">Animated preview target.</param>
        /// <param name="pose">Captured binding reference.</param>
        /// <param name="viewportSize">Size of the viewport in GUI points.</param>
        /// <param name="meshCenter">Whether to display the spline at the renderer center.</param>
        /// <param name="planar">Use XY handles.</param>
        /// <param name="editable">Whether to accept input.</param>
        /// <param name="contextClick">Whether navigation approved the current right-button release.</param>
        internal void Draw(TweenStudioWindow window, TweenTrack track, TweenSpline path, Transform target, TweenPreviewPose pose, Vector2 viewportSize,
            bool meshCenter, bool planar, bool editable, bool contextClick)
        {
            if (editable)
                ClearReleasedControl();
            if (GUIUtility.hotControl == 0)
                undoControl = 0;
            Event current = Event.current;
            bool menu = editable && GUIUtility.hotControl == 0 && current.button == 1 && !current.alt
                && (current.type == EventType.MouseDown || current.type == EventType.MouseUp && contextClick);
            bool draw = current.type == EventType.Repaint;
            bool select = editable && GUIUtility.hotControl == 0 && current.type == EventType.MouseDown
                && current.button == 0 && !current.alt;
            Vector3 displayOffset = pose.DisplayOffset(target, meshCenter);
            CompareFunction depth = Handles.zTest;
            Handles.zTest = CompareFunction.Always;
            try
            {
                float location = -1f;
                int segment = -1;
                if (path != null && (draw || menu))
                    DrawCurve(track, path, target, pose, displayOffset, menu, out location, out segment);
                TweenEditorPoint pin = pins.Project(window, track, path, target, pose, displayOffset, viewportSize, menu || select);
                DragPoint(window, track, path, target, pose, viewportSize, meshCenter, planar, editable, select ? pin : null);
                if (path != null && editable && !track.PoseOnly && pointControl == 0 && window.SelectedLocation >= 0f)
                    DrawControls(window, track, path, target, pose, displayOffset, planar);
                DrawMarkers(window, track, path, target, pose, displayOffset, viewportSize, editable, menu, pin, location, segment);
            }
            finally
            {
                Handles.zTest = depth;
            }
        }

        /// <summary>Selects a numbered pin and lets its position key follow the pointer.</summary>
        /// <param name="window">Window holding the selection and working copy.</param>
        /// <param name="track">Position track in view.</param>
        /// <param name="path">Path in the track's authored coordinates.</param>
        /// <param name="target">Animated preview target.</param>
        /// <param name="pose">Captured binding reference.</param>
        /// <param name="viewportSize">Size of the preview in GUI points.</param>
        /// <param name="meshCenter">Whether the display origin should follow the renderer after seeking.</param>
        /// <param name="planar">Whether the drag plane is XY.</param>
        /// <param name="editable">Whether to accept input.</param>
        /// <param name="picked">Numbered pin pressed on this event, if any.</param>
        private void DragPoint(TweenStudioWindow window, TweenTrack track, TweenSpline path, Transform target,
            TweenPreviewPose pose, Vector2 viewportSize, bool meshCenter, bool planar, bool editable, TweenEditorPoint picked)
        {
            int identifier = GUIUtility.GetControlID(FocusType.Passive);
            if (!editable)
                return;
            Event current = Event.current;
            if (picked != null)
            {
                GUI.FocusControl(null);
                window.SelectEditorPoint(picked);
                current.Use();
                if (!picked.HasPosition || track.PoseOnly)
                    return;
                Ray ray = PointerRay(current.mousePosition, viewportSize);
                Matrix4x4 basis = TweenPreviewPose.PositionBasis(track, target);
                Vector3 viewNormal = Camera.current.transform.forward;
                Vector3 normal = planar ? Vector3.Cross(basis.GetColumn(0), basis.GetColumn(1)) : viewNormal;
                dragDisplayOffset = pose.DisplayOffset(target, meshCenter);
                Vector3 world = pose.ToWorld(track, target, path.Evaluate(picked.Location), dragDisplayOffset);
                pointPlane = new Plane(normal, world);
                if (!pointPlane.Raycast(ray, out float distanceAlongRay))
                {
                    pointPlane = new Plane(viewNormal, world);
                    if (!pointPlane.Raycast(ray, out distanceAlongRay))
                        return;
                }
                pointOffset = world - ray.GetPoint(distanceAlongRay);
                pointMoved = false;
                pointControl = identifier;
                GUIUtility.hotControl = pointControl;
            }
            else if (pointControl != 0 && GUIUtility.hotControl == pointControl)
            {
                if (current.type == EventType.MouseUp && current.button == 0)
                {
                    Release();
                    ClearReleasedControl();
                    current.Use();
                }
                else if (current.type == EventType.MouseDrag && window.SelectedLocation >= 0f)
                {
                    Ray ray = PointerRay(current.mousePosition, viewportSize);
                    if (pointPlane.Raycast(ray, out float distanceAlongRay))
                    {
                        TweenSplinePoint point = TweenSplineEditing.PointAt(path, window.SelectedLocation, out _);
                        Vector3 moved = pose.FromWorld(track, target, ray.GetPoint(distanceAlongRay) + pointOffset, dragDisplayOffset);
                        Vector3 position = Mask(point.Position, moved, planar ? track.EnabledAxes & TweenAxes.XY : track.EnabledAxes);
                        if (position != point.Position)
                        {
                            point.Position = position;
                            window.SetPoint(path, point, !pointMoved);
                            pointMoved = true;
                        }
                    }
                    current.Use();
                }
            }
        }

        /// <summary>Builds a ray from a pointer in the same viewport coordinates used to draw the pins.</summary>
        /// <param name="pointer">Pointer in preview-local GUI points.</param>
        /// <param name="size">Width and height of the preview in GUI points.</param>
        /// <returns>World ray through the pointer.</returns>
        private static Ray PointerRay(Vector2 pointer, Vector2 size) =>
            Camera.current.ViewportPointToRay(new Vector3(pointer.x / size.x, 1f - pointer.y / size.y));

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
        /// <param name="displayOffset">World offset from the pivot to the display origin.</param>
        /// <param name="menu">Whether to pick a context location.</param>
        /// <param name="location">Coordinate picked on the curve, or minus one.</param>
        /// <param name="segment">Index of the picked segment, or minus one.</param>
        private static void DrawCurve(TweenTrack track, TweenSpline path, Transform target, TweenPreviewPose pose,
            Vector3 displayOffset, bool menu, out float location, out int segment)
        {
            using Handles.DrawingScope color = new Handles.DrawingScope(pathColor);
            float closest = 9f;
            location = -1f;
            segment = -1;
            for (int index = 0; index + 1 < path.Points.Length; index++)
            {
                float segmentStart = path.Points[index].Location;
                float segmentEnd = path.Points[index + 1].Location;
                Vector3 previous = pose.ToWorld(track, target, path.Points[index].Position, displayOffset);
                TweenInterpolation interpolation = path.Points[index].Interpolation;
                int steps = interpolation == TweenInterpolation.Cubic ? 24 : 1;
                for (int sample = 1; sample <= steps; sample++)
                {
                    Vector3 value = steps == 1 ? path.Points[index + 1].Position
                        : path.Evaluate(Mathf.Lerp(segmentStart, segmentEnd, (float)sample / steps));
                    Vector3 next = pose.ToWorld(track, target, value, displayOffset);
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

        /// <summary>Draws and picks numbered pins and the shortcuts to stationary pose steps.</summary>
        /// <param name="window">Window owning the selected point.</param>
        /// <param name="track">Displayed position track.</param>
        /// <param name="path">Position spline, if the target has one.</param>
        /// <param name="target">Preview target defining track coordinates.</param>
        /// <param name="pose">Captured binding reference.</param>
        /// <param name="displayOffset">World offset from the pivot to the display origin.</param>
        /// <param name="viewportSize">Size used to place the numbered pins.</param>
        /// <param name="editable">Whether left clicks can select points.</param>
        /// <param name="menu">Whether to interpret a right click.</param>
        /// <param name="picked">Numbered pin under the mouse, if any.</param>
        /// <param name="location">Coordinate picked on a curve segment, or minus one.</param>
        /// <param name="segment">Picked segment or minus one.</param>
        private void DrawMarkers(TweenStudioWindow window, TweenTrack track, TweenSpline path, Transform target,
            TweenPreviewPose pose, Vector3 displayOffset, Vector2 viewportSize, bool editable, bool menu,
            TweenEditorPoint picked, float location, int segment)
        {
            Event current = Event.current;
            if (menu && picked is { HasPosition: false })
            {
                if (current.type == EventType.MouseDown)
                    window.PathMenuHit = true;
                else
                {
                    window.ShowPosePointMenu(picked);
                    current.Use();
                }
                return;
            }
            if (path == null)
                return;
            float pin = picked?.Location ?? -1f;
            Quaternion cameraRotation = Camera.current != null ? Camera.current.transform.rotation : Quaternion.identity;
            if (!track.PoseOnly && (current.type == EventType.Repaint || editable && current.type == EventType.MouseDown
                && current.button == 0 && !current.alt && GUIUtility.hotControl == 0 && HandleUtility.nearestControl == 0))
                foreach (TweenSplinePoint knot in path.Points)
                {
                    Vector3 world = pose.ToWorld(track, target, knot.Position, displayOffset);
                    Vector3 projected = Camera.current.WorldToViewportPoint(world);
                    if (projected.z <= 0f)
                        continue;
                    using Handles.DrawingScope marker = new Handles.DrawingScope(window.EditsCurvature(knot.Location) ? Color.white : pathColor);
                    if (current.type == EventType.Repaint)
                        Handles.DotHandleCap(0, world, cameraRotation, HandleUtility.GetHandleSize(world) * 0.045f, EventType.Repaint);
                    else if ((new Vector2(projected.x * viewportSize.x, (1f - projected.y) * viewportSize.y)
                        - current.mousePosition).sqrMagnitude <= 36f)
                    {
                        GUI.FocusControl(null);
                        window.SelectCurvePoint(knot.Location);
                        current.Use();
                        break;
                    }
                }
            for (int index = 0; index < path.Points.Length; index++)
            {
                if (path.Points[index].PoseSteps is not { Length: > 0 })
                    continue;
                Vector3 point = track.PoseOnly ? target.position + displayOffset
                    : pose.ToWorld(track, target, path.Points[index].Position, displayOffset);
                Vector3 badge = point + cameraRotation * Vector3.down * HandleUtility.GetHandleSize(point) * 0.23f;
                using Handles.DrawingScope poseMarker = new Handles.DrawingScope(window.PosePoint == index ? Color.white : poseColor);
                if (current.type == EventType.Repaint)
                    Handles.DrawLine(point, badge, 1f);
                if (Marker(badge, cameraRotation, 0.05f, Handles.RectangleHandleCap, editable))
                    window.SelectPoseKey(index);
                if (menu && pin < 0f && (HandleUtility.WorldToGUIPoint(badge) - current.mousePosition).sqrMagnitude <= 64f)
                    pin = path.Points[index].Location;
            }
            if (menu && pin < 0f)
            {
                float nearest = 36f;
                foreach (float point in TweenSplineEditing.PinLocations(path))
                {
                    Vector3 world = track.PoseOnly ? target.position + displayOffset : pose.ToWorld(track, target, path.Evaluate(point), displayOffset);
                    float distance = (HandleUtility.WorldToGUIPoint(world) - current.mousePosition).sqrMagnitude;
                    if (distance > nearest || distance == nearest && pin == window.SelectedLocation)
                        continue;
                    pin = point;
                    nearest = distance;
                }
            }
            if (!menu || pin < 0f && segment < 0)
                return;
            if (current.type == EventType.MouseDown)
            {
                window.PathMenuHit = true;
                return;
            }
            window.ShowPathMenu(path, pin, location, segment);
            current.Use();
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

        /// <summary>Shows move arrows for a selected pin or tangent handles for a selected curve point.</summary>
        /// <param name="window">Window accepting the edited point.</param>
        /// <param name="track">Displayed position track.</param>
        /// <param name="path">Spline containing the selected point.</param>
        /// <param name="target">Preview target defining track coordinates.</param>
        /// <param name="pose">Captured binding reference.</param>
        /// <param name="displayOffset">World offset from the pivot to the display origin.</param>
        /// <param name="planar">Whether depth is kept fixed.</param>
        private void DrawControls(TweenStudioWindow window, TweenTrack track, TweenSpline path, Transform target,
            TweenPreviewPose pose, Vector3 displayOffset, bool planar)
        {
            TweenSplinePoint point = TweenSplineEditing.PointAt(path, window.SelectedLocation, out int index);
            Vector3 world = pose.ToWorld(track, target, point.Position, displayOffset);
            TweenAxes axes = planar ? track.EnabledAxes & TweenAxes.XY : track.EnabledAxes;
            EditorGUI.BeginChangeCheck();
            if (window.EditsCurvature(point.Location))
            {
                if (index < 0 && point.Interpolation == TweenInterpolation.Cubic
                    || index > 0 && path.Points[index - 1].Interpolation == TweenInterpolation.Cubic)
                    point.Incoming = Control(track, target, pose, displayOffset, point.Position, point.Incoming, axes);
                if (point.Location < path.Points[path.Points.Length - 1].Location && point.Interpolation == TweenInterpolation.Cubic)
                    point.Outgoing = Control(track, target, pose, displayOffset, point.Position, point.Outgoing, axes);
            }
            else
                point.Position = MoveHandle(world, point.Position, TweenPreviewPose.PositionBasis(track, target), axes);
            if (EditorGUI.EndChangeCheck())
            {
                window.SetPoint(path, point, undoControl == 0);
                undoControl = GUIUtility.hotControl;
            }
        }

        /// <summary>Shows move arrows for the axes that can actually change this position.</summary>
        /// <param name="origin">Handle origin in the preview.</param>
        /// <param name="value">Starting position in the track's coordinates.</param>
        /// <param name="basis">World-space basis of those coordinates, including parent scale.</param>
        /// <param name="axes">Axes editable with the current track or object.</param>
        /// <returns>Position with only the dragged coordinate changed.</returns>
        internal static Vector3 MoveHandle(Vector3 origin, Vector3 value, Matrix4x4 basis, TweenAxes axes)
        {
            float size = HandleUtility.GetHandleSize(origin);
            if ((axes & TweenAxes.X) != 0)
                value.x = Axis(origin, value.x, basis.GetColumn(0), size, Handles.xAxisColor);
            if ((axes & TweenAxes.Y) != 0)
                value.y = Axis(origin, value.y, basis.GetColumn(1), size, Handles.yAxisColor);
            if ((axes & TweenAxes.Z) != 0)
                value.z = Axis(origin, value.z, basis.GetColumn(2), size, Handles.zAxisColor);
            return value;
        }

        /// <summary>Draws a native move arrow for one editable direction.</summary>
        /// <param name="position">Starting point in preview coordinates.</param>
        /// <param name="value">Starting value in the authored coordinate.</param>
        /// <param name="basis">World vector for one unit of the authored coordinate.</param>
        /// <param name="size">Size of the arrow.</param>
        /// <param name="color">Unity's color for the axis.</param>
        /// <returns>Updated value for this axis only.</returns>
        private static float Axis(Vector3 position, float value, Vector3 basis, float size, Color color)
        {
            float units = basis.magnitude;
            if (units <= 0.0000001f)
                return value;
            Vector3 axis = basis / units;
            using Handles.DrawingScope scope = new Handles.DrawingScope(color);
            Vector3 moved = Handles.Slider(position, axis, size, AxisCap, 0f);
            return value + Vector3.Dot(moved - position, axis) / units;
        }

        /// <summary>Makes both the shaft and tip of the move arrow draggable.</summary>
        /// <param name="id">Slider's input control ID.</param>
        /// <param name="position">Arrow origin in preview coordinates.</param>
        /// <param name="rotation">Arrow direction as a rotation.</param>
        /// <param name="size">Scene handle length.</param>
        /// <param name="eventType">Current drawing or picking pass.</param>
        private static void AxisCap(int id, Vector3 position, Quaternion rotation, float size, EventType eventType)
        {
            if (eventType == EventType.Layout)
            {
                Vector3 shaft = rotation * Vector3.forward * size;
                Vector3 tip = position + shaft;
                float line = HandleUtility.DistanceToLine(position + shaft * 0.15f, tip);
                float head = HandleUtility.DistanceToCircle(tip, size * 0.1f);
                HandleUtility.AddControl(id, Mathf.Min(line, head));
                return;
            }
            Handles.ArrowHandleCap(id, position, rotation, size, eventType);
        }

        /// <summary>Draws and moves one Bézier control.</summary>
        /// <param name="track">Displayed position track.</param>
        /// <param name="target">Preview target defining track coordinates.</param>
        /// <param name="pose">Captured binding reference.</param>
        /// <param name="displayOffset">World offset from the pivot to the display origin.</param>
        /// <param name="origin">Knot in authored coordinates.</param>
        /// <param name="offset">Control offset in authored coordinates.</param>
        /// <param name="axes">Axes editable in the current mode.</param>
        /// <returns>Updated control offset.</returns>
        private static Vector3 Control(TweenTrack track, Transform target, TweenPreviewPose pose, Vector3 displayOffset, Vector3 origin, Vector3 offset, TweenAxes axes)
        {
            using Handles.DrawingScope color = new Handles.DrawingScope(pathColor);
            Vector3 point = pose.ToWorld(track, target, origin + offset, displayOffset);
            Handles.DrawDottedLine(pose.ToWorld(track, target, origin, displayOffset), point, 4f);
            Vector3 moved = Handles.FreeMoveHandle(point, HandleUtility.GetHandleSize(point) * 0.045f, Vector3.zero, Handles.DotHandleCap);
            return moved.Equals(point) ? offset : Mask(offset, pose.FromWorld(track, target, moved, displayOffset) - origin, axes);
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
