using System.Collections.Generic;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.AudioStudio.Editor
{
    /// <summary>Shows menu triggers with catalog choices only for enabled sounds.</summary>
    internal static class AudioMenuControls
    {
        #region Methods
        #region Controls
        /// <summary>Edits the main-menu music and shared UI feedback in the pending preset.</summary>
        /// <param name="menu">Serialized menu configuration.</param>
        /// <param name="events">Current draft event bindings.</param>
        public static void Draw(SerializedProperty menu, List<AudioBinding> events)
        {
            // Disabled triggers retain their selection without showing unused fields.
            Trigger(menu, "Music", "MusicEvent", events);
            Trigger(menu, "Hover", "HoverEvent", events);
            Trigger(menu, "Confirm", "ConfirmEvent", events);
        }

        /// <summary>Pairs one trigger with a popup containing existing event keys.</summary>
        /// <param name="menu">Serialized menu configuration.</param>
        /// <param name="toggle">Trigger field name.</param>
        /// <param name="key">Catalog key field name.</param>
        /// <param name="events">Available event bindings.</param>
        private static void Trigger(SerializedProperty menu, string toggle, string key, List<AudioBinding> events)
        {
            // Keep invalid or removed keys visible so validation can report them.
            StudioFields.Draw(menu, toggle);
            if (!menu.FindPropertyRelative(toggle).boolValue)
                return;
            SerializedProperty selection = menu.FindPropertyRelative(key);
            GUIContent label = new GUIContent(selection.displayName, selection.tooltip);
            if (!EditorGUILayout.DropdownButton(new GUIContent(label.text + ": " + selection.stringValue, label.tooltip), FocusType.Keyboard))
                return;
            GenericMenu choices = new GenericMenu();
            SerializedObject data = menu.serializedObject;
            string path = selection.propertyPath;
            foreach (AudioBinding binding in events)
                if (binding != null && !string.IsNullOrEmpty(binding.Key))
                {
                    string value = binding.Key;
                    choices.AddItem(new GUIContent(value), selection.stringValue == value, () => Assign(data, path, value));
                }
            choices.ShowAsContext();
        }

        /// <summary>Records a popup selection through the same draft notification used by studio fields.</summary>
        /// <param name="data">Pending preset serialization.</param>
        /// <param name="path">Selected key property path.</param>
        /// <param name="value">Catalog key to retain.</param>
        private static void Assign(SerializedObject data, string path, string value)
        {
            // Native serialized edits preserve Undo and shared Apply/Discard tracking.
            data.Update();
            data.FindProperty(path).stringValue = value;
            data.ApplyModifiedProperties();
            StudioFieldMenu.Notify(data.targetObject);
        }
        #endregion
        #endregion
    }
}
