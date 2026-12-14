using System;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Lets another interaction wait for a whole dialogue or a specific graph step.</summary>
    internal static class DialogueStepControls
    {
        #region Methods

        #region Drawing

        /// <summary>Shows the step picker when the selected interaction is Dialogue.</summary>
        /// <param name="property">Settings for the step to wait for.</param>
        /// <param name="source">Interaction selected as the completion source.</param>
        internal static void Draw(SerializedProperty property, ObjectInteraction source)
        {
            if (property == null || source is not ObjectDialogue dialogue)
                return;
            DialogueStepReference selected = (DialogueStepReference)property.boxedValue;
            DrawChoice(property, dialogue, selected, -1);
        }

        /// <summary>Shows a step picker for one interaction in a list of completion sources.</summary>
        /// <param name="steps">Steps saved in the same order as the sources.</param>
        /// <param name="index">Completion source index.</param>
        /// <param name="source">Selected source component.</param>
        internal static void DrawArray(SerializedProperty steps, int index, ObjectInteraction source)
        {
            if (source is not ObjectDialogue dialogue)
                return;
            DialogueStepReference selected = index < steps.arraySize ? (DialogueStepReference)steps.GetArrayElementAtIndex(index).boxedValue : null;
            DrawChoice(steps, dialogue, selected, index);
        }

        /// <summary>Lists whole-tree completion and checkpoints from the default and spawn trees.</summary>
        /// <param name="property">Field or list that receives the new step.</param>
        /// <param name="dialogue">Dialogue that supplies the trees.</param>
        /// <param name="selected">Current step, if one is selected.</param>
        /// <param name="index">List index, or minus one for a single step field.</param>
        private static void DrawChoice(SerializedProperty property, ObjectDialogue dialogue, DialogueStepReference selected, int index)
        {
            string label = Label(dialogue.Settings.Tree, selected);
            using StudioFieldLayout field = new StudioFieldLayout(new GUIContent("Dialogue Step", property.tooltip));
            Rect rect = field.GetRect(EditorGUIUtility.singleLineHeight);
            rect = field.ValueRect(rect);
            if (!GUI.Button(rect, new GUIContent(label, "Wait for the whole dialogue or select a finished entry."), EditorStyles.popup))
                return;
            UnityEngine.Object owner = property.serializedObject.targetObject;
            string path = property.propertyPath;
            Func<bool> guard = StudioFieldMenu.Guard(owner, path);
            GenericMenu menu = new GenericMenu { allowDuplicateNames = true };
            Add(menu, "Whole Tree", selected, new DialogueStepReference(), owner, path, guard, index);
            AddTree(menu, dialogue.Settings.Tree, selected, owner, path, guard, index);
            if (dialogue.Settings.UseSpawnTrees && dialogue.Settings.SpawnTrees != null)
                foreach (DialogueSpawnTree rule in dialogue.Settings.SpawnTrees)
                    if (rule?.Tree != null)
                        AddTree(menu, rule.Tree, selected, owner, path, guard, index);
            menu.DropDown(rect);
        }

        /// <summary>Finds the name of the selected step in the default tree.</summary>
        /// <param name="tree">Default tree used for the current label.</param>
        /// <param name="step">Selected checkpoint.</param>
        /// <returns>Label for the step picker.</returns>
        private static string Label(DialogueTree tree, DialogueStepReference step)
        {
            if (step == null || string.IsNullOrEmpty(step.Block))
                return "Whole Tree";
            if (tree?.Nodes != null)
                foreach (DialogueNode block in tree.Nodes)
                    if (block != null && block.Id == step.Block)
                    {
                        if (string.IsNullOrEmpty(step.Entry))
                            return block.Name + " / Any Entry";
                        if (block.Entries != null)
                            foreach (DialogueRow row in block.Entries)
                                if (row != null && row.Id == step.Entry)
                                    return block.Name + " / " + row.Name;
                    }
            return "Spawn Variant Step";
        }

        /// <summary>Adds the blocks that can finish a page and their entries to the picker.</summary>
        /// <param name="menu">Popup receiving choices.</param>
        /// <param name="tree">Tree that supplies block and entry IDs.</param>
        /// <param name="selected">Current step.</param>
        /// <param name="owner">Draft that receives the choice.</param>
        /// <param name="path">Property path for the step or list.</param>
        /// <param name="guard">Check that the original draft and field are still open.</param>
        /// <param name="index">List index, or minus one for a single step field.</param>
        private static void AddTree(GenericMenu menu, DialogueTree tree, DialogueStepReference selected, UnityEngine.Object owner, string path, Func<bool> guard, int index)
        {
            if (tree?.Nodes == null)
                return;
            foreach (DialogueNode block in tree.Nodes)
            {
                // Routing and End never publish a finished entry.
                if (block == null || block.End || block.Type == DialogueBlockType.Routing || block.Entries == null || block.Entries.Length == 0)
                    continue;
                string prefix = tree.name + "/" + block.Name + "/";
                Add(menu, prefix + "Any Entry", selected, new DialogueStepReference { Block = block.Id }, owner, path, guard, index);
                foreach (DialogueRow row in block.Entries)
                    if (row != null)
                        Add(menu, prefix + row.Name, selected, new DialogueStepReference { Block = block.Id, Entry = row.Id }, owner, path, guard, index);
            }
        }

        /// <summary>Adds a choice that writes the step if the draft is still open.</summary>
        /// <param name="menu">Popup receiving the option.</param>
        /// <param name="label">Visible named choice.</param>
        /// <param name="selected">Current value.</param>
        /// <param name="value">Block and entry IDs to save.</param>
        /// <param name="owner">Draft that receives the choice.</param>
        /// <param name="path">Property path for the step or list.</param>
        /// <param name="guard">Check that the original draft and field are still open.</param>
        /// <param name="index">List index, or minus one for a single step field.</param>
        private static void Add(GenericMenu menu, string label, DialogueStepReference selected, DialogueStepReference value, UnityEngine.Object owner, string path, Func<bool> guard, int index)
        {
            menu.AddItem(new GUIContent(label), selected != null && selected.Block == value.Block && selected.Entry == value.Entry, () =>
            {
                if (!guard())
                    return;
                using SerializedObject data = new SerializedObject(owner);
                SerializedProperty destination = data.FindProperty(path);
                if (index >= 0)
                {
                    // Add missing step slots only when the user chooses one.
                    while (destination.arraySize <= index)
                    {
                        destination.arraySize++;
                        destination.GetArrayElementAtIndex(destination.arraySize - 1).boxedValue = new DialogueStepReference();
                    }
                    destination = destination.GetArrayElementAtIndex(index);
                }
                destination.boxedValue = value;
                data.ApplyModifiedProperties();
                StudioFieldMenu.Notify(owner);
            });
        }

        #endregion

        #endregion
    }
}
