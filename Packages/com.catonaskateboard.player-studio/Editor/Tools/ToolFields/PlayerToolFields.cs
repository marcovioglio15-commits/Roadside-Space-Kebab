using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Shares field controls between the tool, animation and muzzle editors.</summary>
    internal static class PlayerToolFields
    {
        #region Methods

        #region Animations

        /// <summary>Shows an animation reference with a button to edit the clip in its own draft.</summary>
        /// <param name="property">Animation asset reference in a tool or arm preset.</param>
        /// <param name="root">Hierarchy used to pick the clip's track targets.</param>
        /// <param name="label">Optional label for this animation field.</param>
        internal static void Animation(SerializedProperty property, Transform root, GUIContent label = null)
        {
            Reference(property, typeof(PlayerToolAnimationPreset), label);
            if (property.objectReferenceValue is PlayerToolAnimationPreset animation
                && StudioButton.Draw(new GUIContent("Edit Animation", "Open a draft to edit tracks and keys.")))
                PlayerToolAnimationWindow.Open(animation, root);
        }

        #endregion

        #region Sections and Fields

        /// <summary>Shows the foldout heading for a group of settings.</summary>
        /// <param name="expanded">Open state kept by the Inspector.</param>
        /// <param name="label">Section name.</param>
        /// <param name="tooltip">Tooltip shown over the section name.</param>
        /// <returns>True when the section is open.</returns>
        internal static bool Section(ref bool expanded, string label, string tooltip)
        {
            Rect rect = EditorGUILayout.GetControlRect(false, EditorGUIUtility.singleLineHeight + 4f);
            StudioFoldoutGUI.Background(rect, EditorGUI.indentLevel == 0);
            return expanded = EditorGUI.Foldout(rect, expanded, new GUIContent(label, tooltip), true);
        }

        /// <summary>Shows a toggle with the field's tooltip and context menu.</summary>
        /// <param name="property">Serialized boolean field.</param>
        /// <returns>Whether the option is enabled.</returns>
        internal static bool Toggle(SerializedProperty property)
        {
            bool enabled = StudioFieldGUI.Toggle(Label(property), property.boolValue);
            if (enabled != property.boolValue)
                property.boolValue = enabled;
            return enabled;
        }

        /// <summary>Shows an asset picker in the current section.</summary>
        /// <param name="property">Serialized reference.</param>
        /// <param name="type">Accepted Unity asset type.</param>
        /// <param name="label">Optional label and tooltip for this picker.</param>
        internal static void Reference(SerializedProperty property, System.Type type, GUIContent label = null)
        {
            // Bind the field menu to the reference so Copy and Paste can find it.
            Object asset = StudioFieldGUI.ObjectField(StudioFieldMenu.Value(property,
                label ?? new GUIContent(property.displayName, property.tooltip)), property.objectReferenceValue, type, false);
            if (asset != property.objectReferenceValue)
                property.objectReferenceValue = asset;
        }

        /// <summary>Shows a float slider using the range declared on the field.</summary>
        /// <param name="property">Serialized float with a declared slider range.</param>
        internal static void Scalar(SerializedProperty property)
        {
            float value = StudioFieldGUI.FloatField(Label(property), property.floatValue);
            if (!value.Equals(property.floatValue))
                property.floatValue = value;
        }

        /// <summary>Builds a label with the field tooltip and context menu binding.</summary>
        /// <param name="property">Field shown in the next Studio widget.</param>
        /// <returns>The label to pass to the Studio control.</returns>
        internal static GUIContent Label(SerializedProperty property)
        {
            return StudioFieldMenu.Value(property, new GUIContent(property.displayName, property.tooltip));
        }

        #endregion

        #region Coordinates

        /// <summary>Shows position, rotation and scale in separate foldouts.</summary>
        /// <param name="pose">Serialized transform pose.</param>
        /// <param name="label">Optional name for this pose foldout.</param>
        internal static void Pose(SerializedProperty pose, string label = null)
        {
            if (!Foldout(pose, label))
                return;
            using StudioFieldLayout.SectionScope indent = new StudioFieldLayout.SectionScope(1);
            Vector(pose.FindPropertyRelative("Position"), -10f, 10f);
            Vector(pose.FindPropertyRelative("Rotation"), -720f, 720f);
            Vector(pose.FindPropertyRelative("Scale"), 0.01f, 5f);
        }

        /// <summary>Shows an X, Y and Z slider and writes only edited axes.</summary>
        /// <param name="property">Serialized Vector3 field.</param>
        /// <param name="minimum">Suggested per-axis minimum.</param>
        /// <param name="maximum">Suggested per-axis maximum.</param>
        internal static void Vector(SerializedProperty property, float minimum, float maximum)
        {
            if (!Foldout(property))
                return;
            using StudioFieldLayout.SectionScope indent = new StudioFieldLayout.SectionScope(1);
            // Keep the axis context menu and use the vector tooltip for each coordinate.
            for (int index = 0; index < 3; index++)
            {
                string axis = index switch { 0 => "x", 1 => "y", _ => "z" };
                SerializedProperty component = property.FindPropertyRelative(axis);
                EditorGUI.BeginChangeCheck();
                float value = StudioFieldGUI.FloatField(StudioFieldMenu.Value(component, new GUIContent(axis.ToUpperInvariant(), property.tooltip)),
                    component.floatValue, minimum, maximum);
                if (EditorGUI.EndChangeCheck())
                    component.floatValue = value;
            }
        }

        /// <summary>Shows a transform foldout with Copy and Paste for the whole value.</summary>
        /// <param name="property">Field that stores the foldout state.</param>
        /// <param name="label">Optional label in place of the field name.</param>
        /// <returns>True when the foldout is open.</returns>
        internal static bool Foldout(SerializedProperty property, string label = null)
        {
            Rect rect = EditorGUILayout.GetControlRect();
            StudioFieldMenu.Context(rect, property);
            property.isExpanded = EditorGUI.Foldout(rect, property.isExpanded,
                new GUIContent(label ?? property.displayName, property.tooltip), true);
            return property.isExpanded;
        }

        #endregion

        #endregion
    }
}
