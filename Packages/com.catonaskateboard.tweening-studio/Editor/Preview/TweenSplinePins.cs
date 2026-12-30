using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.TweeningStudio.Editor
{
    /// <summary>Draws and picks numbered pins in playback order, even when spline points overlap.</summary>
    internal sealed class TweenSplinePins
    {
        #region Fields

        private readonly List<(Rect Head, Vector2 Anchor, int Number, bool Selected)> visible =
            new List<(Rect, Vector2, int, bool)>();
        private static readonly Color pinColor = new Color(1f, 0.73f, 0.35f);
        private static readonly Color outline = new Color(0.13f, 0.15f, 0.17f);
        private const float height = 17f;
        private const float gap = 3f;
        private GUIStyle numberStyle;

        #endregion

        #region Methods

        /// <summary>Projects the numbered pins and returns the one under the mouse.</summary>
        /// <param name="window">Window holding the points and current selection.</param>
        /// <param name="track">Track representing the target and its coordinate space.</param>
        /// <param name="path">Position spline, if the target has one.</param>
        /// <param name="target">Animated object in the preview.</param>
        /// <param name="pose">Captured binding reference.</param>
        /// <param name="displayOffset">World offset from the pivot to the display origin.</param>
        /// <param name="viewportSize">Width and height shared by drawing and picking.</param>
        /// <param name="pick">Whether to test the current pointer.</param>
        /// <returns>Picked point, or null outside the pins.</returns>
        internal TweenEditorPoint Project(TweenStudioWindow window, TweenTrack track, TweenSpline path, Transform target,
            TweenPreviewPose pose, Vector3 displayOffset, Vector2 viewportSize, bool pick)
        {
            bool repaint = Event.current.type == EventType.Repaint;
            Camera camera = Camera.current;
            if ((!repaint && !pick) || camera == null)
                return null;
            visible.Clear();
            TweenEditorPoint hit = null;
            int index = 0;
            foreach (TweenEditorPoint point in window.EditorPoints)
            {
                index++;
                Vector3 world = target.position + displayOffset;
                if (path != null && !track.PoseOnly)
                {
                    Vector3 position = point.HasPosition ? path.Evaluate(point.Location) : path.Sample(point.Time);
                    world = pose.ToWorld(track, target, position, displayOffset);
                }
                Vector3 projected = camera.WorldToViewportPoint(world);
                if (projected.z <= 0f || projected.x < 0f || projected.x > 1f || projected.y < 0f || projected.y > 1f)
                    continue;
                // Use the same preview-local origin during texture rendering and mouse events.
                Vector2 anchor = new Vector2(projected.x * viewportSize.x, (1f - projected.y) * viewportSize.y);
                float width = index < 100 ? 21f : 30f;
                Rect display = Place(anchor, width, viewportSize);
                visible.Add((display, anchor, index, window.IsSelected(point)));
                if (pick && display.Contains(Event.current.mousePosition))
                    hit = point;
            }
            return hit;
        }

        /// <summary>Draws the projected pins above the preview texture in window GUI coordinates.</summary>
        /// <param name="viewport">Viewport rectangle used for the projection and pointer input.</param>
        internal void DrawOverlay(Rect viewport)
        {
            GUI.BeginGroup(viewport);
            try
            {
                foreach ((Rect head, Vector2 anchor, int number, bool highlighted) in visible)
                    Paint(head, anchor, number, highlighted);
            }
            finally
            {
                GUI.EndGroup();
            }
        }

        /// <summary>Moves overlapping pin heads aside while keeping their stems attached to their anchors.</summary>
        /// <param name="anchor">Screen position of the spline point.</param>
        /// <param name="width">Width needed for its number.</param>
        /// <param name="viewport">Available space for the pins.</param>
        /// <returns>Position of the pin head.</returns>
        private Rect Place(Vector2 anchor, float width, Vector2 viewport)
        {
            float start = Mathf.Clamp(anchor.x - width * 0.5f, gap, Mathf.Max(gap, viewport.x - width - gap));
            float above = anchor.y - height - 12f;
            float y = above >= gap ? above : Mathf.Min(anchor.y + 12f, viewport.y - height - gap);
            Rect display = new Rect(start, y, width, height);
            int rows = 0;
            int index = 0;
            while (index < visible.Count)
            {
                Rect other = visible[index++].Head;
                if (!display.Overlaps(other))
                    continue;
                display.x = other.xMax + gap;
                if (display.xMax > viewport.x - gap)
                {
                    display.x = start;
                    rows++;
                    if (rows > visible.Count)
                        break;
                    float next = y - rows * (height + gap);
                    display.y = next >= gap ? next : viewport.y - height - gap - (rows - 1) * (height + gap);
                    if (display.y < gap)
                        break;
                }
                index = 0;
            }
            return display;
        }

        /// <summary>Paints one pin with its order and a stem tied to the spline.</summary>
        /// <param name="rect">Pin head rectangle.</param>
        /// <param name="anchor">Point that owns the pin.</param>
        /// <param name="index">One-based playback order.</param>
        /// <param name="selected">Whether the point is being edited.</param>
        private void Paint(Rect rect, Vector2 anchor, int index, bool selected)
        {
            Color color = selected ? Color.white : pinColor;
            Vector2 stem = new Vector2(rect.center.x, rect.yMax) - anchor;
            Matrix4x4 matrix = GUI.matrix;
            try
            {
                GUIUtility.RotateAroundPivot(Mathf.Atan2(stem.y, stem.x) * Mathf.Rad2Deg, anchor);
                EditorGUI.DrawRect(new Rect(anchor.x, anchor.y, stem.magnitude, 1f), color);
            }
            finally
            {
                GUI.matrix = matrix;
            }
            EditorGUI.DrawRect(new Rect(anchor.x - 1f, anchor.y - 1f, 3f, 3f), color);
            EditorGUI.DrawRect(rect, outline);
            EditorGUI.DrawRect(new Rect(rect.x + 1f, rect.y + 1f, rect.width - 2f, rect.height - 2f), color);
            numberStyle ??= new GUIStyle(EditorStyles.miniLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                normal = { textColor = outline }
            };
            GUI.Label(rect, index.ToString(), numberStyle);
        }

        #endregion
    }
}
