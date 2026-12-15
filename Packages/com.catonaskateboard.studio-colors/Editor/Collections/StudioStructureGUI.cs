using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.StudioColors.Editor
{
    /// <summary>Draws nested fields using tool-specific controls when a drawer is registered.</summary>
    public static class StudioStructureGUI
    {
        #region State

        private static readonly Dictionary<Type, Action<SerializedProperty>> drawers = new Dictionary<Type, Action<SerializedProperty>>();

        #endregion

        #region Methods
        #region Controls

        /// <summary>Registers the controls to use whenever a field has this settings type.</summary>
        /// <typeparam name="T">Serialized configuration type.</typeparam>
        /// <param name="draw">Existing conditional controls for this type.</param>
        public static void Register<T>(Action<SerializedProperty> draw)
        {
            drawers[typeof(T)] = draw;
        }

        /// <summary>Uses the registered drawer or shows the structure's children in a foldout.</summary>
        /// <param name="property">Structured field whose children will be displayed.</param>
        /// <param name="label">Foldout caption and tooltip.</param>
        /// <returns>Whether this structure is expanded.</returns>
        public static bool Draw(SerializedProperty property, GUIContent label)
        {
            Type type = StudioPropertySchema.Resolve(property);
            if (type != null && drawers.TryGetValue(type, out Action<SerializedProperty> draw))
            {
                draw(property);
                return property.isExpanded;
            }
            property.isExpanded = StudioArrayGUI.Foldout(property, label);
            if (!property.isExpanded)
                return false;
            using StudioFieldLayout.SectionScope indent = new StudioFieldLayout.SectionScope(1);
            using SerializedProperty child = property.Copy();
            // Stop at the end of this structure so sibling fields stay in their own section.
            using SerializedProperty end = property.GetEndProperty();
            if (child.NextVisible(true))
                do
                {
                    if (child.depth <= property.depth || SerializedProperty.EqualContents(child, end))
                        break;
                    StudioFieldGUI.PropertyField(child, new GUIContent(child.displayName, child.tooltip), true);
                }
                while (child.NextVisible(false));
            return true;
        }

        #endregion
        #endregion
    }
}
