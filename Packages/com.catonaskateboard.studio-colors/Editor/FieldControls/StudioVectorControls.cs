using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.StudioColors.Editor
{
    /// <summary>Draws a number field and slider for each vector axis.</summary>
    public static class StudioVectorControls
    {
        #region Methods
        #region Drawing

        /// <summary>Draws the axes of a serialized vector without changing its other axes.</summary>
        /// <param name="property">Serialized Vector2, Vector3, or Vector4.</param>
        /// <param name="minimum">Slider's lower guide.</param>
        /// <param name="maximum">Slider's upper guide.</param>
        /// <param name="caption">Optional label to use above the axes.</param>
        public static void Draw(SerializedProperty property, float minimum = -5f, float maximum = 5f, string caption = null)
        {
            // Write an axis only following an edit so an out-of-range value survives repaint.
            EditorGUILayout.LabelField(new GUIContent(caption ?? property.displayName, property.tooltip));
            using StudioIndentScope indent = new StudioIndentScope();
            int count = property.propertyType switch
            {
                SerializedPropertyType.Vector2 => 2,
                SerializedPropertyType.Vector4 => 4,
                _ => 3
            };
            for (int index = 0; index < count; index++)
            {
                string axis = index switch { 0 => "x", 1 => "y", 2 => "z", _ => "w" };
                SerializedProperty coordinate = property.FindPropertyRelative(axis);
                EditorGUI.BeginChangeCheck();
                float value = StudioFieldGUI.FloatField(StudioFieldMenu.Value(coordinate,
                    new GUIContent(axis.ToUpperInvariant(), property.tooltip)), coordinate.floatValue, minimum, maximum);
                if (EditorGUI.EndChangeCheck())
                    coordinate.floatValue = value;
            }
        }

        #endregion
        #endregion
    }
}
