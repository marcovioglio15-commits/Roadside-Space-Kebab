using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.StudioColors.Editor
{
    /// <summary>Draws a placement preview and uses the same camera for rendering and handle input.</summary>
    public sealed class StudioLayoutViewport : IDisposable
    {
        #region State

        private static readonly GUIContent[] tools =
        {
            new GUIContent("Move", "Move the selected point (W)."),
            new GUIContent("Rotate", "Rotate the selected point (E)."),
            new GUIContent("Scale", "Scale the selected placement (R)."),
            new GUIContent("Hand", "Pan the view with the left mouse button (Q).")
        };
        private static readonly GUIContent navigationHint = new GUIContent("RMB + WASD/QE · Alt + drag · F",
            "Right drag looks and flies. Alt + left drag orbits. Middle drag pans. F frames the selection or layout.");

        private readonly PreviewRenderUtility preview;
        // Native picking normally belongs to Scene View. Save its distance so a preview cannot change its hover search.
        private static readonly FieldInfo pickDistance = typeof(HandleUtility).GetField("s_NearestDistance", BindingFlags.Static | BindingFlags.NonPublic);
        private static readonly FieldInfo pickControl = typeof(HandleUtility).GetField("s_NearestControl", BindingFlags.Static | BindingFlags.NonPublic);
        private Rect lastRect;
        private int handleControl;
        private int nearestHandle;
        private int releasedHandle;

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Creates the common camera and lighting settings for placement previews.</summary>
        public StudioLayoutViewport()
        {
            preview = CreateRenderer();
        }

        /// <summary>Creates a renderer with the shared Studio background and lighting.</summary>
        /// <param name="background">Optional background supplied by a preview such as Dialogue.</param>
        /// <returns>Renderer owned and released by the caller.</returns>
        public static PreviewRenderUtility CreateRenderer(Color? background = null)
        {
            PreviewRenderUtility renderer = new PreviewRenderUtility();
            renderer.cameraFieldOfView = 35f;
            renderer.camera.clearFlags = CameraClearFlags.Color;
            renderer.camera.backgroundColor = background ?? new Color(0.12f, 0.13f, 0.15f);
            renderer.ambientColor = Color.gray;
            return renderer;
        }

        /// <summary>Destroys the private preview scene and render target when the window closes.</summary>
        public void Dispose()
        {
            ReleaseInput();
            preview.Cleanup();
        }

        /// <summary>Moves a visual object into this viewport's private scene.</summary>
        /// <param name="instance">Temporary game object owned by the caller.</param>
        public void AddPreviewObject(GameObject instance)
        {
            preview.AddSingleGO(instance);
        }

        /// <summary>Releases native handle capture when the preview loses focus.</summary>
        public void ReleaseInput()
        {
            if (handleControl != 0)
                releasedHandle = handleControl;
            handleControl = nearestHandle = 0;
        }

        #endregion

        #region Drawing

        /// <summary>Draws the tools supported by this preview and resets unsupported choices to Move.</summary>
        /// <param name="mode">Current Move, Rotate, Scale or Hand index.</param>
        /// <param name="rotate">Whether the selected point has an orientation.</param>
        /// <param name="scale">Whether the selected point has an editable scale.</param>
        public static void DrawTools(ref int mode, bool rotate = true, bool scale = false)
        {
            if (mode == 1 && !rotate || mode == 2 && !scale)
                mode = 0;
            for (int index = 0; index < tools.Length; index++)
                if ((index != 1 || rotate) && (index != 2 || scale)
                    && GUILayout.Toggle(mode == index, tools[index], EditorStyles.toolbarButton, GUILayout.Width(52f)))
                    mode = index;
        }

        /// <summary>Displays navigation shortcuts in each placement preview.</summary>
        public static void DrawNavigationHint()
        {
            GUILayout.Label(navigationHint, EditorStyles.miniLabel);
        }

        /// <summary>Keeps the last drawn viewport bounds for handle events during Layout.</summary>
        /// <param name="measured">Viewport rectangle returned by the caller's layout.</param>
        /// <returns>Stable viewport in window GUI points.</returns>
        public Rect ResolveRect(Rect measured)
        {
            // Handle picking still needs real bounds when GUILayout supplies a placeholder.
            if (Event.current.type == EventType.Repaint)
                lastRect = measured;
            return lastRect;
        }

        /// <summary>Converts a point from the handle viewport to screen coordinates.</summary>
        /// <param name="local">Point relative to the preview's top-left corner.</param>
        /// <returns>Position in screen GUI points.</returns>
        public Vector2 HandleToScreenPoint(Vector2 local) => GUIUtility.GUIToScreenPoint(lastRect.position + local);

        /// <summary>Sets the preview camera once for this event, then renders on repaint or handles input.</summary>
        /// <typeparam name="T">Layout context shared by mesh and handle drawing.</typeparam>
        /// <param name="rect">Viewport in window GUI points.</param>
        /// <param name="orbit">Current pitch and yaw in degrees.</param>
        /// <param name="pivot">Focus in preview space.</param>
        /// <param name="distance">Camera distance from the focus.</param>
        /// <param name="context">Current layout settings.</param>
        /// <param name="meshes">Callback that submits cached preview meshes.</param>
        /// <param name="handles">Callback that draws or updates the current handles.</param>
        /// <param name="orthographic">Whether the viewport uses an orthographic projection.</param>
        public void Draw<T>(Rect rect, Vector2 orbit, Vector3 pivot, float distance, T context,
            Action<PreviewRenderUtility, T> meshes, Action<T> handles, bool orthographic = false)
        {
            if (rect.width < 2f || rect.height < 2f)
                return;

            if (releasedHandle != 0 && GUIUtility.hotControl == releasedHandle)
                GUIUtility.hotControl = 0;
            releasedHandle = 0;
            Camera camera = preview.camera;
            Quaternion rotation = Quaternion.Euler(orbit.x, orbit.y, 0f);
            camera.transform.SetPositionAndRotation(pivot - rotation * Vector3.forward * distance, rotation);
            camera.orthographic = orthographic;
            if (orthographic)
                camera.orthographicSize = distance * Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * 0.5f);
            camera.nearClipPlane = Mathf.Max(0.001f, distance * 0.001f);
            camera.farClipPlane = Mathf.Max(100f, distance * 20f);
            camera.aspect = rect.width / rect.height;
            Camera previous = Camera.current;
            int previousNearest = pickControl?.GetValue(null) is int control ? control : HandleUtility.nearestControl;
            object previousDistance = pickDistance?.GetValue(null);
            Matrix4x4 matrix = GUI.matrix;
            try
            {
                pickDistance?.SetValue(null, 5f);
                HandleUtility.nearestControl = Event.current.type == EventType.Layout ? 0 : nearestHandle;
                if (Event.current.type == EventType.Repaint)
                {
                    GUI.BeginGroup(rect);
                    try
                    {
                        Render(new Rect(0f, 0f, rect.width, rect.height), context, meshes, handles);
                    }
                    finally
                    {
                        GUI.EndGroup();
                    }
                }
                else
                    HandleInput(rect, camera, context, handles);
            }
            finally
            {
                Camera.SetupCurrent(previous);
                HandleUtility.nearestControl = previousNearest;
                if (previousDistance != null)
                    pickDistance.SetValue(null, previousDistance);
                GUI.matrix = matrix;
            }
        }

        /// <summary>Routes picking and drag events through the same camera projection as the preview.</summary>
        /// <typeparam name="T">Current layout context.</typeparam>
        /// <param name="rect">Viewport in window GUI points.</param>
        /// <param name="camera">Camera showing the preview.</param>
        /// <param name="context">Layout passed to the handles.</param>
        /// <param name="handles">Handle drawing and input callback.</param>
        private void HandleInput<T>(Rect rect, Camera camera, T context, Action<T> handles)
        {
            Event current = Event.current;
            EventType type = current.type;
            bool layout = type == EventType.Layout;
            Vector2 mouse = current.mousePosition;
            bool inside = rect.Contains(mouse);
            bool ignored = current.isMouse && !inside
                && (handleControl == 0 || GUIUtility.hotControl != handleControl);
            int previousControl = GUIUtility.hotControl;
            if (ignored)
                current.type = EventType.Ignore;
            // HandleUtility expects mouse points and camera pixels to share an origin. Feed it preview-local
            // coordinates outside a clip group so its ray conversion cannot reintroduce the viewport offset.
            float pixels = EditorGUIUtility.pixelsPerPoint;
            RenderTexture target = camera.targetTexture;
            Rect previousRect = camera.pixelRect;
            camera.targetTexture = null;
            camera.pixelRect = new Rect(0f, 0f, rect.width * pixels, rect.height * pixels);
            current.mousePosition = mouse - rect.position;
            try
            {
                DrawHandles(camera, context, handles);
                if (layout)
                    nearestHandle = inside ? HandleUtility.nearestControl : 0;
            }
            finally
            {
                camera.targetTexture = target;
                camera.pixelRect = previousRect;
                current.mousePosition = mouse;
                if (ignored)
                    current.type = type;
                if (GUIUtility.hotControl == 0)
                    handleControl = 0;
                else if (!ignored && previousControl == 0)
                    handleControl = GUIUtility.hotControl;
            }
        }

        /// <summary>Renders the geometry and handle overlay into a single preview texture.</summary>
        /// <typeparam name="T">Layout context for the render callbacks.</typeparam>
        /// <param name="rect">Viewport in window GUI points.</param>
        /// <param name="context">Current layout settings.</param>
        /// <param name="meshes">Callback that submits the visible meshes.</param>
        /// <param name="handles">Callback that draws the handle overlay.</param>
        private void Render<T>(Rect rect, T context, Action<PreviewRenderUtility, T> meshes, Action<T> handles)
        {
            // Draw geometry and handles inside the same clipped preview.
            preview.BeginPreview(rect, GUIStyle.none);
            Texture texture;
            try
            {
                meshes(preview, context);
                preview.Render(true, false);
                RenderTexture.active = preview.camera.targetTexture;
                DrawHandles(preview.camera, context, handles);
            }
            finally
            {
                texture = preview.EndPreview();
            }
            GUI.DrawTexture(rect, texture, ScaleMode.StretchToFill, false);
        }

        /// <summary>Draws the native handles using the preview camera and an identity matrix.</summary>
        /// <typeparam name="T">Layout context used by the handle callback.</typeparam>
        /// <param name="camera">Configured preview camera.</param>
        /// <param name="context">Current layout settings.</param>
        /// <param name="handles">Callback that draws or updates the current handles.</param>
        private static void DrawHandles<T>(Camera camera, T context, Action<T> handles)
        {
            using Handles.DrawingScope scope = new Handles.DrawingScope(Matrix4x4.identity);
            Handles.SetCamera(camera);
            handles(context);
        }

        #endregion

        #endregion
    }
}

