using System;
using System.Collections.Generic;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Reuses the existing conditional controls for group discovery and focused editing.</summary>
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

        internal static bool Active => current != null;

        #endregion

        #region Methods

        #region Lifetime

        /// <summary>Collects the available groups without drawing their controls.</summary>
        /// <param name="groups">List receiving each visible group.</param>
        internal ObjectGroupScope(List<ObjectGroupInfo> groups)
        {
            previous = current;
            current = this;
            collected = groups;
            indentation = new StudioIndentScope.Suspension(true);
        }

        /// <summary>Opens just one group's controls while keeping their normal dependencies.</summary>
        /// <param name="group">Selected group and field paths.</param>
        internal ObjectGroupScope(ObjectGroupInfo group)
        {
            previous = current;
            current = this;
            focus = group;
        }

        /// <summary>Restores an outer discovery or editing scope.</summary>
        public void Dispose()
        {
            if (collected != null && loose.Count > 0 && document != null)
                CollectLoose();
            current = previous;
            indentation.Dispose();
        }

        /// <summary>Registers ungrouped fields once, under their own draft roots.</summary>
        private void CollectLoose()
        {
            Dictionary<string, List<string>> groups = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            foreach (string path in loose)
            {
                // Some custom drawers register a field even when a section already owns it.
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

        /// <summary>Registers groups during discovery or selects the matching control section during editing.</summary>
        /// <param name="parent">Serialized block represented by the section.</param>
        /// <param name="title">Existing section identifier.</param>
        /// <param name="tooltip">Short section description.</param>
        /// <param name="fields">Fields included in the section.</param>
        /// <returns>True only when this section contains the focused group.</returns>
        internal static bool Section(SerializedProperty parent, string title, string tooltip, string[] fields)
        {
            if (parent == null)
                return false;
            if (current.focus != null)
            {
                if (current.focus.Segments is { Length: > 0 })
                    foreach (ObjectGroupInfo segment in current.focus.Segments)
                        if (Matches(segment, parent, title, fields))
                            return parent.serializedObject.targetObject is not ObjectWorkspace workspace
                                || ObjectWorkspaceGUI.Foldout(workspace, ObjectFieldFocus.SectionKey(parent.propertyPath, title), title, ObjectFieldText.Short(tooltip));
                if (current.focus.Segments is { Length: > 0 })
                    return false;
                return Matches(current.focus, parent, title, fields);
            }
            ObjectGroupLayout.Collect(current.collected, parent, title, tooltip, fields);
            return false;
        }

        /// <summary>Includes a section or its nested controls when editing a combined thematic group.</summary>
        /// <param name="group">One constituent section.</param>
        /// <param name="parent">Current control block.</param>
        /// <param name="title">Current section identifier.</param>
        /// <param name="fields">Fields declared by the current dropdown.</param>
        /// <returns>True when this block belongs to the section.</returns>
        private static bool Matches(ObjectGroupInfo group, SerializedProperty parent, string title, string[] fields)
        {
            if (group.Parent == parent.propertyPath)
                return group.Section == title;
            // Loose controls have no dropdown. For nested controls check the exact field set.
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

        /// <summary>Hides fields outside the selected subgroup while retaining existing mode checks.</summary>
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
