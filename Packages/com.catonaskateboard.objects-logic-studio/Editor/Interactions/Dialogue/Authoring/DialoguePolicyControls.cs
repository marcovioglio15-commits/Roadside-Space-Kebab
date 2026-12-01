using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Pairs branch settings dropdowns with independent override ticks.</summary>
    internal static class DialoguePolicyControls
    {
        #region Methods
        #region Drawing
        /// <summary>Shows local values only when this node overrides the selected settings section.</summary>
        /// <param name="settings">Serialized policy represented by the dropdown.</param>
        /// <param name="sections">Foldout state retained by the editor.</param>
        /// <param name="overrides">Branch section mask, or null for the interaction's default settings.</param>
        /// <param name="section">Bit corresponding to this dropdown.</param>
        /// <param name="title">Dropdown title.</param>
        /// <param name="tooltip">Purpose of this section.</param>
        /// <param name="fields">Relative fields included in section copy and paste.</param>
        /// <returns>True when the enabled section is expanded.</returns>
        internal static bool Section(SerializedProperty settings, ObjectStudioSections sections, SerializedProperty overrides,
            DialoguePolicySection section, string title, string tooltip, params string[] fields)
        {
            // Default interaction settings retain their existing foldouts and field groups.
            if (overrides == null)
                return sections.Draw(title, tooltip, settings, fields);
            using (new EditorGUILayout.HorizontalScope())
            {
                bool open = sections.Draw(title, tooltip, settings, fields);
                bool enabled = (overrides.intValue & (int)section) != 0;
                Rect tick = EditorGUILayout.GetControlRect(false, EditorGUIUtility.singleLineHeight + 4f, GUILayout.Width(78f));
                // Folding is navigation; the adjacent tick is a serialized draft edit.
                EditorGUI.BeginChangeCheck();
                enabled = EditorGUI.ToggleLeft(tick, new GUIContent("Override", "Use this node's values for this section. Unchecked inherits the interaction settings."), enabled);
                if (EditorGUI.EndChangeCheck())
                    overrides.intValue = enabled ? overrides.intValue | (int)section : overrides.intValue & ~(int)section;
                return open && enabled;
            }
        }
        #endregion
        #endregion
    }
}
