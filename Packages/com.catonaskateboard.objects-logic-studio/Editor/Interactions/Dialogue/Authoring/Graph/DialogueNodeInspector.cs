using System;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Draws settings, triggers and links for the selected block.</summary>
    internal static class DialogueNodeInspector
    {
        #region State

        private static readonly ObjectStudioSections policySections = new ObjectStudioSections();

        #endregion

        #region Methods

        #region Drawing

        /// <summary>Shows the block's fields and opens the row selected in the graph.</summary>
        /// <param name="property">Selected block's serialized data.</param>
        /// <param name="tree">Tree that supplies destination blocks.</param>
        /// <param name="rowId">ID of the selected row, if one is selected.</param>
        /// <param name="orders">Available Orders settings for the trigger picker, if any.</param>
        /// <param name="destination">Object for which this tree is being edited.</param>
        internal static void Draw(SerializedProperty property, DialogueTree tree, string rowId, OrderSettings orders, GameObject destination)
        {
            HoverControls.Field(property, "Name");
            HoverControls.Field(property, "End");
            if (property.FindPropertyRelative("End").boolValue)
                return;
            HoverControls.Field(property, "Routing", "Routing Block");
            bool routing = property.FindPropertyRelative("Routing").boolValue;
            if (!routing)
            {
                ExtendedInteractionControls.DrawDialogue(property.FindPropertyRelative("Policy"), policySections, false,
                    property.FindPropertyRelative("Overrides"));
                HoverControls.Field(property, "Selection");
            }
            bool weighted = !routing && property.FindPropertyRelative("Selection").enumValueIndex == (int)DialogueSelection.WeightedRandom;
            SerializedProperty entries = property.FindPropertyRelative("Entries");
            EditorGUILayout.LabelField("Entries", EditorStyles.boldLabel);
            using StudioIndentScope indent = new StudioIndentScope();
            // Routing rows only need a trigger and a destination.
            for (int index = 0; index < entries.arraySize; index++)
            {
                SerializedProperty row = entries.GetArrayElementAtIndex(index);
                if (row.FindPropertyRelative("Id").stringValue == rowId)
                    row.isExpanded = true;
                if (StudioArrayGUI.Header(entries, index, new GUIContent(row.FindPropertyRelative("Name").stringValue, entries.tooltip)))
                    break;
                if (!row.isExpanded)
                    continue;
                using StudioIndentScope rowIndent = new StudioIndentScope();
                HoverControls.Field(row, "Name");
                if (!routing)
                    DialogueEntryControls.Draw(row.FindPropertyRelative("Entry"));
                Trigger(row.FindPropertyRelative("Trigger"), orders, destination);
                if (weighted)
                    HoverControls.Field(row, "Weight");
                Connection(row.FindPropertyRelative("Next"), tree, routing ? "Next Block" : "After Final Page");
            }
        }

        /// <summary>Shows a block picker by title and saves the chosen block's ID.</summary>
        /// <param name="property">Field that stores the destination ID.</param>
        /// <param name="tree">Tree that supplies block choices.</param>
        /// <param name="label">Label shown by the picker.</param>
        internal static void Connection(SerializedProperty property, DialogueTree tree, string label)
        {
            string[] names = new string[tree.Nodes.Length + 1];
            names[0] = "Choose Block";
            int selected = 0;
            for (int index = 0; index < tree.Nodes.Length; index++)
            {
                names[index + 1] = tree.Nodes[index].Name;
                if (tree.Nodes[index].Id == property.stringValue)
                    selected = index + 1;
            }
            EditorGUI.BeginChangeCheck();
            selected = StudioFieldGUI.Popup(new GUIContent(label, property.tooltip), selected, names);
            if (EditorGUI.EndChangeCheck())
                property.stringValue = selected == 0 ? string.Empty : tree.Nodes[selected - 1].Id;
        }

        /// <summary>Draws the trigger field and buttons to open, copy or create its asset.</summary>
        /// <param name="property">Row's trigger reference.</param>
        /// <param name="orders">Available Orders settings for the trigger editor, if any.</param>
        /// <param name="destination">Object that supplies local triggers, if known.</param>
        private static void Trigger(SerializedProperty property, OrderSettings orders, GameObject destination)
        {
            StudioFieldGUI.PropertyField(property);
            using StudioButton.RowScope buttons = new StudioButton.RowScope();
            using (new EditorGUI.DisabledScope(property.objectReferenceValue == null))
            {
                if (StudioButton.Draw(new GUIContent("Open Trigger", "Edit this trigger in its own window.")))
                    DialogueTriggerWindow.Open((DialogueTriggerPreset)property.objectReferenceValue, orders, destination);
                if (StudioButton.Draw(new GUIContent("Make Copy", "Save a copy and use it on this row.")))
                {
                    DialogueTriggerPreset copy = ObjectPresetCopy.Save((DialogueTriggerPreset)property.objectReferenceValue);
                    if (copy != null)
                        property.objectReferenceValue = copy;
                }
            }
            if (!StudioButton.Draw(new GUIContent("New Trigger", "Create a trigger and assign it to this row.")))
                return;
            string path = EditorUtility.SaveFilePanelInProject("New Trigger", "Dialogue Trigger", "asset", "Save the trigger preset.");
            if (string.IsNullOrEmpty(path))
                return;
            DialogueTriggerPreset trigger = ScriptableObject.CreateInstance<DialogueTriggerPreset>();
            AssetDatabase.CreateAsset(trigger, AssetDatabase.GenerateUniqueAssetPath(path));
            Undo.RegisterCreatedObjectUndo(trigger, "Create Dialogue Trigger");
            property.objectReferenceValue = trigger;
            DialogueTriggerWindow.Open(trigger, orders, destination);
        }

        #endregion

        #endregion
    }
}
