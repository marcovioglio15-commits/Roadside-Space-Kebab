using System;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Draws foldouts for catalog settings and gives each heading its own field menu.</summary>
    internal static class OrderSections
    {
        #region Methods
        #region Drawing

        /// <summary>Draws the heading for a group of settings and opens it when search finds a field inside.</summary>
        /// <param name="owner">Order, variant or text style that holds the fields.</param>
        /// <param name="title">Heading shown in the tool.</param>
        /// <param name="tooltip">Hint shown over the heading.</param>
        /// <param name="fields">Field names included in the foldout and its menu.</param>
        /// <returns>True when the foldout is open.</returns>
        internal static bool Draw(SerializedProperty owner, string title, string tooltip, params string[] fields)
        {
            SerializedProperty state = owner.FindPropertyRelative(fields[0]);
            if (ObjectFieldFocus.ExpandSection(owner, fields))
                state.isExpanded = true;
            Rect rect = EditorGUILayout.GetControlRect(false, EditorGUIUtility.singleLineHeight + 4f);
            string key = StudioFieldColors.Key(state) + ".Section";
            // Right-clicking the heading opens the menu for the whole group.
            if (Event.current.type == EventType.ContextClick && rect.Contains(Event.current.mousePosition))
                StudioFieldGroup.Context(rect, Array.ConvertAll(fields, owner.FindPropertyRelative), key);
            bool changed = GUI.changed;
            StudioFoldoutGUI.Background(rect);
            using StudioFieldColors colors = new StudioFieldColors(rect, key);
            state.isExpanded = EditorGUI.Foldout(rect, state.isExpanded, new GUIContent(title, tooltip), true);
            GUI.changed = changed;
            return state.isExpanded;
        }

        #endregion
        #endregion
    }
}
