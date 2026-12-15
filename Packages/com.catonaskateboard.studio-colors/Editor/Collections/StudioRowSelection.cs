using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.StudioColors.Editor
{
    /// <summary>Tracks selected rows in a filtered tool list and handles click, toggle and range selection.</summary>
    /// <typeparam name="T">Stable key identifying each selectable result.</typeparam>
    public sealed class StudioRowSelection<T>
    {
        #region State

        private readonly HashSet<T> keys = new HashSet<T>();
        private T anchor;
        private bool hasAnchor;

        #endregion
        #region Properties

        public int Count => keys.Count;

        #endregion
        #region Methods
        #region Selection

        /// <summary>Checks if a result is included in the pending operation.</summary>
        /// <param name="key">Result key.</param>
        /// <returns>True when the result is selected.</returns>
        public bool Contains(T key)
        {
            return keys.Contains(key);
        }

        /// <summary>Clears the selection and its Shift anchor.</summary>
        public void Clear()
        {
            keys.Clear();
            hasAnchor = false;
        }

        /// <summary>Adds all matching results to the current selection and keeps the Shift anchor.</summary>
        /// <param name="results">Keys in the current filter.</param>
        public void Include(IEnumerable<T> results)
        {
            keys.UnionWith(results);
        }

        /// <summary>Removes selections that fall outside the current filter.</summary>
        /// <param name="results">Keys in the current filter.</param>
        public void Retain(IEnumerable<T> results)
        {
            keys.IntersectWith(results);
        }

        /// <summary>Draws the selection highlight and checkbox and handles clicks on the row.</summary>
        /// <param name="row">Result row in the current GUI scope.</param>
        /// <param name="key">Stable result identity.</param>
        /// <param name="visible">Keys in display order.</param>
        /// <param name="button">Optional area reserved for a different control.</param>
        /// <returns>Content area beside the selection checkbox.</returns>
        public Rect DrawRow(Rect row, T key, List<T> visible, Rect button = default)
        {
            Rect check = new Rect(row.x, row.y, 18f, row.height);
            Event input = Event.current;
            // Use one click path for the row and its checkbox so a press only changes selection once.
            if (GUI.enabled && input.type == EventType.MouseDown && input.button == 0
                && row.Contains(input.mousePosition) && !button.Contains(input.mousePosition))
            {
                Click(key, visible, input, check.Contains(input.mousePosition));
                input.Use();
                EditorWindow.focusedWindow?.Repaint();
            }
            if (input.type == EventType.Repaint)
            {
                bool selected = Contains(key);
                if (selected)
                    EditorGUI.DrawRect(row, new Color(0.2f, 0.45f, 0.7f, 0.25f));
                EditorStyles.toggle.Draw(check, GUIContent.none, check.Contains(input.mousePosition), false, selected, false);
            }
            return new Rect(check.xMax, row.y, Mathf.Max(0f, row.width - check.width), row.height);
        }

        /// <summary>Updates selection from a click and its modifiers.</summary>
        /// <param name="key">Clicked result.</param>
        /// <param name="visible">Keys in display order.</param>
        /// <param name="input">Mouse event carrying selection modifiers.</param>
        /// <param name="toggle">Whether the click landed on the checkbox.</param>
        private void Click(T key, List<T> visible, Event input, bool toggle)
        {
            // Shift selects a range from the last individually clicked row in the current display order.
            bool additive = input.control || input.command;
            if (input.shift && hasAnchor)
            {
                int first = visible.IndexOf(anchor);
                int last = visible.IndexOf(key);
                if (first >= 0 && last >= 0)
                {
                    if (!additive)
                        keys.Clear();
                    for (int index = Math.Min(first, last); index <= Math.Max(first, last); index++)
                        keys.Add(visible[index]);
                    return;
                }
            }
            // Ctrl, Command and direct checkbox clicks preserve other selected rows.
            if (!additive && !toggle)
                keys.Clear();
            if (!keys.Remove(key))
                keys.Add(key);
            anchor = key;
            hasAnchor = true;
        }

        #endregion
        #endregion
    }
}
