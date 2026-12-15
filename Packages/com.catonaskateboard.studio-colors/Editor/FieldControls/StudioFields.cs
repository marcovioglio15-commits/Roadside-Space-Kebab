using StudioGUI = CatOnASkateboard.StudioColors.Editor.StudioFieldGUI;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.StudioColors.Editor
{
    /// <summary>Draws named serialized fields and buttons with the shared Studio controls.</summary>
    public static class StudioFields
    {
        #region Methods
        #region Fields
        /// <summary>Draws a series of fields relative to one serialized object or list element.</summary>
        /// <param name="parent">Serialized container holding the fields.</param>
        /// <param name="names">Direct child field names in display order.</param>
        public static void Draw(SerializedProperty parent, params string[] names)
        {
            foreach (string name in names)
            {
                SerializedProperty property = parent.FindPropertyRelative(name);
                if (property != null)
                    StudioGUI.PropertyField(property, true);
            }
        }

        /// <summary>Draws named top-level fields on a preset.</summary>
        /// <param name="data">Serialized preset draft.</param>
        /// <param name="names">Top-level field names in display order.</param>
        public static void Draw(SerializedObject data, params string[] names)
        {
            foreach (string name in names)
            {
                SerializedProperty property = data.FindProperty(name);
                if (property != null)
                    StudioGUI.PropertyField(property, true);
            }
        }

        /// <summary>Draws a button with its label and hover text.</summary>
        /// <param name="label">Visible command text.</param>
        /// <param name="tooltip">Scope of the operation.</param>
        /// <returns>Whether the command was clicked.</returns>
        public static bool Button(string label, string tooltip)
        {
            return StudioButton.Draw(new GUIContent(label, tooltip));
        }
        #endregion
        #endregion
    }
}
