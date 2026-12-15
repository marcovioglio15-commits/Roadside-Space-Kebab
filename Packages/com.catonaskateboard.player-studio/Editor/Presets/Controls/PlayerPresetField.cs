using StudioGUI = CatOnASkateboard.StudioColors.Editor.StudioFieldGUI;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Shows preset fields inside Player Studio foldouts using their saved labels and tooltips.</summary>
    internal static class PlayerPresetField
    {
        #region Methods

        /// <summary>Shows the action picker for a role in the Input draft.</summary>
        /// <param name="serialized">Input preset draft being edited.</param>
        /// <param name="name">Serialized field for the action role.</param>
        internal static void DrawAction(SerializedObject serialized, string name)
        {
            PlayerInputActionMenu.Draw(serialized, name);
        }

        /// <summary>Shows a setting with the preset's tooltip and an optional label override.</summary>
        /// <param name="parent">Settings block containing the field.</param>
        /// <param name="name">Serialized field to edit.</param>
        /// <param name="caption">Label to show in this foldout. Null uses the usual field name.</param>
        internal static void Draw(SerializedProperty parent, string name, string caption = null)
        {
            // Draw common types directly so the foldout can provide its own headings.
            using SerializedProperty property = parent.FindPropertyRelative(name);
            GUIContent label = new GUIContent(caption ?? property.displayName, property.tooltip);
            switch (property.propertyType)
            {
                case SerializedPropertyType.Boolean:
                    property.boolValue = StudioGUI.Toggle(StudioFieldMenu.Value(property, label), property.boolValue);
                    break;
                case SerializedPropertyType.Float:
                    property.floatValue = StudioGUI.FloatField(StudioFieldMenu.Value(property, label), property.floatValue);
                    break;
                case SerializedPropertyType.Enum:
                    property.enumValueIndex = StudioGUI.Popup(StudioFieldMenu.Value(property, label), property.enumValueIndex, property.enumDisplayNames);
                    break;
                case SerializedPropertyType.Vector2:
                    property.vector2Value = StudioGUI.Vector2Field(StudioFieldMenu.Value(property, label), property.vector2Value);
                    break;
                case SerializedPropertyType.Vector3:
                    property.vector3Value = StudioGUI.Vector3Field(StudioFieldMenu.Value(property, label), property.vector3Value);
                    break;
                default:
                    StudioGUI.PropertyField(property, label, true);
                    break;
            }
        }

        #endregion
    }
}
