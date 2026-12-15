using System;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Finds and highlights the field or heading selected in settings search.</summary>
    internal sealed class ObjectFieldFocus
    {
        #region Types

        /// <summary>Tracks the target field while one editor draws its controls.</summary>
        internal readonly struct Scope : IDisposable
        {
            private readonly ObjectFieldFocus previous;

            #region Methods

            /// <summary>Starts tracking the current editor's focus target.</summary>
            /// <param name="owner">Editor focus state.</param>
            internal Scope(ObjectFieldFocus owner)
            {
                previous = current;
                current = owner;
                owner.Found = false;
            }

            /// <summary>Restores an enclosing editor's focus tracking.</summary>
            public void Dispose()
            {
                current = previous;
            }

            #endregion
        }

        /// <summary>Captures the focused field's position after its control is drawn.</summary>
        internal readonly struct Marker : IDisposable
        {
            private readonly ObjectFieldFocus owner;

            #region Methods

            /// <summary>Names the matching control so the editor can focus it.</summary>
            /// <param name="property">Control about to be drawn.</param>
            internal Marker(SerializedProperty property)
            {
                owner = current != null && property != null && current.path == property.propertyPath ? current : null;
                if (owner != null)
                    GUI.SetNextControlName("ObjectSetting." + owner.path);
            }

            /// <summary>Saves and highlights the matching control on repaint.</summary>
            public void Dispose()
            {
                if (owner == null || Event.current.type != EventType.Repaint)
                    return;
                owner.Highlight(GUILayoutUtility.GetLastRect());
            }

            #endregion
        }

        #endregion

        #region State

        private static ObjectFieldFocus current;
        private string path = string.Empty;
        internal bool Found;
        internal Rect Rect;
        internal bool RevealSections;

        #endregion

        #region Methods

        #region Navigation

        /// <summary>Builds the key used by both the search result and its section heading.</summary>
        /// <param name="parent">Serialized section owner.</param>
        /// <param name="section">Drawer section name.</param>
        /// <returns>Focus key for the heading.</returns>
        internal static string SectionKey(string parent, string section)
        {
            return "Group." + parent + "." + section;
        }

        /// <summary>Highlights the heading of a selected settings section.</summary>
        /// <param name="key">Section identity shared with its tree branch.</param>
        /// <param name="rect">Drawn foldout position.</param>
        internal static void Heading(string key, Rect rect)
        {
            if (current != null && current.path == key && Event.current.type == EventType.Repaint)
                current.Highlight(rect);
        }

        /// <summary>Draws the navigation accent on a field, section or selection caption.</summary>
        /// <param name="rect">Selected row rectangle.</param>
        internal static void Accent(Rect rect)
        {
            if (Event.current.type == EventType.Repaint)
                EditorGUI.DrawRect(new Rect(rect.x - 3f, rect.y, 2f, rect.height), new Color(0.3f, 0.65f, 0.95f));
        }

        /// <summary>Saves the highlighted rectangle so the window can scroll to it.</summary>
        /// <param name="rect">Selected field or heading rectangle.</param>
        private void Highlight(Rect rect)
        {
            Rect = rect;
            Found = true;
            Accent(rect);
        }

        /// <summary>Opens the parent fields needed to show a nested result.</summary>
        /// <param name="data">Group document.</param>
        /// <param name="setting">Exact selected field.</param>
        internal void Configure(SerializedObject data, string setting)
        {
            path = setting ?? string.Empty;
            string parent = path;
            while (!string.IsNullOrEmpty(parent))
            {
                using SerializedProperty property = data.FindProperty(parent);
                if (property != null)
                    property.isExpanded = true;
                int separator = parent.LastIndexOf('.');
                parent = separator > 0 ? parent.Substring(0, separator) : string.Empty;
            }
        }

        /// <summary>Draws numeric fields and tracks the selected field as it appears.</summary>
        /// <param name="property">Serialized setting.</param>
        /// <param name="label">Visible caption and tooltip.</param>
        /// <returns>True when the field was drawn.</returns>
        internal static bool Draw(SerializedProperty property, GUIContent label)
        {
            using Marker marker = new Marker(property);
            if (ObjectNumericFields.Draw(property, label))
                return true;
            if (current == null || current.path != property.propertyPath)
                return false;
            using StudioFieldRenderScope normal = new StudioFieldRenderScope(null);
            StudioFieldGUI.PropertyField(property, label, true);
            return true;
        }

        /// <summary>Checks whether a foldout should open to reveal the selected result.</summary>
        /// <param name="owner">Serialized settings block.</param>
        /// <param name="fields">Relative fields controlled by the heading.</param>
        /// <returns>True only during navigation to a field in this section.</returns>
        internal static bool ExpandSection(SerializedProperty owner, string[] fields)
        {
            if (current == null || !current.RevealSections)
                return false;
            foreach (string field in fields)
            {
                string candidate = owner.propertyPath + "." + field;
                if (current.path == candidate || current.path.StartsWith(candidate + ".", StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        #endregion

        #endregion
    }
}
