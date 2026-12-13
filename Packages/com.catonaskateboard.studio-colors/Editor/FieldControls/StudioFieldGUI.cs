using System;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.StudioColors.Editor
{
    /// <summary>Draws Studio fields with shared layout, colors and context menus.</summary>
    public static class StudioFieldGUI
    {
        #region Methods
        #region Scalars

        /// <summary>Draws a toggle that can copy or paste a Boolean value.</summary>
        /// <param name="label">Field caption and tooltip.</param>
        /// <param name="value">Current value.</param>
        /// <param name="options">Optional layout constraints.</param>
        /// <returns>Current or edited toggle value.</returns>
        public static bool Toggle(GUIContent label, bool value, params GUILayoutOption[] options)
        {
            using StudioFieldLayout layout = new StudioFieldLayout(label);
            Rect row = layout.GetRect(EditorGUIUtility.singleLineHeight, options);
            using StudioFieldColors colors = new StudioFieldColors(row, StudioFieldColors.Key(StudioFieldMenu.NextProperty, label.text));
            Rect rect = layout.Control(row);
            return EditorGUI.Toggle(rect, layout.InlineLabel, StudioValueMenu.Edit(row, label, value));
        }

        /// <summary>Draws an integer field with a slider using the field's Range or the default limits.</summary>
        /// <param name="label">Field caption and tooltip.</param>
        /// <param name="value">Current value.</param>
        /// <param name="options">Optional layout constraints.</param>
        /// <returns>Current or edited integer.</returns>
        public static int IntField(GUIContent label, int value, params GUILayoutOption[] options)
        {
            RangeAttribute range = StudioPropertySchema.Range(StudioFieldMenu.NextProperty);
            return IntField(label, value, Mathf.CeilToInt(range?.min ?? 0f), Mathf.FloorToInt(range?.max ?? 100f), options);
        }

        /// <summary>Draws an integer field with caller-supplied slider limits.</summary>
        /// <param name="label">Field caption and tooltip.</param>
        /// <param name="value">Current integer.</param>
        /// <param name="minimum">Lowest value shown on the slider.</param>
        /// <param name="maximum">Highest value shown on the slider.</param>
        /// <param name="options">Optional layout constraints.</param>
        /// <returns>Current, typed, selected or pasted integer.</returns>
        public static int IntField(GUIContent label, int value, int minimum, int maximum, params GUILayoutOption[] options)
        {
            using StudioFieldLayout layout = new StudioFieldLayout(label);
            Rect row = layout.GetRect(EditorGUIUtility.singleLineHeight, options);
            using StudioFieldColors colors = new StudioFieldColors(row, StudioFieldColors.Key(StudioFieldMenu.NextProperty, label.text));
            Rect rect = layout.Control(row);
            return StudioNumericGUI.Draw(rect, layout.InlineLabel, StudioValueMenu.Edit(row, label, value), minimum, maximum);
        }

        /// <summary>Draws a float field with a slider using the field's Range or the default limits.</summary>
        /// <param name="label">Field caption and tooltip.</param>
        /// <param name="value">Current value.</param>
        /// <param name="options">Optional layout constraints.</param>
        /// <returns>Current or edited float.</returns>
        public static float FloatField(GUIContent label, float value, params GUILayoutOption[] options)
        {
            return FloatField(label, value, StudioPropertySchema.Range(StudioFieldMenu.NextProperty), options);
        }

        /// <summary>Uses the settings type's Range for a float edited outside a serialized field.</summary>
        /// <typeparam name="T">Settings class declaring the field.</typeparam>
        /// <param name="label">Field caption and tooltip.</param>
        /// <param name="value">Current draft value.</param>
        /// <param name="field">Declared field name or nested path.</param>
        /// <param name="options">Optional layout constraints.</param>
        /// <returns>Edited float, or the original value on repaint.</returns>
        public static float FloatField<T>(GUIContent label, float value, string field, params GUILayoutOption[] options)
        {
            return FloatField(label, value, StudioPropertySchema.Range(typeof(T), field), options);
        }

        /// <summary>Draws the float using the given Range attribute and the shared field menu.</summary>
        /// <param name="label">Field caption and tooltip.</param>
        /// <param name="value">Current value.</param>
        /// <param name="range">Cached declared interval, or null for unbounded fields.</param>
        /// <param name="options">Optional layout constraints.</param>
        /// <returns>The edited scalar.</returns>
        private static float FloatField(GUIContent label, float value, RangeAttribute range, params GUILayoutOption[] options)
        {
            using StudioFieldLayout layout = new StudioFieldLayout(label);
            Rect row = layout.GetRect(EditorGUIUtility.singleLineHeight, options);
            using StudioFieldColors colors = new StudioFieldColors(row, StudioFieldColors.Key(StudioFieldMenu.NextProperty, label.text));
            Rect rect = layout.Control(row);
            return StudioNumericGUI.Draw(rect, layout.InlineLabel, StudioValueMenu.Edit(row, label, value), range);
        }

        /// <summary>Draws a float with caller-supplied slider limits and an exact number field.</summary>
        /// <param name="label">Field caption and tooltip.</param>
        /// <param name="value">Current configured value.</param>
        /// <param name="minimum">Suggested lower endpoint.</param>
        /// <param name="maximum">Suggested upper endpoint.</param>
        /// <param name="options">Optional layout constraints.</param>
        /// <returns>Edited float, or the original value on repaint.</returns>
        public static float FloatField(GUIContent label, float value, float minimum, float maximum, params GUILayoutOption[] options)
        {
            using StudioFieldLayout layout = new StudioFieldLayout(label);
            Rect row = layout.GetRect(EditorGUIUtility.singleLineHeight, options);
            using StudioFieldColors colors = new StudioFieldColors(row, StudioFieldColors.Key(StudioFieldMenu.NextProperty, label.text));
            Rect rect = layout.Control(row);
            return StudioNumericGUI.Draw(rect, layout.InlineLabel, StudioValueMenu.Edit(row, label, value), minimum, maximum);
        }

        /// <summary>Draws a single-line text field with the shared clipboard.</summary>
        /// <param name="label">Field caption and tooltip.</param>
        /// <param name="value">Current value.</param>
        /// <param name="options">Optional layout constraints.</param>
        /// <returns>Current or edited text.</returns>
        public static string TextField(GUIContent label, string value, params GUILayoutOption[] options)
        {
            using StudioFieldLayout layout = new StudioFieldLayout(label);
            Rect row = layout.GetRect(EditorGUIUtility.singleLineHeight, options);
            using StudioFieldColors colors = new StudioFieldColors(row, StudioFieldColors.Key(StudioFieldMenu.NextProperty, label.text));
            Rect rect = layout.Control(row);
            return EditorGUI.TextField(rect, layout.InlineLabel, StudioValueMenu.Edit(row, label, value));
        }

        /// <summary>Draws a two-axis vector field that can copy or paste the whole vector.</summary>
        /// <param name="label">Field caption and tooltip.</param>
        /// <param name="value">Current value.</param>
        /// <param name="options">Optional layout constraints.</param>
        /// <returns>Current or edited vector.</returns>
        public static Vector2 Vector2Field(GUIContent label, Vector2 value, params GUILayoutOption[] options)
        {
            using StudioFieldLayout layout = new StudioFieldLayout(label);
            Rect row = layout.GetRect(EditorGUIUtility.wideMode ? EditorGUIUtility.singleLineHeight : EditorGUIUtility.singleLineHeight * 2f, options);
            using StudioFieldColors colors = new StudioFieldColors(row, StudioFieldColors.Key(StudioFieldMenu.NextProperty, label.text));
            Rect rect = layout.Control(row);
            return EditorGUI.Vector2Field(rect, layout.InlineLabel, StudioValueMenu.Edit(row, label, value));
        }

        /// <summary>Draws a three-axis vector field that can copy or paste the whole vector.</summary>
        /// <param name="label">Field caption and tooltip.</param>
        /// <param name="value">Current value.</param>
        /// <param name="options">Optional layout constraints.</param>
        /// <returns>Current or edited vector.</returns>
        public static Vector3 Vector3Field(GUIContent label, Vector3 value, params GUILayoutOption[] options)
        {
            using StudioFieldLayout layout = new StudioFieldLayout(label);
            Rect row = layout.GetRect(EditorGUIUtility.wideMode ? EditorGUIUtility.singleLineHeight : EditorGUIUtility.singleLineHeight * 2f, options);
            using StudioFieldColors colors = new StudioFieldColors(row, StudioFieldColors.Key(StudioFieldMenu.NextProperty, label.text));
            Rect rect = layout.Control(row);
            return EditorGUI.Vector3Field(rect, layout.InlineLabel, StudioValueMenu.Edit(row, label, value));
        }

        /// <summary>Draws the Unity color picker with Copy and Paste for the whole color.</summary>
        /// <param name="label">Field caption and tooltip.</param>
        /// <param name="value">Current value.</param>
        /// <param name="options">Optional layout constraints.</param>
        /// <returns>Current or edited color.</returns>
        public static Color ColorField(GUIContent label, Color value, params GUILayoutOption[] options)
        {
            using StudioFieldLayout layout = new StudioFieldLayout(label);
            Rect row = layout.GetRect(EditorGUIUtility.singleLineHeight, options);
            using StudioFieldColors colors = new StudioFieldColors(row, StudioFieldColors.Key(StudioFieldMenu.NextProperty, label.text));
            Rect rect = layout.Control(row);
            return EditorGUI.ColorField(rect, layout.InlineLabel, StudioValueMenu.Edit(row, label, value));
        }

        /// <summary>Draws enum choices and accepts a paste of the same enum type.</summary>
        /// <param name="label">Field caption and tooltip.</param>
        /// <param name="value">Current value.</param>
        /// <param name="options">Optional layout constraints.</param>
        /// <returns>Current or edited enum value.</returns>
        public static Enum EnumPopup(GUIContent label, Enum value, params GUILayoutOption[] options)
        {
            using StudioFieldLayout layout = new StudioFieldLayout(label);
            Rect row = layout.GetRect(EditorGUIUtility.singleLineHeight, options);
            using StudioFieldColors colors = new StudioFieldColors(row, StudioFieldColors.Key(StudioFieldMenu.NextProperty, label.text));
            Rect rect = layout.Control(row);
            return EditorGUI.EnumPopup(rect, layout.InlineLabel, StudioValueMenu.Edit(row, label, value, result => result != null && result.GetType() == value.GetType()));
        }

        /// <summary>Draws flag choices and accepts a paste of the same enum type.</summary>
        /// <param name="label">Field caption and tooltip.</param>
        /// <param name="value">Current value.</param>
        /// <param name="options">Optional layout constraints.</param>
        /// <returns>Current or edited flag combination.</returns>
        public static Enum EnumFlagsField(GUIContent label, Enum value, params GUILayoutOption[] options)
        {
            using StudioFieldLayout layout = new StudioFieldLayout(label);
            Rect row = layout.GetRect(EditorGUIUtility.singleLineHeight, options);
            using StudioFieldColors colors = new StudioFieldColors(row, StudioFieldColors.Key(StudioFieldMenu.NextProperty, label.text));
            Rect rect = layout.Control(row);
            return EditorGUI.EnumFlagsField(rect, layout.InlineLabel, StudioValueMenu.Edit(row, label, value, result => result != null && result.GetType() == value.GetType()));
        }

        /// <summary>Draws a multiline text field with whole-field Copy/Paste.</summary>
        /// <param name="value">Current text.</param>
        /// <param name="options">Optional layout constraints.</param>
        /// <returns>The edited text.</returns>
        public static string TextArea(string value, params GUILayoutOption[] options)
        {
            Rect rect = GUILayoutUtility.GetRect(new GUIContent(value), EditorStyles.textArea, options);
            using StudioFieldColors colors = new StudioFieldColors(rect, StudioFieldColors.Key(StudioFieldMenu.NextProperty, string.Empty));
            return EditorGUI.TextArea(rect, StudioValueMenu.Edit(rect, GUIContent.none, value));
        }

        /// <summary>Draws an asset or scene reference with type-checked Paste.</summary>
        /// <param name="label">Field caption and tooltip.</param>
        /// <param name="value">Current reference.</param>
        /// <param name="type">Accepted Unity object type.</param>
        /// <param name="sceneObjects">Whether scene references are allowed.</param>
        /// <param name="options">Optional layout constraints.</param>
        /// <returns>The selected or pasted compatible reference.</returns>
        public static UnityEngine.Object ObjectField(GUIContent label, UnityEngine.Object value, Type type, bool sceneObjects, params GUILayoutOption[] options)
        {
            using StudioFieldLayout layout = new StudioFieldLayout(label);
            Rect row = layout.GetRect(EditorGUIUtility.singleLineHeight, options);
            using StudioFieldColors colors = new StudioFieldColors(row, StudioFieldColors.Key(StudioFieldMenu.NextProperty, label.text));
            Rect rect = layout.Control(row);
            return EditorGUI.ObjectField(rect, layout.InlineLabel, StudioValueMenu.Edit(row, label, value,
                result => result == null || type.IsInstanceOfType(result) && (sceneObjects || EditorUtility.IsPersistent(result))), type, sceneObjects);
        }

        /// <summary>Draws a number whose edits must stay within the slider bounds.</summary>
        /// <param name="label">Field caption and tooltip.</param>
        /// <param name="value">Current scalar.</param>
        /// <param name="minimum">Lower control bound.</param>
        /// <param name="maximum">Upper control bound.</param>
        /// <param name="options">Optional layout constraints.</param>
        /// <returns>The edited scalar.</returns>
        public static float Slider(GUIContent label, float value, float minimum, float maximum, params GUILayoutOption[] options)
        {
            // A pasted value must fit the limits before the field accepts it.
            using StudioFieldLayout layout = new StudioFieldLayout(label);
            Rect row = layout.GetRect(EditorGUIUtility.singleLineHeight, options);
            using StudioFieldColors colors = new StudioFieldColors(row, StudioFieldColors.Key(StudioFieldMenu.NextProperty, label.text));
            Rect rect = layout.Control(row);
            EditorGUI.BeginChangeCheck();
            float edited = StudioNumericGUI.Draw(rect, layout.InlineLabel, StudioValueMenu.Edit(row, label, value,
                result => result >= minimum && result <= maximum), minimum, maximum);
            return EditorGUI.EndChangeCheck() ? Mathf.Clamp(edited, minimum, maximum) : value;
        }

        /// <summary>Draws named choices with range-checked Copy/Paste.</summary>
        /// <param name="label">Field caption and tooltip.</param>
        /// <param name="selected">Current choice index.</param>
        /// <param name="choices">Native menu captions.</param>
        /// <param name="options">Optional layout constraints.</param>
        /// <returns>The selected choice index.</returns>
        public static int Popup(GUIContent label, int selected, GUIContent[] choices, params GUILayoutOption[] options)
        {
            // For a bound enum, the menu uses the serialized type instead of the display index.
            using StudioFieldLayout layout = new StudioFieldLayout(label);
            Rect row = layout.GetRect(EditorGUIUtility.singleLineHeight, options);
            using StudioFieldColors colors = new StudioFieldColors(row, StudioFieldColors.Key(StudioFieldMenu.NextProperty, label.text));
            Rect rect = layout.Control(row);
            return EditorGUI.Popup(rect, layout.InlineLabel, StudioValueMenu.Edit(row, label, selected,
                result => result >= 0 && result < choices.Length), choices);
        }

        /// <summary>Draws string-captioned choices through the same native popup.</summary>
        /// <param name="label">Field caption and tooltip.</param>
        /// <param name="selected">Current choice index.</param>
        /// <param name="choices">Native menu captions.</param>
        /// <param name="options">Optional layout constraints.</param>
        /// <returns>The selected choice index.</returns>
        public static int Popup(GUIContent label, int selected, string[] choices, params GUILayoutOption[] options)
        {
            return Popup(label, selected, Array.ConvertAll(choices, caption => new GUIContent(caption)), options);
        }

        /// <summary>Shows a read-only field using the same caption layout as editable settings.</summary>
        /// <param name="label">Visible field name.</param>
        /// <param name="value">Value or diagnostic displayed beside the field name.</param>
        /// <param name="style">Optional style for the read-only text.</param>
        public static void ReadOnly(string label, string value, GUIStyle style = null)
        {
            using StudioFieldLayout layout = new StudioFieldLayout(new GUIContent(label));
            Rect row = layout.GetRect(EditorGUIUtility.singleLineHeight);
            EditorGUI.LabelField(layout.Control(row), layout.InlineLabel, new GUIContent(value), style ?? EditorStyles.label);
        }

        #endregion
        #region Serialized Fields

        /// <summary>Draws a serialized field while exposing the context menu over its complete row.</summary>
        /// <param name="property">Field to display.</param>
        /// <param name="includeChildren">Whether expanded child fields should be drawn.</param>
        /// <param name="options">Optional layout constraints.</param>
        /// <returns>Unity's foldout result.</returns>
        public static bool PropertyField(SerializedProperty property, bool includeChildren = false, params GUILayoutOption[] options)
        {
            return PropertyField(property, new GUIContent(property.displayName, property.tooltip), includeChildren, options);
        }

        /// <summary>Chooses the Studio control or Unity drawer for a serialized field.</summary>
        /// <param name="property">Field to display.</param>
        /// <param name="label">Field caption and tooltip.</param>
        /// <param name="includeChildren">Whether expanded child fields should be drawn.</param>
        /// <param name="options">Optional layout constraints.</param>
        /// <returns>Unity's foldout result.</returns>
        public static bool PropertyField(SerializedProperty property, GUIContent label, bool includeChildren = false, params GUILayoutOption[] options)
        {
            if (StudioFieldRenderScope.Draw(property, label))
                return property.isExpanded;
            // A custom surface can handle the field first. Otherwise start fresh with the shared draw path.
            StudioFieldMenu.TakeNext();
            if (property.propertyType == SerializedPropertyType.LayerMask)
            {
                StudioLayerMaskGUI.Draw(property, label);
                return false;
            }
            if (includeChildren && property.isArray && property.propertyType == SerializedPropertyType.Generic)
                return StudioArrayGUI.Draw(property, label);
            if (includeChildren && property.propertyType == SerializedPropertyType.Generic)
                return StudioStructureGUI.Draw(property, label);
            bool numeric = property.propertyType is SerializedPropertyType.Float or SerializedPropertyType.Integer
                && property.numericType is SerializedPropertyNumericType.Float or SerializedPropertyNumericType.Int32;
            if (numeric)
                StudioNumericGUI.Decorations(property);
            using StudioFieldLayout layout = new StudioFieldLayout(label);
            Rect row = layout.GetRect(numeric ? EditorGUIUtility.singleLineHeight
                : EditorGUI.GetPropertyHeight(property, layout.InlineLabel, includeChildren), options);
            using StudioFieldColors colors = new StudioFieldColors(row, StudioFieldColors.Key(property));
            Rect rect = layout.Control(row);
            if (Event.current.type == EventType.ContextClick && row.Contains(Event.current.mousePosition))
            {
                using SerializedProperty clicked = Row(property, rect, includeChildren);
                StudioFieldMenu.Context(row, clicked);
            }
            if (numeric)
            {
                StudioNumericGUI.Property(rect, property, layout.InlineLabel, StudioPropertySchema.Range(property));
                return false;
            }
            return EditorGUI.PropertyField(rect, property, layout.InlineLabel, includeChildren);
        }

        /// <summary>Finds the visible child row underneath a click on an expanded native property.</summary>
        /// <param name="property">Top-level field rendered by Unity.</param>
        /// <param name="rect">Its complete layout rectangle.</param>
        /// <param name="children">Whether children were requested by the caller.</param>
        /// <returns>A disposable copy of the clicked field.</returns>
        private static SerializedProperty Row(SerializedProperty property, Rect rect, bool children)
        {
            // A click in the first row belongs to the field header, even with children displayed.
            float offset = Event.current.mousePosition.y - rect.y;
            if (!children || !property.isExpanded || !property.hasVisibleChildren || offset < EditorGUIUtility.singleLineHeight)
                return property.Copy();
            offset -= EditorGUI.GetPropertyHeight(property, false) + EditorGUIUtility.standardVerticalSpacing;
            SerializedProperty child = property.Copy();
            using SerializedProperty end = property.GetEndProperty();
            if (child.NextVisible(true))
                do
                {
                    if (SerializedProperty.EqualContents(child, end))
                        break;
                    float height = EditorGUI.GetPropertyHeight(child, false) + EditorGUIUtility.standardVerticalSpacing;
                    if (offset < height)
                        return child;
                    offset -= height;
                }
                while (child.NextVisible(child.isExpanded));
            child.Dispose();
            return property.Copy();
        }

        /// <summary>Returns a cached numeric interval declared on an editor field.</summary>
        /// <param name="property">Serialized numeric field.</param>
        /// <returns>The declared interval, or null when none is specified.</returns>
        public static RangeAttribute RangeFor(SerializedProperty property)
        {
            return StudioPropertySchema.Range(property);
        }

        /// <summary>Reads the multiline layout declared for a serialized string.</summary>
        /// <param name="property">Serialized string field.</param>
        /// <returns>Minimum text lines, or zero for single-line input.</returns>
        public static int TextLinesFor(SerializedProperty property)
        {
            return StudioPropertySchema.TextLines(property);
        }

        #endregion
        #endregion
    }
}
