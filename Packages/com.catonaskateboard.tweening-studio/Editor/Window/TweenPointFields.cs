using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.TweeningStudio.Editor
{
    /// <summary>Draws exact numeric coordinates for the transform values of a tween point.</summary>
    internal static class TweenPointFields
    {
        #region Methods

        /// <summary>Edits active axes with unbounded numeric fields and displays the remaining values.</summary>
        /// <param name="label">Label and unit of the coordinates.</param>
        /// <param name="value">Current position, rotation or tangent.</param>
        /// <param name="axes">Axes that can be changed here.</param>
        /// <returns>Edited coordinates with the other axes preserved.</returns>
        internal static Vector3 Coordinates(GUIContent label, Vector3 value, TweenAxes axes)
        {
            EditorGUILayout.LabelField(label, EditorStyles.miniLabel);
            using EditorGUI.IndentLevelScope indent = new EditorGUI.IndentLevelScope();
            for (int axis = 0; axis < 3; axis++)
            {
                GUIContent axisLabel = new GUIContent("XYZ"[axis].ToString(), label.tooltip);
                using StudioFieldLayout field = new StudioFieldLayout(axisLabel);
                Rect row = field.GetRect(EditorGUIUtility.singleLineHeight);
                using EditorGUI.DisabledScope locked = new EditorGUI.DisabledScope((axes & (TweenAxes)(1 << axis)) == 0);
                value[axis] = EditorGUI.DelayedFloatField(field.Control(row), field.InlineLabel, value[axis]);
            }
            return value;
        }

        /// <summary>Edits a serialized position or angle vector and leaves Undo to its owner.</summary>
        /// <param name="property">Saved position, angle or tangent vector.</param>
        /// <param name="axes">Axes editable for the selected track or prefab.</param>
        /// <param name="label">Caption override for values whose units need a label.</param>
        internal static void Coordinates(SerializedProperty property, TweenAxes axes, string label = null)
        {
            Vector3 current = property.vector3Value;
            Vector3 next = Coordinates(new GUIContent(label ?? property.displayName, property.tooltip), current, axes);
            if (!next.Equals(current))
                property.vector3Value = next;
        }

        #endregion
    }
}
