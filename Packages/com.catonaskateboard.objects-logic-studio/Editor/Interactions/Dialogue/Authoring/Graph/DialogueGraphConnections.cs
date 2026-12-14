using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Builds and draws saved dialogue arrows and finds them for the context menu.</summary>
    internal sealed class DialogueGraphConnections
    {
        #region Types

        /// <summary>Associates a visible path with the tree field that saves it.</summary>
        private readonly struct Arrow
        {
            internal readonly DialogueNode Block;
            internal readonly DialogueRow Row;
            internal readonly DialogueInterruptionLink Interruption;
            internal readonly string Name;
            internal readonly DialogueNode Target;

            /// <summary>Creates a graph arrow that can be drawn and edited.</summary>
            /// <param name="block">Source block, if the arrow does not come from Start.</param>
            /// <param name="row">Source entry or return, if applicable.</param>
            /// <param name="interruption">Alternative interruption connection, if applicable.</param>
            /// <param name="name">Name used when links share a menu.</param>
            /// <param name="target">Block at the input pin.</param>
            internal Arrow(DialogueNode block, DialogueRow row, DialogueInterruptionLink interruption, string name, DialogueNode target)
            {
                Block = block;
                Row = row;
                Interruption = interruption;
                Name = name;
                Target = target;
            }

            internal bool Dashed => Interruption != null || Block?.Type == DialogueBlockType.Interruption;

            /// <summary>Reads the saved points for the kind of connection drawn by this arrow.</summary>
            /// <param name="tree">Graph draft that stores the Start connection.</param>
            /// <returns>Manual routing state of the arrow.</returns>
            internal DialogueWaypoints Route(DialogueTree tree) => Interruption?.Route ?? Row?.Route ?? tree.StartRoute;

            /// <summary>Writes the fixed points to the object that owns this connection.</summary>
            /// <param name="tree">Graph draft that stores the Start connection.</param>
            /// <param name="route">Updated waypoint state.</param>
            internal void SetRoute(DialogueTree tree, DialogueWaypoints route)
            {
                if (Interruption != null)
                    Interruption.Route = route;
                else if (Row != null)
                    Row.Route = route;
                else
                    tree.StartRoute = route;
            }
        }

        #endregion

        #region State

        internal static readonly Color DefaultColor = new Color(0.5f, 0.5f, 0.5f);
        private static readonly Color SelectedColor = new Color(0.4f, 0.7f, 0.95f);
        private readonly List<Rect> obstacles = new List<Rect>();
        private readonly List<string> obstacleIds = new List<string>();
        private readonly List<Arrow> arrows = new List<Arrow>();
        private readonly List<(Vector2 from, Vector2 to)> pins = new List<(Vector2, Vector2)>();
        private readonly List<(Vector2 from, Vector2 to)> routedPins = new List<(Vector2, Vector2)>();
        private readonly List<(string block, string row, string target)> links = new List<(string, string, string)>();
        private readonly List<(string block, string row, string target)> routedLinks = new List<(string, string, string)>();
        private Dictionary<(string block, string row, string target), DialogueGraphPath> cached =
            new Dictionary<(string, string, string), DialogueGraphPath>();
        private Dictionary<(string block, string row, string target), DialogueGraphPath> updated =
            new Dictionary<(string, string, string), DialogueGraphPath>();
        private DialogueGraphPath[] paths = Array.Empty<DialogueGraphPath>();
        private (Vector2 from, Vector2 to)[] spreadPins = Array.Empty<(Vector2, Vector2)>();
        private (string block, string row, string target) selectedLink;
        private (string block, string row, string target) draggedLink;
        private int draggedPoint = -1;
        private bool startFromAutomatic;
        private bool movedPoint;
        private Vector2 dragOrigin;
        private Vector2 pointerOrigin;
        private (Vector2 from, Vector2 to, bool looseEnd) previewPins;
        private Vector2[] preview;

        #endregion

        #region Methods

        #region Paths

        /// <summary>Updates the arrow list and reuses paths while the block bounds stay in place.</summary>
        /// <param name="tree">Graph draft that supplies the links.</param>
        /// <param name="layout">Current block positions and sizes.</param>
        internal void Build(DialogueTree tree, DialogueGraphLayout layout)
        {
            bool geometryChanged = obstacles.Count != layout.Blocks.Count + 1 || obstacles[0] != layout.StartRect;
            bool obstacleOrderChanged = obstacleIds.Count != layout.Blocks.Count;
            int index = 0;
            foreach (KeyValuePair<string, Rect> block in layout.Blocks)
            {
                geometryChanged = geometryChanged || block.Value != obstacles[index + 1];
                obstacleOrderChanged = obstacleOrderChanged || block.Key != obstacleIds[index];
                index++;
            }
            if (obstacleOrderChanged)
            {
                obstacleIds.Clear();
                obstacleIds.AddRange(layout.Blocks.Keys);
                cached.Clear();
            }
            if (geometryChanged)
            {
                obstacles.Clear();
                obstacles.Add(layout.StartRect);
                obstacles.AddRange(layout.Blocks.Values);
            }

            arrows.Clear();
            pins.Clear();
            links.Clear();
            if (!string.IsNullOrEmpty(tree.Start) && layout.Blocks.TryGetValue(tree.Start, out Rect start))
                Add(DialogueGraphLayout.StartOutput(layout.StartRect), DialogueGraphLayout.Input(start, false),
                    null, null, null, "Start", Array.Find(tree.Nodes, node => node?.Id == tree.Start));
            foreach (DialogueNode block in tree.Nodes)
            {
                if (block == null || block.End || string.IsNullOrEmpty(block.Id) || !layout.Blocks.TryGetValue(block.Id, out Rect origin))
                    continue;
                if (block.Entries != null)
                    for (int rowIndex = 0; rowIndex < block.Entries.Length; rowIndex++)
                    {
                        DialogueRow row = block.Entries[rowIndex];
                        if (!string.IsNullOrEmpty(row?.Next) && layout.Blocks.TryGetValue(row.Next, out Rect destination))
                            Add(DialogueGraphLayout.Output(origin, rowIndex), DialogueGraphLayout.Input(destination, false),
                                block, row, null, block.Name + " · " + row.Name, Array.Find(tree.Nodes, node => node?.Id == row.Next));
                    }
                if (block.Interruptions != null)
                    foreach (DialogueInterruptionLink link in block.Interruptions)
                    {
                        if (string.IsNullOrEmpty(link?.Target) || !layout.Blocks.TryGetValue(link.Target, out Rect targetRect))
                            continue;
                        DialogueNode target = Array.Find(tree.Nodes, node => node?.Id == link.Target);
                        if (target != null && !target.IsGlobalInterruption)
                            Add(DialogueGraphLayout.InterruptionOutput(origin), DialogueGraphLayout.Input(targetRect, true),
                                block, null, link, block.Name + " → " + target.Name, target);
                    }
            }
            if (geometryChanged || obstacleOrderChanged || PinsChanged())
                RouteArrows(tree, geometryChanged || obstacleOrderChanged);
            else
                for (int pathIndex = 0; pathIndex < paths.Length; pathIndex++)
                {
                    DialogueWaypoints route = arrows[pathIndex].Route(tree);
                    (Vector2 from, Vector2 to) = spreadPins[pathIndex];
                    if (!paths[pathIndex].Matches(from, to, route))
                        paths[pathIndex].Build(from, to, route, obstacles);
                }
        }

        /// <summary>Collects one connection for routing and editing.</summary>
        /// <param name="from">Source pin.</param>
        /// <param name="to">Destination pin.</param>
        /// <param name="block">Source block, or null for Start.</param>
        /// <param name="row">Source entry or return.</param>
        /// <param name="interruption">Alternative interruption link.</param>
        /// <param name="name">Label to show in a shared context menu.</param>
        /// <param name="target">Destination block.</param>
        private void Add(Vector2 from, Vector2 to, DialogueNode block, DialogueRow row, DialogueInterruptionLink interruption,
            string name, DialogueNode target)
        {
            pins.Add((from, to));
            links.Add((block?.Id, row?.Id, target.Id));
            arrows.Add(new Arrow(block, row, interruption, name.Replace('/', '·'), target));
        }

        /// <summary>Checks whether the connected endpoints changed since the last route search.</summary>
        /// <returns>True when a route needs to be recalculated.</returns>
        private bool PinsChanged()
        {
            if (routedPins.Count != pins.Count)
                return true;
            for (int index = 0; index < pins.Count; index++)
                if (!pins[index].Equals(routedPins[index]) || links[index] != routedLinks[index])
                    return true;
            return false;
        }

        /// <summary>Spreads shared pin endpoints and updates each arrow with its own previous detour.</summary>
        /// <param name="tree">Graph draft that stores the fixed points.</param>
        /// <param name="geometryChanged">Whether block movement invalidated the previous routes.</param>
        private void RouteArrows(DialogueTree tree, bool geometryChanged)
        {
            routedPins.Clear();
            routedPins.AddRange(pins);
            routedLinks.Clear();
            routedLinks.AddRange(links);
            preview = null;
            paths = new DialogueGraphPath[pins.Count];
            spreadPins = pins.ToArray();
            SpreadPins(spreadPins, true);
            SpreadPins(spreadPins, false);
            updated.Clear();
            for (int index = 0; index < spreadPins.Length; index++)
            {
                (Vector2 from, Vector2 to) = spreadPins[index];
                (string block, string row, string target) key = links[index];
                if (!cached.TryGetValue(key, out DialogueGraphPath path))
                    path = new DialogueGraphPath();
                DialogueWaypoints route = arrows[index].Route(tree);
                if (geometryChanged || path.Sections.Length == 0 || !path.Matches(from, to, route))
                    path.Build(from, to, route, obstacles);
                paths[index] = path;
                updated[key] = path;
            }
            (cached, updated) = (updated, cached);
        }

        /// <summary>Spreads connections across each shared pin in the order of their opposite endpoints.</summary>
        /// <param name="ends">Endpoints to position within their visible pins.</param>
        /// <param name="output">Whether to spread output or input pins.</param>
        private void SpreadPins((Vector2 from, Vector2 to)[] ends, bool output)
        {
            Dictionary<Vector2, List<int>> groups = new Dictionary<Vector2, List<int>>();
            for (int index = 0; index < pins.Count; index++)
            {
                Vector2 pin = output ? pins[index].from : pins[index].to;
                if (!groups.TryGetValue(pin, out List<int> group))
                {
                    group = new List<int>();
                    groups.Add(pin, group);
                }
                group.Add(index);
            }
            foreach (List<int> group in groups.Values)
            {
                if (group.Count < 2)
                    continue;
                group.Sort((first, second) =>
                {
                    Vector2 a = output ? pins[first].to : pins[first].from;
                    Vector2 b = output ? pins[second].to : pins[second].from;
                    int height = a.y.CompareTo(b.y);
                    return height != 0 ? height : first.CompareTo(second);
                });
                float halfSpan = Mathf.Min(6f, (group.Count - 1) * 2.5f);
                for (int index = 0; index < group.Count; index++)
                {
                    Vector2 offset = Vector2.up * Mathf.Lerp(-halfSpan, halfSpan, (float)index / (group.Count - 1));
                    if (output)
                        ends[group[index]].from += offset;
                    else
                        ends[group[index]].to += offset;
                }
            }
        }

        /// <summary>Includes the arrow detours when fitting the whole tree in the viewport.</summary>
        /// <param name="blocks">Bounds of the graph blocks.</param>
        /// <returns>Bounds covering the blocks and the visible arrows.</returns>
        internal Rect Bounds(Rect blocks)
        {
            Vector2 min = blocks.min;
            Vector2 max = blocks.max;
            foreach (DialogueGraphPath path in paths)
            {
                foreach (Vector2[] section in path.Sections)
                    foreach (Vector2 point in section)
                    {
                        min = Vector2.Min(min, point);
                        max = Vector2.Max(max, point);
                    }
                foreach (Vector2 handle in path.Handles)
                {
                    min = Vector2.Min(min, handle);
                    max = Vector2.Max(max, handle);
                }
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        #endregion

        #region Drawing

        /// <summary>Draws each saved arrow with its color and connection style.</summary>
        /// <param name="tree">Graph draft supplying the Start arrow color.</param>
        /// <param name="viewport">Graph zoom and scroll offset.</param>
        /// <param name="selectedRow">Selected entry ID for the link highlight.</param>
        internal void Draw(DialogueTree tree, ObjectSettingsTreeViewport viewport, string selectedRow)
        {
            for (int index = 0; index < arrows.Count; index++)
            {
                Arrow arrow = arrows[index];
                Color color = ColorOf(tree, arrow) ?? InheritedColor(arrow.Target);
                bool selected = links[index] == selectedLink || arrow.Row?.Id == selectedRow;
                foreach (Vector2[] section in paths[index].Sections)
                    DrawPath(section, viewport, color, arrow.Dashed, selected);
            }
        }

        /// <summary>Draws the selected connection's handles above blocks so covered waypoints can still be recovered.</summary>
        /// <param name="tree">Graph draft that stores the fixed points.</param>
        /// <param name="viewport">Graph zoom and scroll offset.</param>
        internal void DrawHandles(DialogueTree tree, ObjectSettingsTreeViewport viewport)
        {
            int link = links.IndexOf(selectedLink);
            if (link < 0)
                return;
            bool fixedPoints = arrows[link].Route(tree).Edited;
            foreach (Vector2 point in paths[link].Handles)
            {
                Vector2 center = point * viewport.Zoom + viewport.Offset;
                Rect handle = new Rect(center - Vector2.one * 4f, Vector2.one * 8f);
                EditorGUI.DrawRect(handle, new Color(0.13f, 0.13f, 0.13f));
                EditorGUI.DrawRect(new Rect(handle.x + 1f, handle.y + 1f, 6f, 6f),
                    IsBlocked(point) ? new Color(0.97f, 0.55f, 0.3f) : fixedPoints ? SelectedColor : new Color(0.77f, 0.77f, 0.77f));
            }
        }

        /// <summary>Previews the same obstacle-avoiding route followed by the saved connection.</summary>
        /// <param name="from">Source pin.</param>
        /// <param name="to">Hovered pin or pointer.</param>
        /// <param name="viewport">Graph zoom and scroll offset.</param>
        /// <param name="looseEnd">Whether the pointer is over open canvas.</param>
        /// <param name="dashed">Whether the preview represents an interruption path.</param>
        internal void DrawPreview(Vector2 from, Vector2 to, ObjectSettingsTreeViewport viewport, bool looseEnd, bool dashed)
        {
            if (preview == null || previewPins != (from, to, looseEnd))
            {
                previewPins = (from, to, looseEnd);
                preview = DialogueGraphRoute.Find(from, to, obstacles, default, out _, looseEnd);
            }
            DrawPath(preview, viewport, SelectedColor, dashed);
        }

        /// <summary>Draws the curve within the viewport.</summary>
        /// <param name="path">Polyline in graph coordinates.</param>
        /// <param name="viewport">Graph zoom and scroll offset.</param>
        /// <param name="color">Color for the line.</param>
        /// <param name="dashed">Whether to use dashes along the route.</param>
        /// <param name="selected">Whether to thicken the line so its route stands out.</param>
        private static void DrawPath(Vector2[] path, ObjectSettingsTreeViewport viewport, Color color, bool dashed, bool selected = false)
        {
            if (path.Length < 2)
                return;
            Color previous = Handles.color;
            Handles.color = color;
            float width = Mathf.Clamp(viewport.Zoom * 2f, 1f, 2f) + (selected ? 0.8f : 0f);
            Vector3[] screen = new Vector3[path.Length];
            for (int index = 0; index < path.Length; index++)
                screen[index] = path[index] * viewport.Zoom + viewport.Offset;
            if (dashed)
                DrawDashes(screen, width);
            else
                Handles.DrawAAPolyLine(width, screen);

            Handles.color = previous;
        }

        /// <summary>Draws evenly spaced dashes across multiple segments of a sampled curve.</summary>
        /// <param name="path">Curve in viewport coordinates.</param>
        /// <param name="width">Visible stroke width in pixels.</param>
        private static void DrawDashes(Vector3[] path, float width)
        {
            float remaining = 5f;
            bool visible = true;
            for (int index = 1; index < path.Length; index++)
            {
                Vector3 start = path[index - 1];
                Vector3 difference = path[index] - start;
                float length = difference.magnitude;
                Vector3 direction = difference.normalized;
                for (float position = 0f; position < length;)
                {
                    float step = Mathf.Min(remaining, length - position);
                    if (visible)
                        Handles.DrawAAPolyLine(width, start + direction * position, start + direction * (position + step));
                    position += step;
                    remaining -= step;
                    if (remaining > 0.0001f)
                        continue;
                    visible = !visible;
                    remaining = visible ? 5f : 4f;
                }
            }
        }

        #endregion

        #region Waypoint Editing

        /// <summary>Selects a line or captures an editable handle under the pointer.</summary>
        /// <param name="tree">Draft that stores fixed points.</param>
        /// <param name="viewport">Graph pan and zoom.</param>
        /// <param name="insideCanvas">Whether a new selection can start here.</param>
        /// <param name="changed">Callback after a waypoint drag finishes.</param>
        /// <param name="repaint">Canvas repaint request.</param>
        internal void HandlePointer(DialogueTree tree, ObjectSettingsTreeViewport viewport, bool insideCanvas, Action changed, Action repaint)
        {
            Event current = Event.current;
            Vector2 point = viewport.ToTree(current.mousePosition);
            int link = links.IndexOf(draggedLink);
            if (draggedPoint >= 0)
            {
                if (current.type == EventType.MouseUp && current.button == 0 || link < 0)
                {
                    draggedPoint = -1;
                    GUIUtility.hotControl = 0;
                    if (movedPoint)
                        changed();
                    current.Use();
                }
                else if (current.type == EventType.MouseDrag && current.button == 0)
                {
                    Vector2 next = dragOrigin + point - pointerOrigin;
                    DialogueWaypoints route = arrows[link].Route(tree);
                    bool handleExists = startFromAutomatic && !movedPoint || route.Points is not null && draggedPoint < route.Points.Length;
                    if (handleExists && !IsBlocked(next) && (movedPoint || !next.Equals(dragOrigin)))
                    {
                        MoveHandle(tree, arrows[link], next);
                        repaint();
                    }
                    current.Use();
                }
                return;
            }
            if (!insideCanvas || current.type != EventType.MouseDown || current.button != 0 || current.alt)
                return;
            float radius = 6f / viewport.Zoom;
            int selected = links.IndexOf(selectedLink);
            int handle = selected >= 0 ? PickHandle(paths[selected], point, radius) : -1;
            if (handle >= 0)
            {
                draggedLink = selectedLink;
                draggedPoint = handle;
                startFromAutomatic = !arrows[selected].Route(tree).Edited;
                dragOrigin = paths[selected].Handles[handle];
                pointerOrigin = point;
                movedPoint = false;
                GUIUtility.hotControl = GUIUtility.GetControlID(FocusType.Passive);
                current.Use();
                return;
            }
            if (IsBlocked(point))
                return;
            int closest = -1;
            float distance = radius * radius;
            for (int index = 0; index < paths.Length; index++)
                if (paths[index].Pick(point, radius, out _, out Vector2 linePoint)
                    && (linePoint - point).sqrMagnitude <= distance)
                {
                    closest = index;
                    distance = (linePoint - point).sqrMagnitude;
                }
            selectedLink = closest >= 0 ? links[closest] : default;
            if (closest >= 0)
                current.Use();
            repaint();
        }

        /// <summary>Moves a fixed point or converts the dragged automatic corner into a fixed point.</summary>
        /// <param name="tree">Draft storing the connection.</param>
        /// <param name="arrow">Connection being edited.</param>
        /// <param name="point">New fixed position.</param>
        private void MoveHandle(DialogueTree tree, Arrow arrow, Vector2 point)
        {
            if (!movedPoint)
                Undo.RegisterCompleteObjectUndo(tree, "Move dialogue waypoint");
            DialogueWaypoints route = arrow.Route(tree);
            if (startFromAutomatic && !movedPoint)
            {
                route = DialogueGraphPath.Insert(default, 0, point);
                draggedPoint = 0;
            }
            else
                route.Points[draggedPoint] = point;
            arrow.SetRoute(tree, route);
            EditorUtility.SetDirty(tree);
            movedPoint = true;
        }

        /// <summary>Adds the removal action for the handle under the pointer.</summary>
        /// <param name="menu">Context menu being built.</param>
        /// <param name="tree">Draft that holds the connection.</param>
        /// <param name="point">Pointer in graph coordinates.</param>
        /// <param name="radius">Picking radius in graph coordinates.</param>
        /// <param name="changed">Callback after the waypoint is removed.</param>
        /// <returns>True when the pointer hit a waypoint or bend.</returns>
        internal bool AddWaypointContext(GenericMenu menu, DialogueTree tree, Vector2 point, float radius, Action changed)
        {
            int link = links.IndexOf(selectedLink);
            if (link < 0)
                return false;
            int index = PickHandle(paths[link], point, radius);
            if (index < 0)
                return false;
            Arrow arrow = arrows[link];
            DialogueWaypoints updatedRoute = paths[link].RemoveHandle(index);
            menu.AddItem(new GUIContent("Remove Waypoint"), false,
                () => SaveRoute(tree, arrow, updatedRoute, "Remove dialogue waypoint", changed));
            return true;
        }

        /// <summary>Finds the closest visible handle within the picking radius.</summary>
        /// <param name="path">Connection with exposed handles.</param>
        /// <param name="point">Pointer in graph coordinates.</param>
        /// <param name="radius">Picking radius in graph coordinates.</param>
        /// <returns>Handle index or minus one.</returns>
        private static int PickHandle(DialogueGraphPath path, Vector2 point, float radius)
        {
            float distance = radius * radius;
            int picked = -1;
            for (int index = 0; index < path.Handles.Length; index++)
            {
                float candidate = (path.Handles[index] - point).sqrMagnitude;
                if (candidate > distance)
                    continue;
                distance = candidate;
                picked = index;
            }
            return picked;
        }

        /// <summary>Checks whether a point is covered by a block on the canvas.</summary>
        /// <param name="point">Position in graph coordinates.</param>
        /// <returns>True inside a block or the Start marker.</returns>
        private bool IsBlocked(Vector2 point)
        {
            foreach (Rect obstacle in obstacles)
                if (point.x > obstacle.xMin - 2f && point.x < obstacle.xMax + 2f
                    && point.y > obstacle.yMin - 2f && point.y < obstacle.yMax + 2f)
                    return true;
            return false;
        }

        /// <summary>Saves a waypoint edit with Undo.</summary>
        /// <param name="tree">Draft containing the connection.</param>
        /// <param name="arrow">Connection receiving the updated route.</param>
        /// <param name="route">New waypoint layout.</param>
        /// <param name="operation">Undo label for the edit.</param>
        /// <param name="changed">Callback after the edit.</param>
        private static void SaveRoute(DialogueTree tree, Arrow arrow, DialogueWaypoints route, string operation, Action changed)
        {
            if (tree == null)
                return;
            Undo.RecordObject(tree, operation);
            arrow.SetRoute(tree, route);
            EditorUtility.SetDirty(tree);
            changed();
        }

        #endregion

        #region Context Menu

        /// <summary>Adds editing actions for arrows under the pointer.</summary>
        /// <param name="menu">Context menu being built.</param>
        /// <param name="tree">Draft that stores the edits.</param>
        /// <param name="point">Pointer position in graph coordinates.</param>
        /// <param name="radius">Picking radius in graph coordinates.</param>
        /// <param name="changed">Callback after a color or connection changes.</param>
        /// <returns>True when the pointer hit at least one path.</returns>
        internal bool AddContext(GenericMenu menu, DialogueTree tree, Vector2 point, float radius, Action changed)
        {
            List<(int arrow, int section, Vector2 position)> hits = new List<(int, int, Vector2)>();
            for (int arrow = 0; arrow < arrows.Count; arrow++)
                if (paths[arrow].Pick(point, radius, out int section, out Vector2 position))
                    hits.Add((arrow, section, position));
            for (int index = 0; index < hits.Count; index++)
            {
                (int arrowIndex, int section, Vector2 position) = hits[index];
                Arrow arrow = arrows[arrowIndex];
                (string block, string row, string target) key = links[arrowIndex];
                string prefix = hits.Count == 1 ? string.Empty : (index + 1) + ". " + arrow.Name + "/";
                Color? color = ColorOf(tree, arrow);
                DialogueWaypoints route = arrow.Route(tree);
                if (IsBlocked(position))
                    menu.AddDisabledItem(new GUIContent(prefix + "Add Waypoint"));
                else
                    menu.AddItem(new GUIContent(prefix + "Add Waypoint"), false, () =>
                    {
                        selectedLink = key;
                        SaveRoute(tree, arrow, DialogueGraphPath.Insert(route, section, position), "Add dialogue waypoint", changed);
                    });
                if (route.Edited)
                    menu.AddItem(new GUIContent(prefix + "Reset Waypoints"), false,
                        () => SaveRoute(tree, arrow, default, "Reset dialogue waypoints", changed));
                DialogueGraphColors.AddMenu(menu, prefix, color ?? InheritedColor(arrow.Target), color.HasValue, value =>
                {
                    if (tree == null)
                        return;
                    Undo.RecordObject(tree, "Set dialogue arrow color");
                    if (arrow.Interruption != null)
                    {
                        arrow.Interruption.HasColor = value.HasValue;
                        arrow.Interruption.Color = value.GetValueOrDefault();
                    }
                    else if (arrow.Row != null)
                    {
                        arrow.Row.HasColor = value.HasValue;
                        arrow.Row.Color = value.GetValueOrDefault();
                    }
                    else
                    {
                        tree.HasStartColor = value.HasValue;
                        tree.StartColor = value.GetValueOrDefault();
                    }
                    EditorUtility.SetDirty(tree);
                    changed();
                });
                if (arrow.Interruption != null || arrow.Row != null && arrow.Block.Type == DialogueBlockType.Interruption)
                    menu.AddItem(new GUIContent(prefix + "Disconnect"), false, () =>
                    {
                        if (tree == null)
                            return;
                        if (arrow.Interruption != null)
                            DialogueGraphEdits.Disconnect(tree, arrow.Block, arrow.Interruption);
                        else
                            DialogueGraphEdits.Connect(tree, arrow.Row, string.Empty);
                        changed();
                    });
            }
            return hits.Count != 0;
        }

        /// <summary>Reads the custom color saved on the link, if any.</summary>
        /// <param name="tree">Graph draft containing the Start arrow.</param>
        /// <param name="arrow">Saved link being read.</param>
        /// <returns>Custom color or null to use the graph default.</returns>
        private static Color? ColorOf(DialogueTree tree, Arrow arrow)
        {
            if (arrow.Interruption != null)
                return arrow.Interruption.HasColor ? arrow.Interruption.Color : null;
            if (arrow.Row != null)
                return arrow.Row.HasColor ? arrow.Row.Color : null;
            return tree.HasStartColor ? tree.StartColor : null;
        }

        /// <summary>Reads the default arrow color from the destination block.</summary>
        /// <param name="destination">Block receiving the connection.</param>
        /// <returns>Its custom block color, or the default stroke.</returns>
        internal static Color InheritedColor(DialogueNode destination) => destination is { HasColor: true } ? destination.Color : DefaultColor;

        #endregion

        #endregion
    }
}
