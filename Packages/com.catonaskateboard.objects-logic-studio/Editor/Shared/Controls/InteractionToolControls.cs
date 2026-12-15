using StudioGUI = CatOnASkateboard.StudioColors.Editor.StudioFieldGUI;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Draws which tools can use an interaction in the workspace and Inspector.</summary>
    [CustomPropertyDrawer(typeof(InteractionToolRequirement))]
    [InitializeOnLoad]
    internal sealed class InteractionToolControls : PropertyDrawer
    {
        #region Methods

        #region Controls

        /// <summary>Registers the same tool picker for nested Studio fields.</summary>
        static InteractionToolControls()
        {
            StudioStructureGUI.Register<InteractionToolRequirement>(Draw);
        }

        /// <summary>Shows the mode and any tool references it needs.</summary>
        /// <param name="property">Serialized tool requirement.</param>
        internal static void Draw(SerializedProperty property)
        {
            SerializedProperty mode = property.FindPropertyRelative("Mode");
            StudioGUI.PropertyField(mode, new GUIContent("Player Tool", mode.tooltip));
            SerializedProperty selected = Selected(property);
            if (selected != null)
                StudioGUI.PropertyField(selected, true);
        }

        /// <summary>Draws the mode and matching tool selection in Unity's Inspector.</summary>
        /// <param name="position">Rectangle allocated by Unity.</param>
        /// <param name="property">Serialized requirement.</param>
        /// <param name="label">Label supplied by the parent inspector.</param>
        public override void OnGUI(UnityEngine.Rect position, SerializedProperty property, UnityEngine.GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);
            float height = DrawField(position, property.FindPropertyRelative("Mode"), label);
            SerializedProperty selected = Selected(property);
            if (selected != null)
            {
                position.y += height + EditorGUIUtility.standardVerticalSpacing;
                if (selected.isArray)
                    DrawTools(position, selected);
                else
                    DrawField(position, selected, new GUIContent(selected.displayName, selected.tooltip));
            }
            EditorGUI.EndProperty();
        }

        /// <summary>Measures the mode field and any visible tool rows.</summary>
        /// <param name="property">Serialized requirement.</param>
        /// <param name="label">Parent field label.</param>
        /// <returns>Required inspector height.</returns>
        public override float GetPropertyHeight(SerializedProperty property, UnityEngine.GUIContent label)
        {
            SerializedProperty selected = Selected(property);
            float height = FieldHeight(label);
            if (selected == null)
                return height;
            float spacing = EditorGUIUtility.standardVerticalSpacing;
            if (!selected.isArray)
                return height + spacing + FieldHeight(new GUIContent(selected.displayName, selected.tooltip));
            for (int index = 0; index < selected.arraySize; index++)
                height += spacing + FieldHeight(ToolLabel(selected, index));
            return height + spacing + EditorGUIUtility.singleLineHeight;
        }

        /// <summary>Draws one Inspector field with the shared colors and field menu.</summary>
        /// <param name="position">One field row.</param>
        /// <param name="property">Mode or tool reference.</param>
        /// <param name="label">Field label and tooltip.</param>
        /// <returns>The height of the field and its caption.</returns>
        private static float DrawField(Rect position, SerializedProperty property, GUIContent label)
        {
            using StudioFieldLayout layout = new StudioFieldLayout(label);
            position.height = layout.Height(EditorGUIUtility.singleLineHeight);
            StudioFieldMenu.Context(position, property);
            using StudioFieldColors colors = new StudioFieldColors(position, StudioFieldColors.Key(property));
            EditorGUI.PropertyField(layout.Control(position), property, layout.InlineLabel);
            return position.height;
        }

        /// <summary>Measures a field and its label at the current Inspector width.</summary>
        /// <param name="label">Visible field caption.</param>
        /// <returns>The total height of the label and value control.</returns>
        private static float FieldHeight(GUIContent label)
        {
            using StudioFieldLayout layout = new StudioFieldLayout(label);
            return layout.Height(EditorGUIUtility.singleLineHeight);
        }

        /// <summary>Labels a tool row by its position in the selection.</summary>
        /// <param name="tools">Serialized array of tool definitions.</param>
        /// <param name="index">Zero-based index of this row.</param>
        /// <returns>The visible row caption and tooltip.</returns>
        private static GUIContent ToolLabel(SerializedProperty tools, int index)
        {
            return new GUIContent("Tool " + (index + 1), tools.tooltip);
        }

        /// <summary>Draws the selected tools and their add and remove buttons.</summary>
        /// <param name="position">First row of the selection.</param>
        /// <param name="tools">Serialized array of tool definitions.</param>
        private static void DrawTools(Rect position, SerializedProperty tools)
        {
            for (int index = 0; index < tools.arraySize; index++)
            {
                float height = DrawField(new Rect(position.x, position.y, position.width - 28f, position.height),
                    tools.GetArrayElementAtIndex(index), ToolLabel(tools, index));
                Rect remove = new Rect(position.xMax - 24f, position.y + height - EditorGUIUtility.singleLineHeight, 24f, EditorGUIUtility.singleLineHeight);
                if (GUI.Button(remove, new GUIContent("-", "Remove this tool from the selection.")))
                {
                    // Clear the Unity object reference before removing the array slot.
                    tools.GetArrayElementAtIndex(index).objectReferenceValue = null;
                    tools.DeleteArrayElementAtIndex(index);
                    return;
                }
                position.y += height + EditorGUIUtility.standardVerticalSpacing;
            }
            position.height = EditorGUIUtility.singleLineHeight;
            StudioFieldMenu.Context(position, tools);
            using StudioFieldColors colors = new StudioFieldColors(position, StudioFieldColors.Key(tools));
            if (GUI.Button(position, new GUIContent("+ Add Tool", "Add an empty slot for another tool.")))
            {
                tools.arraySize++;
                tools.GetArrayElementAtIndex(tools.arraySize - 1).objectReferenceValue = null;
            }
        }

        /// <summary>Finds the tool field used by the selected mode.</summary>
        /// <param name="property">Owning requirement.</param>
        /// <returns>One tool field, a selection array, or null.</returns>
        private static SerializedProperty Selected(SerializedProperty property)
        {
            return (InteractionToolMode)property.FindPropertyRelative("Mode").enumValueIndex switch
            {
                InteractionToolMode.Specific => property.FindPropertyRelative("Tool"),
                InteractionToolMode.Selection => property.FindPropertyRelative("Tools"),
                _ => null
            };
        }

        #endregion

        #endregion
    }
}
