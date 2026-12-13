using System.Collections.Generic;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.AudioStudio.Editor
{
    /// <summary>Lets the Audio Preset choose a title track and default menu sounds.</summary>
    internal static class AudioMenuControls
    {
        #region Methods
        #region Controls
        /// <summary>Draws the toggles for menu music, focus and confirmation.</summary>
        /// <param name="menu">Serialized menu configuration.</param>
        /// <param name="events">Current draft event bindings.</param>
        public static void Draw(SerializedProperty menu, List<AudioBinding> events)
        {
            Trigger(menu, "Music", "MusicEvent", events);
            Trigger(menu, "Hover", "HoverEvent", events);
            Trigger(menu, "Confirm", "ConfirmEvent", events);
        }

        /// <summary>Shows an event picker when a menu sound is enabled.</summary>
        /// <param name="menu">Serialized menu configuration.</param>
        /// <param name="toggle">Field that turns the menu sound on or off.</param>
        /// <param name="key">Field that stores the selected event key.</param>
        /// <param name="events">Available event bindings.</param>
        private static void Trigger(SerializedProperty menu, string toggle, string key, List<AudioBinding> events)
        {
            // Show the saved key even if the draft's event list no longer contains it.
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

        /// <summary>Saves the selected key in the draft and refreshes the Apply state.</summary>
        /// <param name="data">Pending preset serialization.</param>
        /// <param name="path">Serialized path of the field the picker edits.</param>
        /// <param name="value">Selected event key.</param>
        private static void Assign(SerializedObject data, string path, string value)
        {
            data.Update();
            data.FindProperty(path).stringValue = value;
            data.ApplyModifiedProperties();
            StudioFieldMenu.Notify(data.targetObject);
        }
        #endregion
        #endregion
    }
}
