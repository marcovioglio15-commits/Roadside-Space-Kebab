using System;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.StudioColors.Editor
{
    /// <summary>Draws serialized lists with controls to add, move or remove one element.</summary>
    public static class StudioArrayGUI
    {
        #region Methods
        #region Controls

        /// <summary>Draws a foldout and adds the field's context menu to its header.</summary>
        /// <param name="property">Section, struct or array represented by the header.</param>
        /// <param name="label">Visible caption and tooltip.</param>
        /// <returns>The expanded state requested by the control.</returns>
        public static bool Foldout(SerializedProperty property, GUIContent label)
        {
            Rect rect = EditorGUILayout.GetControlRect(false, EditorGUIUtility.singleLineHeight + 4f);
            StudioFieldMenu.Context(rect, property);
            StudioFoldoutGUI.Background(rect);
            using StudioFieldColors colors = new StudioFieldColors(rect, StudioFieldColors.Key(property));
            return EditorGUI.Foldout(rect, property.isExpanded, label, true);
        }

        /// <summary>Shows an element's foldout and buttons to move or remove it.</summary>
        /// <param name="array">Array containing the element.</param>
        /// <param name="index">Current element index.</param>
        /// <param name="label">Element caption and tooltip.</param>
        /// <returns>True when removal or movement invalidated the current drawing pass.</returns>
        public static bool Header(SerializedProperty array, int index, GUIContent label)
        {
            // Return after a structural edit so the caller can stop drawing rows with old indices.
            SerializedProperty element = array.GetArrayElementAtIndex(index);
            using EditorGUILayout.HorizontalScope row = new EditorGUILayout.HorizontalScope();
            Rect rect = EditorGUILayout.GetControlRect(false, EditorGUIUtility.singleLineHeight + 4f);
            StudioFieldMenu.Context(rect, element);
            StudioFoldoutGUI.Background(rect);
            using (new StudioFieldColors(rect, StudioFieldColors.Key(element)))
                element.isExpanded = EditorGUI.Foldout(rect, element.isExpanded, label, true);
            using (new EditorGUI.DisabledScope(index == 0))
                if (GUILayout.Button(new GUIContent("^", "Move this element up."), GUILayout.Width(24f)))
                {
                    array.MoveArrayElement(index, index - 1);
                    return true;
                }
            using (new EditorGUI.DisabledScope(index + 1 == array.arraySize))
                if (GUILayout.Button(new GUIContent("v", "Move this element down."), GUILayout.Width(24f)))
                {
                    array.MoveArrayElement(index, index + 1);
                    return true;
                }
            if (!GUILayout.Button(new GUIContent("-", "Remove only this element. Undo restores it."), GUILayout.Width(24f)))
                return false;
            int count = array.arraySize;
            array.DeleteArrayElementAtIndex(index);
            // Unity can clear an object reference first. Delete the empty entry if the size stayed the same.
            if (array.arraySize == count)
                array.DeleteArrayElementAtIndex(index);
            return true;
        }

        /// <summary>Appends one row with its default value or an empty reference.</summary>
        /// <param name="array">Array receiving the new element.</param>
        /// <param name="label">Add command caption.</param>
        /// <param name="create">Factory for the initial serialized value.</param>
        public static void Add(SerializedProperty array, string label, Func<object> create)
        {
            if (!StudioButton.Draw(new GUIContent("+ " + label, "Add a new element at the end of the list.")))
                return;
            array.arraySize++;
            SerializedProperty added = array.GetArrayElementAtIndex(array.arraySize - 1);
            if (added.propertyType == SerializedPropertyType.ObjectReference)
                added.objectReferenceValue = null;
            else
                added.boxedValue = create();
            added.isExpanded = true;
        }

        /// <summary>Shows the full list and uses the field controls to edit each open element.</summary>
        /// <param name="array">Serialized array to edit.</param>
        /// <param name="label">Array caption and tooltip.</param>
        /// <returns>Whether the array is expanded.</returns>
        public static bool Draw(SerializedProperty array, GUIContent label)
        {
            // Copy and Paste on the header work on the whole list.
            Rect rect = EditorGUILayout.GetControlRect(false, EditorGUIUtility.singleLineHeight + 4f);
            StudioFieldMenu.Context(rect, array);
            StudioFoldoutGUI.Background(rect);
            using (new StudioFieldColors(rect, StudioFieldColors.Key(array)))
                array.isExpanded = EditorGUI.Foldout(rect, array.isExpanded, label, true);
            if (!array.isExpanded)
                return false;
            using EditorGUI.IndentLevelScope indent = new EditorGUI.IndentLevelScope();
            for (int index = 0; index < array.arraySize; index++)
            {
                if (Header(array, index, new GUIContent("Element " + (index + 1), array.tooltip)))
                    break;
                SerializedProperty element = array.GetArrayElementAtIndex(index);
                if (element.isExpanded)
                    StudioFieldGUI.PropertyField(element, new GUIContent("Value", element.tooltip), true);
            }
            Add(array, "Add Element", () =>
            {
                Type type = StudioPropertySchema.Resolve(array);
                Type element = type.IsArray ? type.GetElementType() : type.GetGenericArguments()[0];
                return element == typeof(string) ? string.Empty : Activator.CreateInstance(element);
            });
            return true;
        }

        #endregion
        #endregion
    }
}
