using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.StudioColors.Editor
{
    /// <summary>Keeps desktop selection consistent across filtered tool result lists.</summary>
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

        /// <summary>Checks whether a result is included in the pending operation.</summary>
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

        /// <summary>Includes all available results without changing the last clicked row.</summary>
        /// <param name="results">Keys in the current filter.</param>
        public void Include(IEnumerable<T> results)
        {
            keys.UnionWith(results);
        }

        /// <summary>Restricts the operation to matching results after a filter change.</summary>
        /// <param name="results">Keys in the current filter.</param>
        public void Retain(IEnumerable<T> results)
        {
            keys.IntersectWith(results);
        }

        /// <summary>Draws a selectable result row and reserves its leading space for the checkbox.</summary>
        /// <param name="row">Result row in the current GUI scope.</param>
        /// <param name="key">Stable result identity.</param>
        /// <param name="visible">Keys in display order.</param>
        /// <param name="button">Optional independent control excluded from row selection.</param>
        /// <returns>Content area beside the selection checkbox.</returns>
        public Rect DrawRow(Rect row, T key, List<T> visible, Rect button = default)
        {
            Rect check = new Rect(row.x, row.y, 18f, row.height);
            Event input = Event.current;
            // Handle clicks once so a checkbox never toggles twice during range selection.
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

        /// <summary>Selects a row, toggles it from a checkbox or modifier, or extends to a visible range.</summary>
        /// <param name="key">Clicked result.</param>
        /// <param name="visible">Keys in display order.</param>
        /// <param name="input">Mouse event carrying selection modifiers.</param>
        /// <param name="toggle">Whether the click landed on the checkbox.</param>
        private void Click(T key, List<T> visible, Event input, bool toggle)
        {
            // Shift ranges start at the last individually clicked row and follow current display order.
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
