using System;
using UnityEditor;
using UnityEngine.UIElements;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Repaints the focused Player Studio scene view while the pointer is over it.</summary>
    internal sealed class PlayerPreviewNavigation : IDisposable
    {
        #region State

        private readonly SceneView window;
        private readonly VisualElement viewport;
        private bool hovering;
        private double nextFrame;

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Starts tracking pointer movement and Editor updates for the scene view.</summary>
        /// <param name="window">Scene view to repaint.</param>
        /// <param name="viewport">Preview area to watch for pointer entry and exit.</param>
        internal PlayerPreviewNavigation(SceneView window, VisualElement viewport)
        {
            this.window = window;
            this.viewport = viewport;
            viewport.RegisterCallback<MouseEnterEvent>(Enter);
            viewport.RegisterCallback<MouseLeaveEvent>(Leave);
            EditorApplication.update += Update;
        }

        /// <summary>Unhooks updates and pointer events when the view closes or rebuilds.</summary>
        public void Dispose()
        {
            EditorApplication.update -= Update;
            viewport.UnregisterCallback<MouseEnterEvent>(Enter);
            viewport.UnregisterCallback<MouseLeaveEvent>(Leave);
        }

        #endregion

        #region Navigation

        /// <summary>Enables hover repaints when the pointer enters the scene preview.</summary>
        /// <param name="eventData">Pointer entry notification from the viewport.</param>
        private void Enter(MouseEnterEvent eventData)
        {
            hovering = true;
        }

        /// <summary>Stops hover repaints when the pointer leaves the scene preview.</summary>
        /// <param name="eventData">Pointer exit notification from the viewport.</param>
        private void Leave(MouseLeaveEvent eventData)
        {
            hovering = false;
        }

        /// <summary>Repaints up to 60 times a second while the focused scene preview is hovered in Edit Mode.</summary>
        private void Update()
        {
            if (!hovering || EditorApplication.isPlayingOrWillChangePlaymode || EditorWindow.focusedWindow != window
                || EditorApplication.timeSinceStartup < nextFrame)
                return;
            nextFrame = EditorApplication.timeSinceStartup + 1d / 60d;
            window.Repaint();
        }

        #endregion

        #endregion
    }
}
