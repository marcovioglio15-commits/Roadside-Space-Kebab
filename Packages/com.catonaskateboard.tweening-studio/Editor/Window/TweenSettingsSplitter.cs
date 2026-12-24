using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.TweeningStudio.Editor
{
    /// <summary>Resizes the settings pane and keeps enough space for the gym viewport.</summary>
    internal sealed class TweenSettingsSplitter
    {
        #region Fields

        internal const float HandleWidth = 6f;
        private const float minimumSettingsWidth = 280f;
        private const float minimumViewportWidth = 300f;
        private const string widthPreference = "CatOnASkateboard.TweeningStudio.SettingsWidth";
        private float preferredWidth;
        private float grabOffset;
        private int capturedControl;

        #endregion

        #region Methods

        /// <summary>Reads the pane width saved after the last drag.</summary>
        internal void Restore() => preferredWidth = EditorPrefs.GetFloat(widthPreference, 344f);

        /// <summary>Fits the saved pane width inside the current editor window.</summary>
        /// <param name="windowWidth">Editor window width in GUI points.</param>
        /// <returns>Width reserved for settings.</returns>
        internal float Width(float windowWidth) => Mathf.Clamp(preferredWidth, minimumSettingsWidth,
            Mathf.Max(minimumSettingsWidth, windowWidth - minimumViewportWidth - HandleWidth));

        /// <summary>Draws the divider and handles a left mouse drag inside this window.</summary>
        /// <param name="divider">Rectangle reserved between the two panels.</param>
        /// <param name="control">Control ID reserved before drawing either panel.</param>
        /// <param name="windowWidth">Editor window width in GUI points.</param>
        /// <returns>True when the editor should repaint after a resize.</returns>
        internal bool Draw(Rect divider, int control, float windowWidth)
        {
            EditorGUIUtility.AddCursorRect(divider, MouseCursor.ResizeHorizontal, control);
            Event current = Event.current;
            if (current.type == EventType.Repaint)
            {
                Color color = capturedControl != 0 ? new Color(0.35f, 0.62f, 0.85f) : new Color(0.36f, 0.36f, 0.36f);
                EditorGUI.DrawRect(new Rect(divider.center.x - 0.5f, divider.y, 1f, divider.height), color);
            }
            switch (current.GetTypeForControl(control))
            {
                case EventType.MouseDown when current.button == 0 && GUIUtility.hotControl == 0 && divider.Contains(current.mousePosition):
                    grabOffset = current.mousePosition.x - Width(windowWidth);
                    capturedControl = control;
                    GUIUtility.hotControl = control;
                    current.Use();
                    return true;
                case EventType.MouseDrag when capturedControl == control:
                    preferredWidth = current.mousePosition.x - grabOffset;
                    preferredWidth = Width(windowWidth);
                    current.Use();
                    return true;
                case EventType.MouseUp when current.button == 0 && capturedControl == control:
                    Release();
                    current.Use();
                    return true;
            }
            return false;
        }

        /// <summary>Releases the pointer and saves the width when a drag ends or the window loses focus.</summary>
        internal void Release()
        {
            if (capturedControl == 0)
                return;
            if (GUIUtility.hotControl == capturedControl)
                GUIUtility.hotControl = 0;
            capturedControl = 0;
            EditorPrefs.SetFloat(widthPreference, preferredWidth);
        }

        #endregion
    }
}
