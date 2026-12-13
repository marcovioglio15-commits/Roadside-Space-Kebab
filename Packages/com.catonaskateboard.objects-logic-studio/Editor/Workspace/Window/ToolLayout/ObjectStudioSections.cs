using System;
using System.Collections.Generic;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Remembers open and closed groups without changing the card draft.</summary>
    [Serializable]
    internal sealed class ObjectStudioSections
    {
        #region Fields

        [Header("Menus")]
        [Tooltip("Foldouts to keep closed when the workspace reopens.")]
        [SerializeField]
        private List<string> closed = new List<string>();

        #endregion

        #region Methods

        #region Drawing

        /// <summary>Draws a foldout and opens its field menu on right-click.</summary>
        /// <param name="title">Heading used to save the foldout state.</param>
        /// <param name="tooltip">Hint shown over the heading.</param>
        /// <param name="parent">Settings object covered by this group, if any.</param>
        /// <param name="fields">Fields included in the group menu. Leave empty to include the whole parent.</param>
        /// <returns>True when the foldout is open.</returns>
        internal bool Draw(string title, string tooltip, SerializedProperty parent = null, params string[] fields)
        {
            if (ObjectGroupScope.Active)
                return ObjectGroupScope.Section(parent, title, tooltip, fields);
            // Folding is workspace navigation, so it does not enable Apply.
            bool changed = GUI.changed;
            Rect rect = EditorGUILayout.GetControlRect(false, EditorGUIUtility.singleLineHeight + 4f);
            string key = "ObjectsLogicStudio.Section." + title;
            if (Event.current.type == EventType.ContextClick && rect.Contains(Event.current.mousePosition))
                StudioFieldGroup.Context(rect, parent == null ? Array.Empty<SerializedProperty>() : fields.Length == 0
                    ? new[] { parent } : Array.ConvertAll(fields, parent.FindPropertyRelative), key);
            StudioFoldoutGUI.Background(rect);
            using StudioFieldColors colors = new StudioFieldColors(rect, key);
            bool wasOpen = !closed.Contains(title);
            bool open = EditorGUI.Foldout(rect, wasOpen, new GUIContent(title, tooltip), true, EditorStyles.foldoutHeader);
            GUI.changed = changed;
            if (open != wasOpen)
                if (open)
                    closed.Remove(title);
                else
                    closed.Add(title);
            return open;
        }

        #endregion

        #endregion
    }
}
