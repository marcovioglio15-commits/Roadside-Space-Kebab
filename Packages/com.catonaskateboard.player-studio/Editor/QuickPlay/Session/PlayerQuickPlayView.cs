using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Shows the Quick Play camera and gives the test player input while the view has control.</summary>
    internal sealed class PlayerQuickPlayView : IDisposable
    {
        #region State

        private readonly EditorWindow window;
        private PlayerCameraRig rig;
        private PlayerInput input;
        private RenderTexture texture;
        private bool ownsInputScope;
        private bool ownsCursorPermission;
        private bool disposed;
        private bool captured;
        private double nextRigSearch;
        private bool waitingForRelease;
        private PlayerCameraSettings settings;

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Hooks updates, focus changes and clicks for one Quick Play view.</summary>
        /// <param name="window">Player Studio window that owns the preview.</param>
        internal PlayerQuickPlayView(EditorWindow window)
        {
            this.window = window;
            EditorApplication.update += Update;
            EditorApplication.focusChanged += HandleApplicationFocus;
            window.rootVisualElement.RegisterCallback<PointerDownEvent>(HandlePointerDown, TrickleDown.TrickleDown);
        }

        /// <summary>Releases input and camera resources when the test ends or the view closes.</summary>
        public void Dispose()
        {
            // Cleanup can run from more than one window or Play callback.
            if (disposed)
                return;
            disposed = true;
            // Stop callbacks before giving up input and the camera texture.
            EditorApplication.update -= Update;
            EditorApplication.focusChanged -= HandleApplicationFocus;
            window.rootVisualElement.UnregisterCallback<PointerDownEvent>(HandlePointerDown, TrickleDown.TrickleDown);
            SetCaptured(false);
            if (rig != null && rig.View != null && rig.View.targetTexture == texture)
                rig.View.targetTexture = null;
            if (ownsInputScope)
                PlayerQuickPlayInputScope.Release();
            ReleaseTexture();
            rig = null;
            input = null;
        }

        /// <summary>Finds the test rig and repaints the view while Quick Play is running.</summary>
        private void Update()
        {
            // Run only for a test started by Player Studio.
            if (disposed || !PlayerQuickPlay.IsActive || !EditorApplication.isPlaying)
                return;
            if (rig == null && EditorApplication.timeSinceStartup >= nextRigSearch)
            {
                // Retry twice per second while waiting for a rig from the test scene.
                nextRigSearch = EditorApplication.timeSinceStartup + 0.5d;
                SetCaptured(false);
                foreach (PlayerCameraRig candidate in UnityEngine.Object.FindObjectsByType<PlayerCameraRig>(FindObjectsInactive.Exclude))
                    if (candidate.gameObject.scene.path == PlayerQuickPlay.ScenePath && candidate.isActiveAndEnabled && candidate.View != null
                        && candidate.Host != null && candidate.Host.MasterPreset != null && candidate.Host.MasterPreset.CameraPreset != null
                        && candidate.Host.MasterPreset.CameraPreset.TryGetSettings(out settings, out _))
                    {
                        rig = candidate;
                        input = candidate.GetComponent<PlayerInput>();
                        if (!ownsInputScope)
                        {
                            PlayerQuickPlayInputScope.Acquire();
                            ownsInputScope = true;
                        }
                        if (texture != null)
                            rig.View.targetTexture = texture;
                        if (input != null)
                            input.DeactivateInput();
                        rig.SetInputFocus(false);
                        window.Focus();
                        break;
                    }
            }

            // Release input when the preview loses focus or Play is paused.
            if (captured && (EditorWindow.focusedWindow != window || EditorApplication.isPaused))
                SetCaptured(false);
            window.Repaint();
        }

        #endregion

        #region Viewport

        /// <summary>Releases input when Unity moves to the background.</summary>
        /// <param name="focused">Whether Unity has become the foreground application.</param>
        private void HandleApplicationFocus(bool focused)
        {
            if (!focused)
                SetCaptured(false);
        }

        /// <summary>Releases gameplay controls when a click falls outside the preview.</summary>
        /// <param name="eventData">Pointer press routed through the window root.</param>
        private void HandlePointerDown(PointerDownEvent eventData)
        {
            if (!captured)
                return;
            VisualElement viewport = window.rootVisualElement.Q("player-game-viewport");
            if (viewport == null || !viewport.worldBound.Contains(eventData.position))
                SetCaptured(false);
        }

        /// <summary>Draws the test camera and handles click to control and Esc to release.</summary>
        internal void Draw()
        {
            // Draw the camera texture and the hint or centered cursor.
            Rect rect = GUILayoutUtility.GetRect(1f, 1f, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            Event current = Event.current;
            if (current.type == EventType.Repaint)
            {
                EnsureTexture(rect);
                EditorGUI.DrawRect(rect, Color.black);
                if (texture != null)
                    GUI.DrawTexture(rect, texture, ScaleMode.StretchToFill, false);
                if (!captured)
                    GUI.Label(new Rect(rect.x + 8f, rect.y + 8f, rect.width - 16f, 24f),
                        new GUIContent("Click to control • Esc to release", "Test the current Player Studio draft in Play Mode."));
                else if (settings.ShowCenteredCursor && ownsCursorPermission && UnityEngine.Cursor.lockState == CursorLockMode.Locked)
                    DrawCursor(rect.center);
            }
            // Focus the preview on mouse down. Give gameplay input back after the click is released.
            if (current.type == EventType.MouseDown && rect.Contains(current.mousePosition))
            {
                window.Focus();
                GUIUtility.keyboardControl = GUIUtility.GetControlID(FocusType.Keyboard);
                waitingForRelease = true;
                current.Use();
            }
            else if (current.type == EventType.MouseUp && waitingForRelease)
            {
                // Consume the entry click so it cannot also use a tool.
                waitingForRelease = false;
                SetCaptured(true);
                current.Use();
            }
            else if (current.type == EventType.KeyDown && current.keyCode == KeyCode.Escape)
            {
                SetCaptured(false);
                current.Use();
            }
        }

        /// <summary>Gives or takes gameplay control from the test player and updates cursor permission.</summary>
        /// <param name="value">True to give the view gameplay control.</param>
        private void SetCaptured(bool value)
        {
            // Wait for the rig before accepting a request to take control.
            if (captured == value || value && rig == null)
                return;
            if (value && settings.LockCursor && settings.LookEnabled && settings.Mode != PlayerCameraMode.Fixed)
            {
                if (!PlayerQuickPlayCursor.TrySetAllowed(true))
                {
                    Debug.LogWarning("This Unity Editor version cannot lock the cursor in the Quick Play view.");
                    return;
                }
                ownsCursorPermission = true;
            }
            captured = value;
            // The rig or input can disappear before the Editor releases control.
            if (input != null)
            {
                if (value)
                    input.ActivateInput();
                else
                    input.DeactivateInput();
            }
            if (rig != null)
                rig.SetInputFocus(value);
            if (!value && ownsCursorPermission)
            {
                PlayerQuickPlayCursor.TrySetAllowed(false);
                ownsCursorPermission = false;
            }
            window.Repaint();
        }

        /// <summary>Creates a camera texture on first draw or after a pixel size change.</summary>
        /// <param name="rect">Available preview area in Editor points.</param>
        private void EnsureTexture(Rect rect)
        {
            // Wait for a camera and a visible preview area before allocating the texture.
            if (rig == null || rig.View == null || rect.width <= 1f || rect.height <= 1f)
                return;
            int width = Mathf.Max(1, Mathf.RoundToInt(rect.width * EditorGUIUtility.pixelsPerPoint));
            int height = Mathf.Max(1, Mathf.RoundToInt(rect.height * EditorGUIUtility.pixelsPerPoint));
            if (texture != null && texture.width == width && texture.height == height)
                return;
            // Detach the old target before releasing the texture.
            rig.View.targetTexture = null;
            ReleaseTexture();
            texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32)
            {
                name = "Player Studio Quick Play",
                hideFlags = HideFlags.HideAndDontSave
            };
            texture.Create();
            rig.View.targetTexture = texture;
            rig.View.aspect = (float)width / height;
        }

        /// <summary>Draws the preset cursor or a simple crosshair over the preview.</summary>
        /// <param name="center">Viewport center in Editor points.</param>
        private void DrawCursor(Vector2 center)
        {
            // Draw over the texture because the camera's OnGUI output is separate.
            Texture2D cursor = settings.CursorTexture;
            if (cursor != null)
                GUI.DrawTexture(new Rect(center.x - cursor.width * 0.5f, center.y - cursor.height * 0.5f, cursor.width, cursor.height), cursor);
            else
            {
                EditorGUI.DrawRect(new Rect(center.x - 7f, center.y - 2f, 14f, 4f), Color.black);
                EditorGUI.DrawRect(new Rect(center.x - 2f, center.y - 7f, 4f, 14f), Color.black);
                EditorGUI.DrawRect(new Rect(center.x - 6f, center.y - 1f, 12f, 2f), Color.white);
                EditorGUI.DrawRect(new Rect(center.x - 1f, center.y - 6f, 2f, 12f), Color.white);
            }
        }

        /// <summary>Frees the preview texture when resizing or closing the view.</summary>
        private void ReleaseTexture()
        {
            if (texture == null)
                return;
            texture.Release();
            UnityEngine.Object.DestroyImmediate(texture);
            texture = null;
        }

        #endregion

        #endregion
    }
}
