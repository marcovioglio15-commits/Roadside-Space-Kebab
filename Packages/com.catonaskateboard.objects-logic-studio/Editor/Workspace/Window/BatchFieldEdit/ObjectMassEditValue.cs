using CatOnASkateboard.StudioColors.Editor;
using CatOnASkateboard.StudioIdentity;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Draws the new value for a batch without saving it to the source prefab.</summary>
    internal static class ObjectMassEditValue
    {
        #region Methods
        #region Drawing

        /// <summary>Draws the matching control for an editable value in the batch buffer.</summary>
        /// <param name="property">Field in the new value buffer.</param>
        /// <param name="label">Field label and tooltip.</param>
        internal static void Draw(SerializedProperty property, GUIContent label)
        {
            // Draw settings groups here because a custom drawer can save to the original object.
            if (property.propertyType == SerializedPropertyType.Generic)
            {
                if (Foldout(property, label))
                    using (new EditorGUI.IndentLevelScope())
                        DrawChildren(property, label);
                return;
            }
            switch (property.propertyType)
            {
                case SerializedPropertyType.Integer:
                case SerializedPropertyType.Float:
                    DrawNumber(property, label, ObjectNumericFields.Bounds(property));
                    break;
                case SerializedPropertyType.Vector2:
                case SerializedPropertyType.Vector3:
                case SerializedPropertyType.Vector4:
                case SerializedPropertyType.Vector2Int:
                case SerializedPropertyType.Vector3Int:
                    DrawVector(property, label);
                    break;
                case SerializedPropertyType.String:
                    DrawText(property, label);
                    break;
                case SerializedPropertyType.ObjectReference when property.type is "PPtr<$ObjectFlag>" or "PPtr<ObjectFlag>" or "ObjectFlag":
                    // The flag popup saves immediately. This asset field edits the buffer.
                    EditorGUI.BeginChangeCheck();
                    UnityEngine.Object flag = EditorGUILayout.ObjectField(label, property.objectReferenceValue, typeof(ObjectFlag), false);
                    if (EditorGUI.EndChangeCheck())
                        property.objectReferenceValue = flag;
                    break;
                default:
                    // Give curves and other tall fields the space requested by Unity.
                    Rect rect = EditorGUILayout.GetControlRect(true, EditorGUI.GetPropertyHeight(property, label, true));
                    EditorGUI.PropertyField(rect, property, label, true);
                    break;
            }
        }

        /// <summary>Uses the original field's single-line or multiline text control.</summary>
        /// <param name="property">Buffered string field.</param>
        /// <param name="label">Value caption and tooltip.</param>
        private static void DrawText(SerializedProperty property, GUIContent label)
        {
            int lines = StudioFieldGUI.TextLinesFor(property);
            EditorGUI.BeginChangeCheck();
            string value;
            // Give a multiline field room to type even when it starts empty.
            if (lines > 0)
            {
                EditorGUILayout.LabelField(label);
                value = EditorGUILayout.TextArea(property.stringValue, GUILayout.Height(EditorGUIUtility.singleLineHeight * Mathf.Clamp(lines, 3, 8)));
            }
            else
                value = EditorGUILayout.TextField(label, property.stringValue);
            if (EditorGUI.EndChangeCheck())
                property.stringValue = value;
        }

        /// <summary>Opens or closes the value's child controls.</summary>
        /// <param name="property">Buffered array, settings entry or vector.</param>
        /// <param name="label">Caption and tooltip for the expandable value.</param>
        /// <returns>True when the editor should draw its contents.</returns>
        internal static bool Foldout(SerializedProperty property, GUIContent label)
        {
            property.isExpanded = EditorGUILayout.Foldout(property.isExpanded, label, true);
            return property.isExpanded;
        }

        /// <summary>Draws array entries or the active fields in a settings group.</summary>
        /// <param name="property">Expanded buffered array or serialized settings entry.</param>
        /// <param name="label">Tooltip inherited by array entries.</param>
        internal static void DrawChildren(SerializedProperty property, GUIContent label)
        {
            if (property.isArray)
            {
                EditorGUI.BeginChangeCheck();
                int size = EditorGUILayout.IntSlider(new GUIContent("Size", "Number of entries to save to each selected component."), property.arraySize, 0, Mathf.Max(128, property.arraySize));
                if (EditorGUI.EndChangeCheck() && size >= 0)
                    property.arraySize = size;
                // Give simple entries the array tooltip. Nested fields supply their own.
                for (int index = 0; index < property.arraySize; index++)
                    using (SerializedProperty element = property.GetArrayElementAtIndex(index))
                        Draw(element, new GUIContent("Element " + (index + 1), label.tooltip));
                return;
            }
            using SerializedProperty child = property.Copy();
            using SerializedProperty end = property.GetEndProperty();
            // Each nested group draws its own foldout and fields.
            if (child.NextVisible(true))
                do
                {
                    if (SerializedProperty.EqualContents(child, end) || child.depth <= property.depth)
                        break;
                    if (ObjectMassEditVisibility.IsVisible(child))
                        Draw(child, new GUIContent(child.displayName, ObjectFieldText.Tooltip(child)));
                }
                while (child.NextVisible(false));
        }

        /// <summary>Gives each vector axis the same slider range as in the single-prefab editor.</summary>
        /// <param name="property">Buffered vector property.</param>
        /// <param name="label">Vector name and tooltip.</param>
        private static void DrawVector(SerializedProperty property, GUIContent label)
        {
            if (!Foldout(property, label))
                return;
            using EditorGUI.IndentLevelScope indent = new EditorGUI.IndentLevelScope();
            Vector2 bounds = ObjectNumericFields.Bounds(property);
            // Read the axes present on this vector type.
            for (int index = 0; index < 4; index++)
            {
                string axis = index switch { 0 => "x", 1 => "y", 2 => "z", _ => "w" };
                using SerializedProperty value = property.FindPropertyRelative(axis);
                if (value != null)
                    DrawNumber(value, new GUIContent(axis.ToUpperInvariant(), label.tooltip), bounds);
            }
        }

        /// <summary>Draws a numeric slider and writes its value only after an edit.</summary>
        /// <param name="property">Buffered numeric value.</param>
        /// <param name="label">Value caption and tooltip.</param>
        /// <param name="bounds">Declared or suggested slider interval.</param>
        private static void DrawNumber(SerializedProperty property, GUIContent label, Vector2 bounds)
        {
            EditorGUI.BeginChangeCheck();
            if (property.propertyType == SerializedPropertyType.Integer)
            {
                int value = EditorGUILayout.IntSlider(label, property.intValue, Mathf.CeilToInt(bounds.x), Mathf.FloorToInt(bounds.y));
                if (EditorGUI.EndChangeCheck())
                    property.intValue = value;
            }
            else
            {
                float value = EditorGUILayout.Slider(label, property.floatValue, bounds.x, bounds.y);
                if (EditorGUI.EndChangeCheck())
                    property.floatValue = value;
            }
        }

        #endregion
        #endregion
    }
}
