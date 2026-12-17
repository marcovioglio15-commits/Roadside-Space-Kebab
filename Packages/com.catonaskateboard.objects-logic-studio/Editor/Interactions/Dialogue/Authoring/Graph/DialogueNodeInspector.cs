using System;
using System.Collections.Generic;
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
            HoverControls.Field(property, "Type", "Block Type");
            DialogueBlockType type = (DialogueBlockType)property.FindPropertyRelative("Type").intValue;
            bool routing = type == DialogueBlockType.Routing;
            if (type == DialogueBlockType.Interruption)
            {
                SerializedProperty always = property.FindPropertyRelative("AlwaysInterrupt");
                bool wasAlways = always.boolValue;
                HoverControls.Field(property, "AlwaysInterrupt", "Always Interrupt");
                if (!wasAlways && always.boolValue)
                    RemoveIncomingInterruptions(property.serializedObject.FindProperty("Nodes"), property.FindPropertyRelative("Id").stringValue);
            }
            if (!routing)
            {
                ExtendedInteractionControls.DrawDialogue(property.FindPropertyRelative("Policy"), policySections, false,
                    property.FindPropertyRelative("Overrides"), type == DialogueBlockType.Interruption);
                HoverControls.Field(property, "Selection");
            }
            Interruptions(property.FindPropertyRelative("Interruptions"), tree);
            bool weighted = !routing && property.FindPropertyRelative("Selection").enumValueIndex == (int)DialogueSelection.WeightedRandom;
            SerializedProperty entries = property.FindPropertyRelative("Entries");
            EditorGUILayout.LabelField(routing ? "Triggers" : "Entries", EditorStyles.boldLabel);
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
                SerializedProperty next = row.FindPropertyRelative("Next");
                SerializedProperty route = row.FindPropertyRelative("Route");
                switch (type)
                {
                    case DialogueBlockType.Routing:
                        Connection(next, tree, "Next Block", block => !block.End && block.Type == DialogueBlockType.Dialogue, route: route);
                        break;
                    case DialogueBlockType.Interruption:
                        DialogueNode target = Connection(next, tree, "Return Block", block => block.Id != property.FindPropertyRelative("Id").stringValue,
                            "Resume Interrupted Block", route);
                        if (string.IsNullOrEmpty(next.stringValue) || target is { End: false, Type: not DialogueBlockType.Routing })
                            HoverControls.Field(row, "OpenReturnImmediately", "Open Return Immediately");
                        break;
                    default:
                        Connection(next, tree, "After Final Page", block => block.End || block.Type != DialogueBlockType.Interruption, route: route);
                        break;
                }
            }
        }

        /// <summary>Lists interruption targets in their priority order and allows repairing broken links.</summary>
        /// <param name="links">Serialized alternative connections of the selected block.</param>
        /// <param name="tree">Tree that supplies available interruption blocks.</param>
        private static void Interruptions(SerializedProperty links, DialogueTree tree)
        {
            if (links.arraySize == 0)
                return;
            EditorGUILayout.LabelField(new GUIContent("Interruption Links", "When target priorities tie, the first eligible link wins."), EditorStyles.boldLabel);
            using StudioIndentScope indent = new StudioIndentScope();
            for (int index = 0; index < links.arraySize; index++)
            {
                SerializedProperty link = links.GetArrayElementAtIndex(index);
                SerializedProperty target = link.FindPropertyRelative("Target");
                DialogueNode block = Array.Find(tree.Nodes, node => node?.Id == target.stringValue);
                if (StudioArrayGUI.Header(links, index, new GUIContent(block?.Name ?? "Missing Interruption Block", links.tooltip)))
                    break;
                if (link.isExpanded)
                    Connection(target, tree, "Interruption Block", node => !node.End && node.Type == DialogueBlockType.Interruption
                        && !node.IsGlobalInterruption, route: link.FindPropertyRelative("Route"));
            }
        }

        /// <summary>Removes explicit interruption links now supplied by the tree-wide setting.</summary>
        /// <param name="nodes">Nodes on the same serialized draft and Undo operation as the toggle.</param>
        /// <param name="targetId">ID of the interruption that now applies to the whole tree.</param>
        internal static void RemoveIncomingInterruptions(SerializedProperty nodes, string targetId)
        {
            for (int nodeIndex = 0; nodeIndex < nodes.arraySize; nodeIndex++)
            {
                SerializedProperty links = nodes.GetArrayElementAtIndex(nodeIndex).FindPropertyRelative("Interruptions");
                for (int linkIndex = links.arraySize - 1; linkIndex >= 0; linkIndex--)
                    if (links.GetArrayElementAtIndex(linkIndex).FindPropertyRelative("Target").stringValue == targetId)
                        links.DeleteArrayElementAtIndex(linkIndex);
            }
        }

        /// <summary>Shows a block picker by title and saves the chosen block's ID.</summary>
        /// <param name="property">Field that stores the destination ID.</param>
        /// <param name="tree">Tree that supplies block choices.</param>
        /// <param name="label">Label shown by the picker.</param>
        /// <param name="allowed">Filter for available destinations.</param>
        /// <param name="empty">Text shown for the empty destination.</param>
        /// <param name="route">Waypoints to clear when the destination changes, if the link displays an arrow.</param>
        /// <returns>Selected destination or null if no valid block is selected.</returns>
        internal static DialogueNode Connection(SerializedProperty property, DialogueTree tree, string label, Predicate<DialogueNode> allowed,
            string empty = "Choose Block", SerializedProperty route = null)
        {
            List<string> names = new List<string> { empty };
            List<DialogueNode> choices = new List<DialogueNode> { null };
            int selected = 0;
            foreach (DialogueNode block in tree.Nodes)
            {
                if (block == null || !allowed(block))
                    continue;
                if (block.Id == property.stringValue)
                    selected = choices.Count;
                choices.Add(block);
                names.Add(block.Name);
            }
            if (selected == 0 && !string.IsNullOrEmpty(property.stringValue))
            {
                selected = choices.Count;
                choices.Add(null);
                names.Add("Invalid Block");
            }
            EditorGUI.BeginChangeCheck();
            selected = StudioFieldGUI.Popup(new GUIContent(label, property.tooltip), selected, names.ToArray());
            if (EditorGUI.EndChangeCheck() && property.stringValue != (choices[selected]?.Id ?? string.Empty))
            {
                property.stringValue = choices[selected]?.Id ?? string.Empty;
                if (route != null)
                {
                    route.FindPropertyRelative("Edited").boolValue = false;
                    route.FindPropertyRelative("Points").ClearArray();
                }
            }
            return choices[selected];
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
