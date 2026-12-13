using System;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Describes a settings group and the fields its window can edit or save.</summary>
    [Serializable]
    internal sealed class ObjectGroupInfo
    {
        #region Fields

        [Header("Group")]
        [Tooltip("Name shown for the group in the tool.")]
        public string Title;
        [Tooltip("Hint shown over the group name.")]
        public string Tooltip;
        [Tooltip("Draft property that contains the group.")]
        public string Parent;
        [Tooltip("Name of the foldout that draws this group.")]
        public string Section;
        [Tooltip("Paths copied when this group is applied or exported.")]
        public string[] Paths;
        [Tooltip("Card type that owns these fields.")]
        public string TypeName;
        [Tooltip("Sections shown together when this group opens.")]
        [SerializeReference]
        public ObjectGroupInfo[] Segments = Array.Empty<ObjectGroupInfo>();

        #endregion

        #region Properties

        /// <summary>Key used by saved presets and settings search to find the group.</summary>
        internal string Key => TypeName + "|" + Parent + "|" + Section + "|" + Title;

        #endregion

        #region Methods

        #region Definition

        /// <summary>Combines multiple settings sections into a single group.</summary>
        /// <param name="title">Visible theme.</param>
        /// <param name="segments">Sections sharing one preset and edit window.</param>
        internal ObjectGroupInfo(string title, ObjectGroupInfo[] segments)
        {
            Title = title;
            Tooltip = "Edit " + title.ToLowerInvariant() + " settings.";
            Parent = string.Empty;
            Section = "Settings";
            TypeName = segments[0].TypeName;
            Segments = segments;
            System.Collections.Generic.List<string> paths = new System.Collections.Generic.List<string>();
            foreach (ObjectGroupInfo segment in segments)
                foreach (string path in segment.Paths)
                    if (!paths.Contains(path))
                        paths.Add(path);
            // A whole settings block already covers its child paths.
            paths.RemoveAll(path => paths.Exists(other => path != other && path.StartsWith(other + ".", StringComparison.Ordinal)));
            Paths = paths.ToArray();
        }

        /// <summary>Records the field paths represented by one foldout.</summary>
        /// <param name="parent">Serialized settings block.</param>
        /// <param name="section">Existing control section that draws these fields.</param>
        /// <param name="title">Short group label.</param>
        /// <param name="tooltip">Brief explanation of the group.</param>
        /// <param name="fields">Relative child paths, or empty for the whole block.</param>
        internal ObjectGroupInfo(SerializedProperty parent, string section, string title, string tooltip, params string[] fields)
        {
            Parent = parent.propertyPath;
            Section = section;
            Title = title;
            Tooltip = tooltip;
            Paths = fields.Length == 0 ? new[] { Parent } : Array.ConvertAll(fields, field => Parent + "." + field);
        }

        /// <summary>Checks if a field belongs to this group, including nested array contents.</summary>
        /// <param name="path">Serialized field path.</param>
        /// <returns>True for a selected field or one of its children.</returns>
        internal bool Contains(string path)
        {
            foreach (string selected in Paths)
                if (path == selected || path.StartsWith(selected + ".", StringComparison.Ordinal))
                    return true;
            return false;
        }

        #endregion

        #endregion
    }
}
