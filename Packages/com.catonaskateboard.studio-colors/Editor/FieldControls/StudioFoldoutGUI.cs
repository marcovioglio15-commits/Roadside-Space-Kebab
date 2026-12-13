using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.StudioColors.Editor
{
    /// <summary>Draws the default background for foldout headings.</summary>
    public static class StudioFoldoutGUI
    {
        #region Methods

        #region Drawing

        /// <summary>Draws the heading's background and bottom edge in the current editor skin.</summary>
        /// <param name="rect">Complete heading row, including native indentation.</param>
        /// <param name="major">True for the stronger main section style.</param>
        public static void Background(Rect rect, bool major = false)
        {
            // This changes pixels only, so skip layout and input events.
            if (Event.current.type != EventType.Repaint)
                return;
            rect = EditorGUI.IndentedRect(rect);
            Color background = EditorGUIUtility.isProSkin
                ? major ? new Color(0.17f, 0.20f, 0.23f) : new Color(0.27f, 0.28f, 0.29f)
                : major ? new Color(0.65f, 0.70f, 0.75f) : new Color(0.81f, 0.82f, 0.83f);
            EditorGUI.DrawRect(rect, background);
            EditorGUI.DrawRect(new Rect(rect.x, rect.yMax - 1f, rect.width, 1f),
                EditorGUIUtility.isProSkin ? new Color(0f, 0f, 0f, 0.3f) : new Color(0f, 0f, 0f, 0.15f));
        }

        #endregion

        #endregion
    }
}
