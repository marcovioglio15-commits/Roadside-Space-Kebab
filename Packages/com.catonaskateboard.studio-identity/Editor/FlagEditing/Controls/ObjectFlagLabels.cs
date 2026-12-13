using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.StudioIdentity.Editor
{
    /// <summary>Builds location labels for fields shown in the flag scan.</summary>
    internal static class ObjectFlagLabels
    {
        #region Methods
        #region Paths

        /// <summary>Builds the scan label for the asset, object, and component that own the field.</summary>
        /// <param name="owner">Object or component being scanned.</param>
        /// <param name="assetPath">Asset or scene path.</param>
        /// <returns>The owner part of the field location.</returns>
        internal static string Root(UnityEngine.Object owner, string assetPath)
        {
            // Include the folder and subasset name to distinguish assets with the same name.
            string root = System.IO.Path.GetFileNameWithoutExtension(assetPath) + " [" + System.IO.Path.GetDirectoryName(assetPath)?.Replace('\\', '/') + "]";
            if (owner is not Component && owner.name != System.IO.Path.GetFileNameWithoutExtension(assetPath))
                root += "/" + owner.name.Replace('/', '∕');
            string type = owner.GetType().Name;
            string studio = owner.GetType().Namespace?.Contains("ObjectsLogicStudio", StringComparison.Ordinal) ?? false
                ? "Object Logic Studio" : owner.GetType().Namespace?.Contains("PlayerStudio", StringComparison.Ordinal) ?? false
                    ? "Player Studio" : "Identity";
            if (owner is Component component)
            {
                string branch = Hierarchy(component.transform, assetPath.EndsWith(".unity", StringComparison.OrdinalIgnoreCase));
                if (branch.Length > 0)
                    root += "/" + branch;
                Component[] siblings = component.GetComponents(component.GetType());
                type = type.StartsWith("Object", StringComparison.Ordinal) && type != "ObjectIdentity" ? type.Substring(6) + "Interaction" : type;
                type = ObjectNames.NicifyVariableName(type) + (siblings.Length > 1 ? " #" + (Array.IndexOf(siblings, component) + 1) : string.Empty);
            }
            else
                type = ObjectNames.NicifyVariableName(type);
            return root + "/" + studio + "/" + type;
        }

        /// <summary>Names a hierarchy branch and adds the sibling index when names repeat.</summary>
        /// <param name="target">Transform that contains the scanned component.</param>
        /// <param name="includeRoot">Include the scene root in the label when true.</param>
        /// <returns>The branch label from root to target.</returns>
        private static string Hierarchy(Transform target, bool includeRoot)
        {
            List<string> labels = new List<string>();
            for (Transform current = target; current != null && (includeRoot || current.parent != null); current = current.parent)
            {
                // Count duplicate names at this level before deciding whether to show the index.
                int matches = 0;
                if (current.parent != null)
                {
                    foreach (Transform sibling in current.parent)
                        if (sibling.name == current.name)
                            matches++;
                }
                else
                    foreach (GameObject sibling in current.gameObject.scene.GetRootGameObjects())
                        if (sibling.name == current.name)
                            matches++;
                labels.Add(current.name.Replace('/', '∕') + (matches > 1 ? " [" + current.GetSiblingIndex() + "]" : string.Empty));
            }
            labels.Reverse();
            return string.Join("/", labels);
        }

        /// <summary>Labels nested fields with order, variant, or preset names when available.</summary>
        /// <param name="property">Field whose full navigation path is required.</param>
        /// <param name="portable">Whether the last segment uses a name stored in the preset.</param>
        /// <returns>The field labels joined into a path for the scan.</returns>
        internal static string Path(SerializedProperty property, bool portable = false)
        {
            List<string> labels = new List<string>();
            string prefix = string.Empty;
            bool portableContext = false;
            foreach (string segment in property.propertyPath.Split('.'))
            {
                // Keep the actual serialized path for lookup, even when a label skips a segment.
                prefix = prefix.Length == 0 ? segment : prefix + "." + segment;
                if (segment == "Array")
                    continue;
                SerializedProperty current = property.serializedObject.FindProperty(prefix);
                if (segment.StartsWith("data[", StringComparison.Ordinal))
                {
                    if (ObjectFlagProject.IsPortableValue(current))
                    {
                        portableContext = true;
                        if (current.FindPropertyRelative("Name").stringValue is "settings" or "Settings")
                            continue;
                    }
                    labels.Add(Element(current, segment));
                    continue;
                }
                if (segment is "settings" or "Settings" or "Children" or "Values" or "Fields" or "Components")
                    continue;
                if (portableContext && segment is "Link" or "Asset"
                    || segment == "Configuration" && property.serializedObject.targetObject.GetType().Name == "ObjectInteractionPreset")
                    continue;
                labels.Add(segment switch
                {
                    "Catalog" => "Orders Catalog",
                    "Variants" => "Variant Ingredients",
                    _ => current != null ? current.displayName : ObjectNames.NicifyVariableName(segment)
                });
            }
            // Show the preset's field name in place of its storage field.
            if (portable && labels.Count > 0)
            {
                string name = property.FindPropertyRelative("Name").stringValue;
                if (!name.StartsWith("data[", StringComparison.Ordinal))
                    labels[labels.Count - 1] = ObjectNames.NicifyVariableName(name);
            }
            return string.Join("/", labels);
        }

        /// <summary>Names an array element using its reference, label, or component type.</summary>
        /// <param name="property">Array element being named.</param>
        /// <param name="fallback">Array path segment containing the index.</param>
        /// <returns>The display name and index, or the index when no name is available.</returns>
        private static string Element(SerializedProperty property, string fallback)
        {
            if (property == null)
                return fallback;
            if (property.propertyType == SerializedPropertyType.ObjectReference && property.objectReferenceValue != null)
                return property.objectReferenceValue.name.Replace('/', '∕') + " [" + fallback.Substring(5).TrimEnd(']') + "]";
            foreach (string field in new[] { "Name", "DisplayName", "Label", "TypeName" })
            {
                SerializedProperty name = property.FindPropertyRelative(field);
                if (name == null || name.propertyType != SerializedPropertyType.String || name.stringValue.Length == 0
                    || name.stringValue.StartsWith("data[", StringComparison.Ordinal))
                    continue;
                string label = name.stringValue;
                if (field == "Name" && ObjectFlagProject.IsPortableValue(property))
                    label = ObjectNames.NicifyVariableName(label);
                if (field == "TypeName")
                {
                    label = label.Split(',')[0];
                    label = ObjectNames.NicifyVariableName(label.Substring(label.LastIndexOf('.') + 1));
                }
                return label.Replace('/', '∕') + " [" + fallback.Substring(5).TrimEnd(']') + "]";
            }
            // Preset collections can store an element's name in a child value.
            SerializedProperty children = property.FindPropertyRelative("Children");
            if (children != null && children.isArray)
                for (int index = 0; index < children.arraySize; index++)
                {
                    SerializedProperty child = children.GetArrayElementAtIndex(index);
                    if (ObjectFlagProject.IsPortableValue(child) && child.FindPropertyRelative("Name").stringValue == "Name"
                        && child.FindPropertyRelative("Text")?.propertyType == SerializedPropertyType.String)
                        return child.FindPropertyRelative("Text").stringValue.Replace('/', '∕') + " [" + fallback.Substring(5).TrimEnd(']') + "]";
                }
            return "Element " + fallback.Substring(5).TrimEnd(']');
        }

        #endregion
        #endregion
    }
}
