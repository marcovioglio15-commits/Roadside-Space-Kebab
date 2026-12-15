using System;
using System.Collections.Generic;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Picks the dialogue or step that lets a contact rule consume items.</summary>
    internal static class ContactDialogueGateControls
    {
        #region Methods
        #region Drawing

        /// <summary>Shows a local dialogue picker or name and index fields when no object is available.</summary>
        /// <param name="gate">Consumption gate settings being edited.</param>
        internal static void Draw(SerializedProperty gate)
        {
            // Keep an enabled gate visible even if its dialogue is missing.
            GameObject root = gate.serializedObject.targetObject is ObjectWorkspace workspace
                ? workspace.Target.Resolve() : HierarchyPathMenu.Source(gate, true);
            if (root != null && root.GetComponents<ObjectDialogue>().Length == 0 && !gate.FindPropertyRelative("Enabled").boolValue)
                return;
            HoverControls.Field(gate, "Enabled", "Consume On Dialogue");
            if (!gate.FindPropertyRelative("Enabled").boolValue)
                return;
            if (root == null)
            {
                HoverControls.Field(gate, "DialogueName");
                HoverControls.Field(gate, "Occurrence");
                return;
            }
            using StudioFieldLayout field = new StudioFieldLayout(new GUIContent("After Dialogue", "Choose the local dialogue that opens consumption."));
            Rect rect = field.GetRect(EditorGUIUtility.singleLineHeight);
            StudioFieldMenu.Context(rect, gate);
            using StudioFieldColors colors = new StudioFieldColors(rect, StudioFieldColors.Key(gate));
            rect = field.ValueRect(rect);
            string name = gate.FindPropertyRelative("DialogueName").stringValue;
            bool open = GUI.Button(rect, string.IsNullOrEmpty(name) ? "Select Dialogue" : name, EditorStyles.popup);
            DialogueStepControls.Draw(gate.FindPropertyRelative("Step"), ((ContactDialogueGate)gate.boxedValue).Resolve(root));
            if (!open)
                return;
            // Check that the draft still exists when a delayed menu choice is made.
            UnityEngine.Object target = gate.serializedObject.targetObject;
            string path = gate.propertyPath;
            Func<bool> guard = StudioFieldMenu.Guard(target, path);
            Dictionary<string, int> occurrences = new Dictionary<string, int>();
            GenericMenu menu = new GenericMenu { allowDuplicateNames = true };
            foreach (ObjectDialogue dialogue in root.GetComponents<ObjectDialogue>())
            {
                string selectedName = dialogue.InteractionName;
                occurrences.TryGetValue(selectedName, out int occurrence);
                occurrences[selectedName] = occurrence + 1;
                bool selected = name == selectedName && gate.FindPropertyRelative("Occurrence").intValue == occurrence;
                menu.AddItem(new GUIContent(selectedName), selected, () =>
                {
                    if (!guard())
                        return;
                    using SerializedObject data = new SerializedObject(target);
                    SerializedProperty field = data.FindProperty(path);
                    field.FindPropertyRelative("DialogueName").stringValue = selectedName;
                    field.FindPropertyRelative("Occurrence").intValue = occurrence;
                    data.ApplyModifiedProperties();
                    StudioFieldMenu.Notify(target);
                });
            }
            if (occurrences.Count == 0)
                menu.AddDisabledItem(new GUIContent("No Dialogue on this object"));
            menu.DropDown(rect);
        }

        #endregion
        #endregion
    }
}
