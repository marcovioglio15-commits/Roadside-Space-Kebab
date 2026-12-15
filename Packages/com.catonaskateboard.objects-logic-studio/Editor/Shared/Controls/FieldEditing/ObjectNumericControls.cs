using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Draws integer sliders for values stored in interaction drafts.</summary>
    internal static class ObjectNumericControls
    {
        #region Methods

        #region Fields

        /// <summary>Edits an integer through a slider and a number field.</summary>
        /// <param name="property">Integer field in the draft.</param>
        /// <param name="minimum">Lowest value shown on the slider.</param>
        /// <param name="maximum">Highest value shown on the slider.</param>
        internal static void Integer(SerializedProperty property, int minimum = 0, int maximum = 100)
        {
            // A repaint keeps the original value even if it is outside the slider.
            EditorGUI.BeginChangeCheck();
            int value = EditorGUILayout.IntSlider(new GUIContent(property.displayName, property.tooltip), property.intValue, minimum, maximum);
            if (EditorGUI.EndChangeCheck())
                property.intValue = value;
        }

        #endregion

        #endregion
    }
}
