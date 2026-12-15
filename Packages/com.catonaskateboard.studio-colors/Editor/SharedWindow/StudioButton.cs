using System;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.StudioColors.Editor
{
    /// <summary>Draws editor buttons at the same indent as the surrounding fields.</summary>
    public static class StudioButton
    {
        #region Layout

        /// <summary>Indents a horizontal row of buttons as one group.</summary>
        public sealed class RowScope : IDisposable
        {
            private readonly EditorGUILayout.HorizontalScope row;
            private readonly EditorGUI.IndentLevelScope indent;

            #region Methods

            /// <summary>Places the indent once at the start of the row.</summary>
            public RowScope()
            {
                row = new EditorGUILayout.HorizontalScope();
                GUILayout.Space(EditorGUI.IndentedRect(new Rect()).x);
                indent = new EditorGUI.IndentLevelScope(-EditorGUI.indentLevel);
            }

            /// <summary>Restores the caller's indentation and closes the command row.</summary>
            public void Dispose()
            {
                indent.Dispose();
                row.Dispose();
            }

            #endregion
        }

        #endregion

        #region Methods

        #region Drawing

        /// <summary>Draws a full-width action in a fixed editor-window footer.</summary>
        /// <param name="label">Button text and tooltip for this draft operation.</param>
        /// <returns>True when the button was clicked.</returns>
        public static bool Footer(GUIContent label)
        {
            return Draw(label, expandWidth: true, minimumHeight: 26f);
        }

        /// <summary>Draws a button wide enough for its label, with the current field indent.</summary>
        /// <param name="label">Command text and tooltip.</param>
        /// <param name="style">Optional native button style.</param>
        /// <param name="expandWidth">Whether the button can fill the row.</param>
        /// <param name="minimumHeight">Minimum button height in pixels.</param>
        /// <returns>True when the command was clicked.</returns>
        public static bool Draw(GUIContent label, GUIStyle style = null, bool expandWidth = false, float minimumHeight = 0f)
        {
            // Include the indent in layout space before drawing the button inside it.
            style ??= GUI.skin.button;
            Vector2 size = style.CalcSize(label);
            Rect rect = GUILayoutUtility.GetRect(size.x + EditorGUI.IndentedRect(new Rect()).x,
                Mathf.Max(Mathf.Max(EditorGUIUtility.singleLineHeight, size.y), minimumHeight), GUILayout.ExpandWidth(expandWidth));
            return GUI.Button(EditorGUI.IndentedRect(rect), label, style);
        }

        #endregion

        #endregion
    }
}
