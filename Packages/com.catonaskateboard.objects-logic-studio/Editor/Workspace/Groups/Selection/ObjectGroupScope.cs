using System;
using System.Collections.Generic;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Uses the card's controls to find groups or show just the selected group.</summary>
    internal sealed class ObjectGroupScope : IDisposable
    {
        #region State

        private static ObjectGroupScope current;
        private readonly ObjectGroupScope previous;
        private readonly StudioIndentScope.Suspension indentation;
        private readonly List<ObjectGroupInfo> collected;
        private readonly ObjectGroupInfo focus;
        private readonly List<string> loose = new List<string>();
        private SerializedObject document;

        #endregion

        #region Properties

        /// <summary>True while a window is collecting or drawing a specific group.</summary>
        internal static bool Active => current != null;

        #endregion

        #region Methods

        #region Lifetime

        /// <summary>Starts collecting group definitions from a card's form.</summary>
        /// <param name="groups">List receiving each visible group.</param>
        internal ObjectGroupScope(List<ObjectGroupInfo> groups)
        {
            previous = current;
            current = this;
            collected = groups;
            indentation = new StudioIndentScope.Suspension(true);
        }

        /// <summary>Starts drawing only the selected group's fields.</summary>
        /// <param name="group">Selected group and field paths.</param>
        internal ObjectGroupScope(ObjectGroupInfo group)
        {
            previous = current;
            current = this;
            focus = group;
        }

        /// <summary>Finishes collecting any loose fields and restores the previous draw scope.</summary>
        public void Dispose()
        {
            if (collected != null && loose.Count > 0 && document != null)
                CollectLoose();
            current = previous;
            indentation.Dispose();
        }

        /// <summary>Puts remaining fields under General settings for their card type.</summary>
        private void CollectLoose()
        {
            Dictionary<string, List<string>> groups = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            foreach (string path in loose)
            {
                // Skip fields already covered by a named group.
                if (collected.Exists(group => group.Contains(path)))
                    continue;
                string[] segments = path.Split('.', 3);
                string root = segments[0] switch
                {
                    "Draft" => "Draft",
                    "Binding" => "Binding",
                    "Single" => "Single.Draft",
                    "Extended" => "Extended.Draft",
                    _ => null
                };
                if (root == null || !path.StartsWith(root + ".", StringComparison.Ordinal))
                    continue;
                if (!groups.TryGetValue(root, out List<string> fields))
                {
                    fields = new List<string>();
                    groups.Add(root, fields);
                }
                fields.Add(path.Substring(root.Length + 1));
            }
            foreach (KeyValuePair<string, List<string>> group in groups)
                collected.Add(new ObjectGroupInfo(document.FindProperty(group.Key), "General settings",
                    "General settings", "Other settings for this interaction.", group.Value.ToArray()));
        }

        #endregion

        #region Controls

        /// <summary>Records the section for discovery, or draws it when it belongs to the selected group.</summary>
        /// <param name="parent">Serialized block represented by the section.</param>
        /// <param name="title">Name used to identify the section.</param>
        /// <param name="tooltip">Short section description.</param>
        /// <param name="fields">Fields included in the section.</param>
        /// <returns>True only when this section contains the focused group.</returns>
        internal static bool Section(SerializedProperty parent, string title, string tooltip, string[] fields)
        {
            if (parent == null)
                return false;
            if (current.focus != null)
            {
                if (current.focus.Segments is { Length: > 0 } segments)
                {
                    foreach (ObjectGroupInfo segment in segments)
                        if (Matches(segment, parent, title, fields))
                            return parent.serializedObject.targetObject is not ObjectWorkspace workspace
                                || ObjectWorkspaceGUI.Foldout(workspace, ObjectFieldFocus.SectionKey(parent.propertyPath, title), title, ObjectFieldText.Short(tooltip));
                    return false;
                }
                return Matches(current.focus, parent, title, fields);
            }
            ObjectGroupLayout.Collect(current.collected, parent, title, tooltip, fields);
            return false;
        }

        /// <summary>Checks if a section or a nested field belongs to the selected group.</summary>
        /// <param name="group">Group or section being edited.</param>
        /// <param name="parent">Current control block.</param>
        /// <param name="title">Current section identifier.</param>
        /// <param name="fields">Fields declared by the current dropdown.</param>
        /// <returns>True when this block belongs to the section.</returns>
        private static bool Matches(ObjectGroupInfo group, SerializedProperty parent, string title, string[] fields)
        {
            if (group.Parent == parent.propertyPath)
                return group.Section == title;
            // Loose fields have no section. Nested sections must contain a group field.
            if (group.Section == "General settings" || !parent.propertyPath.StartsWith(group.Parent + ".", StringComparison.Ordinal))
                return false;
            if (group.Contains(parent.propertyPath))
                return true;
            foreach (string field in fields)
                if (group.Contains(parent.propertyPath + "." + field))
                    return true;
            if (fields.Length == 0)
                foreach (string path in group.Paths)
                    if (path.StartsWith(parent.propertyPath + ".", StringComparison.Ordinal))
                        return true;
            return false;
        }

        /// <summary>Records fields during discovery and checks whether to show them during editing.</summary>
        /// <param name="property">Field about to be drawn.</param>
        /// <returns>True outside a scope or for a field included in the focused group.</returns>
        internal static bool Allows(SerializedProperty property)
        {
            if (current?.collected != null && property != null)
            {
                current.document = property.serializedObject;
                if (!current.loose.Contains(property.propertyPath))
                    current.loose.Add(property.propertyPath);
            }
            return current == null || current.focus != null && property != null && current.focus.Contains(property.propertyPath);
        }

        #endregion

        #endregion
    }
}
