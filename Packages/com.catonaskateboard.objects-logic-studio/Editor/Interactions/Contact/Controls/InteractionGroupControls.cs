using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Lets a contact edit copy settings from the same group presets used by the workspace.</summary>
    internal static class InteractionGroupControls
    {
        #region Methods

        #region Drawing

        /// <summary>Shows the group list and rebuilds runtime data when the list or interaction type changes.</summary>
        /// <param name="change">Contact operation being edited.</param>
        /// <param name="kind">Interaction type that receives the groups.</param>
        internal static void Draw(SerializedProperty change, InteractionRuntimeKind kind)
        {
            SerializedProperty groups = change.FindPropertyRelative("GroupPresets");
            EditorGUILayout.LabelField(new GUIContent("Settings Groups", groups.tooltip), EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            // Edit group order here. Open a shared preset in its own window to change its values.
            for (int index = 0; index < groups.arraySize; index++)
                using (new EditorGUILayout.HorizontalScope())
                {
                    SerializedProperty field = groups.GetArrayElementAtIndex(index);
                    field.objectReferenceValue = StudioFieldGUI.ObjectField(new GUIContent("Group " + (index + 1), groups.tooltip),
                        field.objectReferenceValue, typeof(ObjectGroupPreset), false);
                    using (new EditorGUI.DisabledScope(field.objectReferenceValue == null))
                        if (GUILayout.Button(new GUIContent("Open", "Edit this group preset."), GUILayout.Width(48f)))
                            ObjectGroupWindow.OpenPreset((ObjectGroupPreset)field.objectReferenceValue);
                    if (GUILayout.Button(new GUIContent("−", "Remove this group from the operation."), GUILayout.Width(24f)))
                    {
                        field.objectReferenceValue = null;
                        groups.DeleteArrayElementAtIndex(index);
                        break;
                    }
                }
            if (StudioButton.Draw(new GUIContent("Add Settings Group", "Add another preset to apply after the groups above.")))
            {
                groups.arraySize++;
                groups.GetArrayElementAtIndex(groups.arraySize - 1).objectReferenceValue = null;
            }
            if (EditorGUI.EndChangeCheck() || NeedsCompilation(change, kind))
            {
                InteractionChangeSettings value = (InteractionChangeSettings)change.boxedValue;
                InteractionGroupCompiler.Compile(value);
                change.boxedValue = value;
            }
            string warning = change.FindPropertyRelative("GroupWarning").stringValue;
            if (string.IsNullOrEmpty(warning))
                return;
            Color previous = GUI.color;
            GUI.color = new Color(1f, 0.82f, 0.25f);
            EditorGUILayout.LabelField(warning, EditorStyles.wordWrappedMiniLabel);
            GUI.color = previous;
        }

        /// <summary>Checks whether the runtime group data needs to be rebuilt for a new interaction type.</summary>
        /// <param name="change">Current serialized operation.</param>
        /// <param name="kind">Selected destination type.</param>
        /// <returns>True when the prepared type differs from the current choice.</returns>
        private static bool NeedsCompilation(SerializedProperty change, InteractionRuntimeKind kind)
        {
            return change.FindPropertyRelative("CompiledKind").enumValueIndex != (int)kind;
        }

        #endregion

        #endregion
    }
}
