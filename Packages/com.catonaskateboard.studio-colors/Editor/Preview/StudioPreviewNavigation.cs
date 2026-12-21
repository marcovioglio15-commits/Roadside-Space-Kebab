using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.StudioColors.Editor
{
    /// <summary>Adds Scene View navigation and shortcuts to a placement preview.</summary>
    public sealed class StudioPreviewNavigation
    {
        #region State

        private int control;
        private int releasedControl;
        private int button = -1;
        private bool orbiting;
        private bool dolly;
        private bool fast;
        private bool forward;
        private bool backward;
        private bool left;
        private bool right;
        private bool up;
        private bool down;
        private float speed = 2f;
        private double lastUpdate;
        private double pressedAt;
        private bool rightClick;
        private Vector2 pendingDrag;

        #endregion

        #region Properties

        /// <summary>Whether the preview is handling a camera drag.</summary>
        public bool Active => button >= 0;
        /// <summary>Whether this GUI pass completed a short click on a context item.</summary>
        public bool ContextClick { get; private set; }
        /// <summary>Flight speed in scene units per second.</summary>
        public float Speed
        {
            get => speed;
            set => speed = Mathf.Clamp(value, 0.01f, 1000f);
        }

        #endregion

        #region Methods

        #region Input

        /// <summary>Handles camera gestures and shortcuts while the preview owns the input.</summary>
        /// <param name="rect">Viewport in local GUI coordinates.</param>
        /// <param name="orbit">Camera pitch and yaw to update.</param>
        /// <param name="pivot">Point the view orbits or pans around.</param>
        /// <param name="distance">Camera distance from that point.</param>
        /// <param name="mode">Move, rotate, scale or hand tool index.</param>
        /// <param name="planar">Use pan and zoom with a fixed orthographic view.</param>
        /// <param name="rightButtonNavigation">Whether an unmodified right drag flies the camera.</param>
        /// <param name="rightClickMenu">Whether this right press hit an item that offers context actions.</param>
        /// <param name="scaleMouseSpeed">Whether camera speed also scales mouse movement.</param>
        /// <returns>True when F asks the caller to frame the selection.</returns>
        public bool Handle(Rect rect, ref Vector2 orbit, ref Vector3 pivot, ref float distance, ref int mode, bool planar = false,
            bool rightButtonNavigation = true, bool rightClickMenu = false, bool scaleMouseSpeed = false)
        {
            // Keep an active drag when the pointer leaves the preview. Leave keystrokes to an active text field.
            Event current = Event.current;
            ContextClick = false;
            ClearReleasedControl();
            int identifier = GUIUtility.GetControlID(FocusType.Passive);
            bool inside = rect.Contains(current.mousePosition);
            if (!inside && !Active || current.isKey && EditorGUIUtility.editingTextField && !Active)
                return false;
            fast = current.shift;
            switch (current.type)
            {
                case EventType.MouseDown when GUIUtility.hotControl == 0
                    && (current.button == 2 || current.button == 1 && (rightButtonNavigation || current.alt)
                        || current.button == 0 && (current.alt || mode == 3)):
                    control = identifier;
                    GUIUtility.hotControl = control;
                    GUIUtility.keyboardControl = 0;
                    EditorGUIUtility.editingTextField = false;
                    button = current.button;
                    orbiting = !planar && current.alt && button == 0;
                    dolly = current.alt && button == 1;
                    rightClick = rightClickMenu && button == 1 && !current.alt;
                    pendingDrag = Vector2.zero;
                    pressedAt = lastUpdate = EditorApplication.timeSinceStartup;
                    current.Use();
                    break;
                case EventType.MouseUp when Active && current.button == button:
                    ContextClick = rightClick && inside && !current.alt && EditorApplication.timeSinceStartup - pressedAt <= 0.65d;
                    Release();
                    ClearReleasedControl();
                    if (!ContextClick)
                        current.Use();
                    break;
                case EventType.MouseDrag when Active:
                    Vector2 drag = current.delta;
                    if (rightClick)
                    {
                        pendingDrag += drag;
                        if (pendingDrag.sqrMagnitude < 9f)
                        {
                            current.Use();
                            break;
                        }
                        rightClick = false;
                        drag = pendingDrag;
                    }
                    Drag(drag, ref orbit, ref pivot, ref distance, planar, scaleMouseSpeed ? Mathf.Sqrt(speed / 2f) : 1f);
                    current.Use();
                    break;
                case EventType.ScrollWheel:
                    rightClick = false;
                    if (!planar && button == 1 && !dolly)
                        Speed *= Mathf.Exp(-current.delta.y * 0.12f);
                    else
                        distance = Mathf.Clamp(distance * Mathf.Exp(current.delta.y * 0.06f), 0.02f, 10000f);
                    current.Use();
                    break;
                case EventType.KeyDown:
                case EventType.KeyUp:
                    if (current.keyCode == KeyCode.Escape && Active)
                    {
                        Release();
                        ClearReleasedControl();
                        current.Use();
                    }
                    else if (!planar && button == 1 && !dolly && SetKey(current.keyCode, current.type == EventType.KeyDown))
                    {
                        rightClick = false;
                        current.Use();
                    }
                    else if (!Active && current.type == EventType.KeyDown && !current.alt && !current.control && !current.command)
                        return Shortcut(current, ref mode);
                    break;
            }
            return false;
        }

        /// <summary>Moves continuously while the right mouse button and a flight key are held.</summary>
        /// <param name="orbit">Current camera orientation.</param>
        /// <param name="pivot">View focus moved together with the flying camera.</param>
        /// <returns>True when a new camera position needs repainting.</returns>
        public bool Tick(Vector2 orbit, ref Vector3 pivot)
        {
            // Limit one movement step after an editor stall.
            double now = EditorApplication.timeSinceStartup;
            float delta = Mathf.Min(0.05f, (float)(now - lastUpdate));
            lastUpdate = now;
            if (button != 1 || dolly)
                return false;
            Vector3 direction = new Vector3((right ? 1f : 0f) - (left ? 1f : 0f),
                (up ? 1f : 0f) - (down ? 1f : 0f), (forward ? 1f : 0f) - (backward ? 1f : 0f));
            if (direction.sqrMagnitude == 0f)
                return false;
            pivot += Quaternion.Euler(orbit.x, orbit.y, 0f) * direction.normalized * (speed * (fast ? 4f : 1f) * delta);
            return true;
        }

        /// <summary>Clears the drag and flight keys when the mouse is released, focus is lost or the window closes.</summary>
        public void Release()
        {
            if (control != 0)
                releasedControl = control;
            control = 0;
            button = -1;
            rightClick = false;
            pendingDrag = Vector2.zero;
            forward = backward = left = right = up = down = false;
        }

        /// <summary>Clears a cancelled drag during this preview's own GUI pass.</summary>
        private void ClearReleasedControl()
        {
            if (releasedControl != 0 && GUIUtility.hotControl == releasedControl)
                GUIUtility.hotControl = 0;
            releasedControl = 0;
        }

        #endregion

        #region Gestures

        /// <summary>Applies orbit, free look, pan or dolly with the usual Scene View mouse combinations.</summary>
        /// <param name="delta">Captured pointer movement.</param>
        /// <param name="orbit">Camera pitch and yaw.</param>
        /// <param name="pivot">Camera focus.</param>
        /// <param name="distance">Distance to the focus.</param>
        /// <param name="planar">Whether the camera stays aligned with its view plane.</param>
        /// <param name="sensitivity">Multiplier for mouse movement.</param>
        private void Drag(Vector2 delta, ref Vector2 orbit, ref Vector3 pivot, ref float distance, bool planar, float sensitivity)
        {
            // Free look turns in place. Orbit keeps the focus still and moves the camera around it.
            delta *= sensitivity;
            Quaternion rotation = Quaternion.Euler(orbit.x, orbit.y, 0f);
            if (dolly)
                distance = Mathf.Clamp(distance * Mathf.Exp((delta.x + delta.y) * 0.01f), 0.02f, 10000f);
            else if (!planar && (orbiting || button == 1))
            {
                Vector3 position = pivot - rotation * Vector3.forward * distance;
                orbit.x = Mathf.Clamp(orbit.x + delta.y * 0.3f, -89.9f, 89.9f);
                orbit.y += delta.x * 0.3f;
                if (!orbiting)
                    pivot = position + Quaternion.Euler(orbit.x, orbit.y, 0f) * Vector3.forward * distance;
            }
            else
                pivot += rotation * new Vector3(-delta.x, delta.y, 0f) * distance * 0.0015f;
        }

        /// <summary>Saves whether a flight direction is held.</summary>
        /// <param name="key">Keyboard key received by the focused window.</param>
        /// <param name="pressed">True on key down, false on release.</param>
        /// <returns>True when the key belongs to viewport flight.</returns>
        private bool SetKey(KeyCode key, bool pressed)
        {
            switch (key)
            {
                case KeyCode.W: case KeyCode.UpArrow:
                    forward = pressed;
                    break;
                case KeyCode.S: case KeyCode.DownArrow:
                    backward = pressed;
                    break;
                case KeyCode.A: case KeyCode.LeftArrow:
                    left = pressed;
                    break;
                case KeyCode.D: case KeyCode.RightArrow:
                    right = pressed;
                    break;
                case KeyCode.E:
                    up = pressed;
                    break;
                case KeyCode.Q:
                    down = pressed;
                    break;
                default:
                    return false;
            }
            return true;
        }

        /// <summary>Changes tools with W, E, R or Q, or requests framing with F.</summary>
        /// <param name="current">Keyboard event received over the viewport.</param>
        /// <param name="mode">Current magnet handle mode.</param>
        /// <returns>True when the selected magnet should be framed.</returns>
        private static bool Shortcut(Event current, ref int mode)
        {
            switch (current.keyCode)
            {
                case KeyCode.F:
                    current.Use();
                    return true;
                case KeyCode.W:
                    mode = 0;
                    break;
                case KeyCode.E:
                    mode = 1;
                    break;
                case KeyCode.R:
                    mode = 2;
                    break;
                case KeyCode.Q:
                    mode = 3;
                    break;
                default:
                    return false;
            }
            current.Use();
            return false;
        }

        #endregion

        #endregion
    }
}
