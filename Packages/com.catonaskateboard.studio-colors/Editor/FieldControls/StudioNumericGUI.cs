using System.Globalization;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.StudioColors.Editor
{
    /// <summary>Draws a suggested slider range beside an exact number field.</summary>
    internal static class StudioNumericGUI
    {
        #region Methods
        #region Drawing

        /// <summary>Draws the field's Header and Space attributes before the custom number row.</summary>
        /// <param name="property">Field whose decorators precede the numeric row.</param>
        internal static void Decorations(SerializedProperty property)
        {
            (string Header, float Space) decorations = StudioPropertySchema.Decorations(property);
            if (decorations.Space > 0f)
                EditorGUILayout.Space(decorations.Space);
            if (string.IsNullOrEmpty(decorations.Header))
                return;
            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField(decorations.Header, EditorStyles.boldLabel);
        }

        /// <summary>Draws a float with its declared range or a default slider from -1 to 1.</summary>
        /// <param name="rect">Complete field row.</param>
        /// <param name="label">Caption and explanatory tooltip.</param>
        /// <param name="value">Current value, possibly outside the suggested interval.</param>
        /// <param name="range">Declared range, or null to use the default slider.</param>
        /// <returns>The unchanged value unless the user edits a control.</returns>
        internal static float Draw(Rect rect, GUIContent label, float value, RangeAttribute range)
        {
            return Draw(rect, label, value, range?.min ?? -1f, range?.max ?? 1f);
        }

        /// <summary>Draws the slider and number field for a float.</summary>
        /// <param name="rect">Complete field row.</param>
        /// <param name="label">Caption and explanatory tooltip.</param>
        /// <param name="value">Current value.</param>
        /// <param name="minimum">Suggested lower endpoint.</param>
        /// <param name="maximum">Suggested upper endpoint.</param>
        /// <returns>Edited float, or the original value on repaint.</returns>
        internal static float Draw(Rect rect, GUIContent label, float value, float minimum, float maximum)
        {
            Rect content = EditorGUI.PrefixLabel(rect, label);
            using EditorGUI.IndentLevelScope indent = new EditorGUI.IndentLevelScope(-EditorGUI.indentLevel);
            Rect number = Controls(content, label, minimum, maximum, value, out float selected, out bool changed);
            return EditorGUI.FloatField(number, changed ? selected : value);
        }

        /// <summary>Rounds slider edits to whole numbers and lets the user type any integer.</summary>
        /// <param name="rect">Field row.</param>
        /// <param name="label">Caption and tooltip.</param>
        /// <param name="value">Current integer, including values too large for exact float conversion.</param>
        /// <param name="minimum">Lower guide.</param>
        /// <param name="maximum">Upper guide.</param>
        /// <returns>The typed integer or the selected slider step.</returns>
        internal static int Draw(Rect rect, GUIContent label, int value, int minimum, int maximum)
        {
            Rect content = EditorGUI.PrefixLabel(rect, label);
            using EditorGUI.IndentLevelScope indent = new EditorGUI.IndentLevelScope(-EditorGUI.indentLevel);
            Rect number = Controls(content, label, minimum, maximum, value, out float selected, out bool changed);
            return EditorGUI.IntField(number, changed ? Mathf.RoundToInt(selected) : value);
        }

        /// <summary>Lays out the number box, slider and range labels according to the available width.</summary>
        /// <param name="content">Value area after the caption.</param>
        /// <param name="label">Field caption.</param>
        /// <param name="minimum">Lower guide.</param>
        /// <param name="maximum">Upper guide.</param>
        /// <param name="value">Value used to position the handle.</param>
        /// <param name="selected">Handle position after drawing.</param>
        /// <param name="changed">True only for a slider edit.</param>
        /// <returns>Rectangle reserved for exact numeric entry.</returns>
        private static Rect Controls(Rect content, GUIContent label, float minimum, float maximum, float value, out float selected, out bool changed)
        {
            // Keep room for the exact number field, including values outside the slider interval.
            string lower = minimum.ToString("G4", CultureInfo.InvariantCulture);
            string upper = maximum.ToString("G4", CultureInfo.InvariantCulture);
            float numberWidth = Mathf.Min(72f, content.width * 0.45f);
            Rect number = new Rect(content.x, content.y, numberWidth, content.height);
            Rect interval = new Rect(number.xMax + 6f, content.y, Mathf.Max(0f, content.width - numberWidth - 6f), content.height);
            float lowerWidth = EditorStyles.miniLabel.CalcSize(new GUIContent(lower)).x + 6f;
            float upperWidth = EditorStyles.miniLabel.CalcSize(new GUIContent(upper)).x + 6f;

            // Show endpoint labels beside the slider when they fit. In very narrow rows show the range as text.
            Rect track = interval;
            if (interval.width >= lowerWidth + upperWidth + 70f)
            {
                EditorGUI.LabelField(new Rect(interval.x, interval.y, lowerWidth, interval.height), lower, EditorStyles.miniLabel);
                EditorGUI.LabelField(new Rect(interval.xMax - upperWidth, interval.y, upperWidth, interval.height), upper, EditorStyles.miniLabel);
                track.xMin += lowerWidth;
                track.xMax -= upperWidth;
            }
            selected = value;
            changed = false;
            if (track.width < 28f)
                EditorGUI.LabelField(interval, new GUIContent(lower + " ... " + upper, label.tooltip), EditorStyles.miniLabel);
            else
            {
                EditorGUI.BeginChangeCheck();
                // Clamp the handle for display. Only a slider edit writes the selected value.
                selected = GUI.HorizontalSlider(track, float.IsFinite(value) ? Mathf.Clamp(value, minimum, maximum) : minimum, minimum, maximum);
                changed = EditorGUI.EndChangeCheck();
            }
            return number;
        }

        /// <summary>Draws a serialized number with Unity's mixed-value and prefab override handling.</summary>
        /// <param name="rect">Complete serialized field row.</param>
        /// <param name="property">Single-precision or 32-bit integer field being edited.</param>
        /// <param name="label">Caption and tooltip.</param>
        /// <param name="range">Declared numeric interval.</param>
        internal static void Property(Rect rect, SerializedProperty property, GUIContent label, RangeAttribute range)
        {
            using EditorGUI.PropertyScope scope = new EditorGUI.PropertyScope(rect, label, property);
            bool mixed = EditorGUI.showMixedValue;
            EditorGUI.showMixedValue = property.hasMultipleDifferentValues;
            EditorGUI.BeginChangeCheck();
            if (property.propertyType == SerializedPropertyType.Integer)
            {
                int value = Draw(rect, scope.content, property.intValue, Mathf.CeilToInt(range?.min ?? 0f), Mathf.FloorToInt(range?.max ?? 100f));
                if (EditorGUI.EndChangeCheck())
                    property.intValue = value;
            }
            else
            {
                float value = Draw(rect, scope.content, property.floatValue, range);
                if (EditorGUI.EndChangeCheck())
                    property.floatValue = value;
            }
            EditorGUI.showMixedValue = mixed;
        }

        #endregion
        #endregion
    }
}
