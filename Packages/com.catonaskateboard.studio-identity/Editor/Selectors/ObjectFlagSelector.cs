using CatOnASkateboard.StudioColors.Editor;
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.StudioIdentity.Editor
{
    /// <summary>Draws the searchable picker for single flags and flag lists.</summary>
    public static class ObjectFlagSelector
    {
        #region Events

        /// <summary>Notifies workspaces when the picker changes a field.</summary>
        public static event Action<UnityEngine.Object> SelectionChanged;
        /// <summary>Lets tools reject a picker choice after the user switches drafts or objects.</summary>
        public static event Action<UnityEngine.Object, string, List<Func<bool>>> CollectSelectionGuards;

        #endregion

        #region Methods

        #region Drawing

        /// <summary>Draws a flag picker in a tool with automatic layout.</summary>
        /// <param name="property">Serialized flag reference or flag-reference array.</param>
        /// <param name="label">Label override. Null uses the field label and tooltip.</param>
        public static void Draw(SerializedProperty property, GUIContent label = null)
        {
            label ??= new GUIContent(property.displayName, property.tooltip);
            using StudioFieldLayout layout = new StudioFieldLayout(label);
            Draw(layout.GetRect(EditorGUIUtility.singleLineHeight), property, label, layout);
        }

        /// <summary>Draws a flag picker inside the rectangle supplied by the Inspector.</summary>
        /// <param name="rect">Available field rectangle.</param>
        /// <param name="property">Flag or flag list to edit.</param>
        /// <param name="label">Field label and tooltip.</param>
        public static void Draw(Rect rect, SerializedProperty property, GUIContent label)
        {
            using StudioFieldLayout layout = new StudioFieldLayout(label);
            Draw(rect, property, label, layout);
        }

        /// <summary>Lays out the dropdown and create button for either editor entry point.</summary>
        /// <param name="rect">Full area for the label and picker.</param>
        /// <param name="property">Flag or flag list to edit.</param>
        /// <param name="label">Field label and tooltip.</param>
        /// <param name="layout">Label and field layout for this row.</param>
        private static void Draw(Rect rect, SerializedProperty property, GUIContent label, StudioFieldLayout layout)
        {
            StudioFieldMenu.Context(rect, property);
            using StudioFieldColors colors = new StudioFieldColors(rect, StudioFieldColors.Key(property));
            EditorGUI.BeginProperty(rect, label, property);
            Rect field = layout.ValueRect(rect);
            Rect create = new Rect(field.xMax - 26f, field.y, 26f, field.height);
            field.width -= 30f;
            // Save the owner and path so popup actions can reopen the field later.
            UnityEngine.Object owner = property.serializedObject.targetObject;
            string path = property.propertyPath;
            if (EditorGUI.DropdownButton(field, new GUIContent(Label(property), property.tooltip), FocusType.Keyboard))
                PopupWindow.Show(field, new ObjectFlagPopup(owner, path, CaptureGuard(owner, path)));
            if (GUI.Button(create, new GUIContent("+", "Create a new object flag and select it here."), EditorStyles.miniButton))
                Create(owner, path, CaptureGuard(owner, path));
            EditorGUI.EndProperty();
        }

        /// <summary>Shows the first flag and the number of additional entries in the picker row.</summary>
        /// <param name="property">Flag reference or array.</param>
        /// <returns>Flag name, count, or empty-state label.</returns>
        private static string Label(SerializedProperty property)
        {
            if (!property.isArray)
                return property.objectReferenceValue is ObjectFlag flag ? flag.DisplayName : "None";
            if (property.arraySize == 0)
                return "None";
            ObjectFlag first = property.GetArrayElementAtIndex(0).objectReferenceValue as ObjectFlag;
            return (first != null ? first.DisplayName : "Missing Flag")
                + (property.arraySize > 1 ? " + " + (property.arraySize - 1) : string.Empty);
        }

        #endregion

        #region Selection

        /// <summary>Collects checks to run before a delayed picker choice is applied.</summary>
        /// <param name="owner">Object or workspace that contains the field.</param>
        /// <param name="path">Serialized path within the owner.</param>
        /// <returns>A check that the owner still exists and the tool still edits the same field.</returns>
        private static Func<bool> CaptureGuard(UnityEngine.Object owner, string path)
        {
            // A picker can stay open while the user moves to a different prefab or interaction.
            List<Func<bool>> guards = new List<Func<bool>>();
            CollectSelectionGuards?.Invoke(owner, path, guards);
            return () =>
            {
                if (owner == null)
                    return false;
                foreach (Func<bool> guard in guards)
                    if (!guard())
                        return false;
                return true;
            };
        }

        /// <summary>Opens the flag creation form and assigns the result if the field is still current.</summary>
        /// <param name="owner">Object containing the requested field.</param>
        /// <param name="path">Original serialized field.</param>
        /// <param name="current">Checks whether the opening field is still active.</param>
        /// <param name="name">Optional name suggested by the search filter.</param>
        internal static void Create(UnityEngine.Object owner, string path, Func<bool> current, string name = "")
        {
            // Keep the new flag asset even if the user moved away from the original field.
            ObjectFlagCreateWindow.Open(flag =>
            {
                if (current())
                    Assign(owner, path, flag, true);
            }, name);
        }

        /// <summary>Reads current flags and missing entries when a popup opens.</summary>
        /// <param name="owner">Object containing the field.</param>
        /// <param name="path">Serialized flag or array path.</param>
        /// <param name="multiple">Whether the field holds more than one flag.</param>
        /// <param name="missing">Whether the list includes empty or deleted references.</param>
        /// <returns>The current flags, or an empty set if the field is gone.</returns>
        internal static HashSet<ObjectFlag> Read(UnityEngine.Object owner, string path, out bool multiple, out bool missing)
        {
            HashSet<ObjectFlag> selected = new HashSet<ObjectFlag>();
            multiple = false;
            missing = false;
            if (owner == null)
                return selected;
            using SerializedObject data = new SerializedObject(owner);
            SerializedProperty property = data.FindProperty(path);
            if (property == null)
                return selected;
            multiple = property.isArray;
            if (multiple)
                for (int index = 0; index < property.arraySize; index++)
                {
                    if (property.GetArrayElementAtIndex(index).objectReferenceValue is ObjectFlag flag)
                        selected.Add(flag);
                    else
                        missing = true;
                }
            else if (property.objectReferenceValue is ObjectFlag flag)
                selected.Add(flag);
            return selected;
        }

        /// <summary>Removes empty or broken flag entries when the user asks for cleanup.</summary>
        /// <param name="owner">Object containing the selection.</param>
        /// <param name="path">Serialized flag array path.</param>
        internal static void RemoveMissing(UnityEngine.Object owner, string path)
        {
            // Reopen the current field because the popup can outlive the original property.
            if (owner == null)
                return;
            using SerializedObject data = new SerializedObject(owner);
            SerializedProperty property = data.FindProperty(path);
            if (property == null || !property.isArray)
                return;

            // Clear a stale reference before deleting its slot. Work backwards to keep indices valid.
            for (int index = property.arraySize - 1; index >= 0; index--)
                if (property.GetArrayElementAtIndex(index).objectReferenceValue == null)
                {
                    property.GetArrayElementAtIndex(index).objectReferenceValue = null;
                    property.DeleteArrayElementAtIndex(index);
                }
            if (data.ApplyModifiedProperties())
                Notify(owner);
        }

        /// <summary>Saves a flag selection to the current field with Unity Undo.</summary>
        /// <param name="owner">Object containing the field.</param>
        /// <param name="path">Serialized flag or array path.</param>
        /// <param name="flag">Chosen flag, or null to clear the selection.</param>
        /// <param name="selected">Whether this flag should be included.</param>
        internal static void Assign(UnityEngine.Object owner, string path, ObjectFlag flag, bool selected)
        {
            if (owner == null)
                return;
            using SerializedObject data = new SerializedObject(owner);
            SerializedProperty property = data.FindProperty(path);
            if (property == null)
                return;
            // One-slot fields replace their value. Lists add, remove, or clear entries.
            if (!property.isArray)
                property.objectReferenceValue = flag;
            else if (flag == null)
                property.arraySize = 0;
            else
            {
                for (int index = 0; index < property.arraySize; index++)
                    if (property.GetArrayElementAtIndex(index).objectReferenceValue == flag)
                    {
                        if (selected)
                            return;
                        property.GetArrayElementAtIndex(index).objectReferenceValue = null;
                        property.DeleteArrayElementAtIndex(index);
                        if (data.ApplyModifiedProperties())
                            Notify(owner);
                        return;
                    }
                if (selected)
                {
                    property.arraySize++;
                    property.GetArrayElementAtIndex(property.arraySize - 1).objectReferenceValue = flag;
                }
            }
            if (data.ApplyModifiedProperties())
                Notify(owner);
        }

        /// <summary>Tells the source tool to refresh after a popup edit.</summary>
        /// <param name="owner">Draft, component, or asset that received the selection.</param>
        private static void Notify(UnityEngine.Object owner)
        {
            // The popup runs outside the source window's usual field change check.
            StudioFieldMenu.Notify(owner);
            SelectionChanged?.Invoke(owner);
        }

        #endregion

        #endregion
    }

    /// <summary>Uses the Studio flag picker for Object Flag references in standard Inspectors.</summary>
    [CustomPropertyDrawer(typeof(ObjectFlag))]
    internal sealed class ObjectFlagDrawer : PropertyDrawer
    {
        #region Methods

        #region Drawing

        /// <summary>Draws the flag dropdown and create button in the Inspector.</summary>
        /// <param name="position">Unity's property rectangle.</param>
        /// <param name="property">Serialized flag reference.</param>
        /// <param name="label">Inspector label.</param>
        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            ObjectFlagSelector.Draw(position, property, label);
        }

        /// <summary>Reserves room for the label to wrap above the picker in a narrow Inspector.</summary>
        /// <param name="property">Serialized flag reference.</param>
        /// <param name="label">Inspector label.</param>
        /// <returns>Height of the flag selector and its caption.</returns>
        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            using StudioFieldLayout layout = new StudioFieldLayout(label);
            return layout.Height(EditorGUIUtility.singleLineHeight);
        }

        #endregion

        #endregion
    }
}
