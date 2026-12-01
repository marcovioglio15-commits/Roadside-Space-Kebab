using CatOnASkateboard.StudioColors.Editor;
using CatOnASkateboard.StudioIdentity;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Draws a proposed value inside an unapplied serialized buffer.</summary>
    internal static class ObjectMassEditValue
    {
        #region Methods
        #region Drawing

        /// <summary>Edits the selected property while applying slider bounds and conditional field visibility.</summary>
        /// <param name="property">Buffered property. Its serialized object is never applied by the drawer.</param>
        /// <param name="label">Caption and tooltip for this value.</param>
        internal static void Draw(SerializedProperty property, GUIContent label)
        {
            // Native property drawers can apply directly to the owning object, so wrap structured values here.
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
                    // The normal flag drawer opens an immediately applying popup. Use a typed asset picker in the buffer.
                    EditorGUI.BeginChangeCheck();
                    UnityEngine.Object flag = EditorGUILayout.ObjectField(label, property.objectReferenceValue, typeof(ObjectFlag), false);
                    if (EditorGUI.EndChangeCheck())
                        property.objectReferenceValue = flag;
                    break;
                default:
                    // Reserve the native drawer's full height for fields such as references, curves and masks.
                    Rect rect = EditorGUILayout.GetControlRect(true, EditorGUI.GetPropertyHeight(property, label, true));
                    EditorGUI.PropertyField(rect, property, label, true);
                    break;
            }
        }

        /// <summary>Draws the declared text control without inserting the source inspector's section decorations.</summary>
        /// <param name="property">Buffered string field.</param>
        /// <param name="label">Value caption and tooltip.</param>
        private static void DrawText(SerializedProperty property, GUIContent label)
        {
            int lines = StudioFieldGUI.TextLinesFor(property);
            EditorGUI.BeginChangeCheck();
            string value;
            // Give multiline strings a visible edit area even when their saved value is empty.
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

        /// <summary>Stores expansion independently of the buffered property value.</summary>
        /// <param name="property">Buffered array, settings entry or vector.</param>
        /// <param name="label">Caption and tooltip for the expandable value.</param>
        /// <returns>True when the editor should draw its contents.</returns>
        internal static bool Foldout(SerializedProperty property, GUIContent label)
        {
            property.isExpanded = EditorGUILayout.Foldout(property.isExpanded, label, true);
            return property.isExpanded;
        }

        /// <summary>Draws the collection length and any applicable child controls in the caller's viewport.</summary>
        /// <param name="property">Expanded buffered array or serialized settings entry.</param>
        /// <param name="label">Tooltip inherited by array entries.</param>
        internal static void DrawChildren(SerializedProperty property, GUIContent label)
        {
            if (property.isArray)
            {
                EditorGUI.BeginChangeCheck();
                int size = EditorGUILayout.IntSlider(new GUIContent("Size", "Number of entries in the proposed array."), property.arraySize, 0, Mathf.Max(128, property.arraySize));
                if (EditorGUI.EndChangeCheck() && size >= 0)
                    property.arraySize = size;
                // Array elements retain the settings tooltips where they declare their own fields.
                for (int index = 0; index < property.arraySize; index++)
                    using (SerializedProperty element = property.GetArrayElementAtIndex(index))
                        Draw(element, new GUIContent("Element " + (index + 1), label.tooltip));
                return;
            }
            using SerializedProperty child = property.Copy();
            using SerializedProperty end = property.GetEndProperty();
            // Draw only direct children here. The next level owns its own dependencies and foldouts.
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

        /// <summary>Draws each vector axis through the same bounds used by the single-prefab tool.</summary>
        /// <param name="property">Buffered vector property.</param>
        /// <param name="label">Vector name and tooltip.</param>
        private static void DrawVector(SerializedProperty property, GUIContent label)
        {
            if (!Foldout(property, label))
                return;
            using EditorGUI.IndentLevelScope indent = new EditorGUI.IndentLevelScope();
            Vector2 bounds = ObjectNumericFields.Bounds(property);
            // Find each supported axis without converting integer vectors into floating values.
            for (int index = 0; index < 4; index++)
            {
                string axis = index switch { 0 => "x", 1 => "y", 2 => "z", _ => "w" };
                using SerializedProperty value = property.FindPropertyRelative(axis);
                if (value != null)
                    DrawNumber(value, new GUIContent(axis.ToUpperInvariant(), label.tooltip), bounds);
            }
        }

        /// <summary>Provides slider assistance and preserves existing values until the user edits them.</summary>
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
