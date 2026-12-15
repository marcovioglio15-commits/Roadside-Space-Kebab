using System;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Draws shared workspace foldouts and scrollable selection rows.</summary>
    internal static class ObjectWorkspaceGUI
    {
        #region Types

        /// <summary>Opens a scroll view and finds the rows the window needs to draw.</summary>
        internal readonly struct RowsScope : IDisposable
        {
            internal readonly int First;
            internal readonly int End;
            private readonly float height;
            private readonly float width;

            #region Methods

            /// <summary>Reserves the list area and calculates the visible row indices.</summary>
            /// <param name="count">Number of filtered results.</param>
            /// <param name="scroll">Saved scroll position updated by the view.</param>
            internal RowsScope(int count, ref Vector2 scroll)
            {
                height = EditorGUIUtility.singleLineHeight + 4f;
                Rect area = GUILayoutUtility.GetRect(0f, 10000f, 100f, 10000f, GUILayout.ExpandHeight(true));
                width = Mathf.Max(0f, area.width - 16f);
                scroll = GUI.BeginScrollView(area, scroll, new Rect(0f, 0f, width, count * height));
                First = Mathf.Max(0, Mathf.FloorToInt(scroll.y / height));
                End = Mathf.Min(count, Mathf.CeilToInt((scroll.y + area.height) / height));
            }

            /// <summary>Gets the bounds of a row in the scroll view.</summary>
            /// <param name="index">Index in the complete filtered list.</param>
            /// <returns>Row rectangle in scroll coordinates.</returns>
            internal Rect Row(int index)
            {
                return new Rect(0f, index * height, width, height);
            }

            /// <summary>Closes the list scroll view.</summary>
            public void Dispose()
            {
                GUI.EndScrollView();
            }

            #endregion
        }

        #endregion
        #region Methods

        #region Controls

        /// <summary>Draws a panel foldout and saves the open state as a view preference.</summary>
        /// <param name="state">Workspace retaining foldout preferences.</param>
        /// <param name="key">ID of the panel or list group.</param>
        /// <param name="title">Visible heading.</param>
        /// <param name="tooltip">Short explanation.</param>
        /// <returns>True when the panel is expanded.</returns>
        internal static bool Foldout(ObjectWorkspace state, string key, string title, string tooltip)
        {
            bool previous = !state.Navigation.Collapsed.Contains(key);
            bool changed = GUI.changed;
            Rect rect = EditorGUILayout.GetControlRect(false, EditorGUIUtility.singleLineHeight + 4f);
            StudioFoldoutGUI.Background(rect, key.StartsWith("View.", System.StringComparison.Ordinal));
            bool open = EditorGUI.Foldout(rect, previous, new GUIContent(title, tooltip), true, EditorStyles.foldoutHeader);
            ObjectFieldFocus.Heading(key, rect);
            GUI.changed = changed;
            if (open != previous)
            {
                if (open)
                    state.Navigation.Collapsed.Remove(key);
                else
                    state.Navigation.Collapsed.Add(key);
                state.Persist();
            }
            return open;
        }

        /// <summary>Draws a clickable row and highlights it when selected.</summary>
        /// <param name="label">Row label.</param>
        /// <param name="selected">Whether this row is selected.</param>
        /// <param name="tooltip">Optional explanation.</param>
        /// <returns>True when the user clicks the row.</returns>
        internal static bool Row(string label, bool selected, string tooltip = null)
        {
            Rect rect = EditorGUILayout.GetControlRect(false, EditorGUIUtility.singleLineHeight + 3f);
            if (selected)
                EditorGUI.DrawRect(rect, EditorGUIUtility.isProSkin ? new Color(0.22f, 0.36f, 0.49f) : new Color(0.61f, 0.76f, 0.91f));
            return GUI.Button(rect, new GUIContent(label, tooltip ?? label), EditorStyles.label);
        }

        #endregion

        #endregion
    }
}
