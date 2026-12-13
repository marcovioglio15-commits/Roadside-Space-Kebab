using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Draws settings foldouts and the override checkbox for graph blocks.</summary>
    internal static class DialoguePolicyControls
    {
        #region Methods
        #region Drawing
        /// <summary>Opens the field group when it is expanded and the block overrides it.</summary>
        /// <param name="settings">Settings object that supplies the fields.</param>
        /// <param name="sections">Foldouts in the current editor.</param>
        /// <param name="overrides">Groups this block overrides. Null for card defaults.</param>
        /// <param name="section">Group controlled by this checkbox.</param>
        /// <param name="title">Foldout heading.</param>
        /// <param name="tooltip">Hint shown over the heading.</param>
        /// <param name="fields">Fields included in the group menu.</param>
        /// <returns>True if the fields should be drawn.</returns>
        internal static bool Section(SerializedProperty settings, ObjectStudioSections sections, SerializedProperty overrides,
            DialoguePolicySection section, string title, string tooltip, params string[] fields)
        {
            if (overrides == null)
                return sections.Draw(title, tooltip, settings, fields);
            using (new EditorGUILayout.HorizontalScope())
            {
                bool open = sections.Draw(title, tooltip, settings, fields);
                bool enabled = (overrides.intValue & (int)section) != 0;
                Rect tick = EditorGUILayout.GetControlRect(false, EditorGUIUtility.singleLineHeight + 4f, GUILayout.Width(78f));
                // Changing the foldout only changes the view. The checkbox edits the draft.
                EditorGUI.BeginChangeCheck();
                enabled = EditorGUI.ToggleLeft(tick, new GUIContent("Override", "Use this block's settings for this group."), enabled);
                if (EditorGUI.EndChangeCheck())
                    overrides.intValue = enabled ? overrides.intValue | (int)section : overrides.intValue & ~(int)section;
                return open && enabled;
            }
        }
        #endregion
        #endregion
    }
}
