using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CatOnASkateboard.StudioIdentity;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Finds the exact clicked property across saved prefab components.</summary>
    internal static class ObjectMassEditIndex
    {
        #region Types

        /// <summary>Identifies one property on a specific prefab component.</summary>
        internal sealed class Row
        {
            internal readonly string AssetPath;
            internal readonly long OwnerId;
            internal readonly Component Owner;
            internal readonly uint Hash;
            internal readonly string Value;
            internal readonly string Search;
            internal readonly GUIContent Label;

            #region Methods

            /// <summary>Captures the stable owner, saved value and label used by the batch view.</summary>
            /// <param name="path">Containing prefab path.</param>
            /// <param name="id">Component's prefab-local file identity.</param>
            /// <param name="owner">Persistent component supplying the value.</param>
            /// <param name="hierarchy">Named route and component label.</param>
            /// <param name="property">Property read from the saved prefab.</param>
            internal Row(string path, long id, Component owner, string hierarchy, SerializedProperty property)
            {
                AssetPath = path;
                OwnerId = id;
                Owner = owner;
                Hash = property.contentHash;
                Value = ReadValue(property);
                Search = path + " " + hierarchy;
                Label = new GUIContent(hierarchy, path + "\n" + property.propertyPath + "\n" + Value);
            }

            #endregion
        }

        #endregion
        #region Methods
        #region Indexing

        /// <summary>Reads only components and paths compatible with the original context-menu field.</summary>
        /// <param name="target">Exact type, serialized path and schema selected by the user.</param>
        /// <returns>Compatible saved properties in prefab order.</returns>
        internal static List<Row> Scan(ObjectFieldTarget target)
        {
            List<Row> rows = new List<Row>();
            foreach (string path in ObjectBatchPrefabs.Paths())
            {
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path) is not GameObject root)
                    continue;
                // Use each component's file ID to keep repeated interactions independently selectable.
                foreach (Component owner in root.GetComponentsInChildren(target.Type, true))
                {
                    if (owner == null || owner.GetType() != target.Type || owner.GetComponentInParent<Canvas>(true) != null)
                        continue;
                    long id = ObjectWorkspaceTarget.FileId(owner);
                    if (id == 0)
                        continue;
                    using SerializedObject data = new SerializedObject(owner);
                    using SerializedProperty property = data.FindProperty(target.Path);
                    if (!target.Value.Accepts(property) || !property.editable && target.Path != "m_Enabled" || !ObjectMassEditVisibility.IsApplicable(property))
                        continue;
                    rows.Add(new Row(path, id, owner, Describe(root.transform, owner), property));
                }
            }
            return rows;
        }

        /// <summary>Names a destination consistently across property and interaction batches.</summary>
        /// <param name="root">Root of the saved prefab.</param>
        /// <param name="owner">Component representing the destination.</param>
        /// <returns>Prefab hierarchy and interaction name.</returns>
        internal static string Describe(Transform root, Component owner)
        {
            string branch = AnimationUtility.CalculateTransformPath(owner.transform, root);
            return root.name + (branch.Length == 0 ? string.Empty : "/" + branch)
                + (owner is ObjectInteraction interaction ? "  ·  " + interaction.InteractionName : string.Empty);
        }

        #endregion
        #region Labels and Values

        /// <summary>Returns the familiar Studio name for a component filter.</summary>
        /// <param name="type">Indexed component type.</param>
        /// <returns>Label shown in the component picker.</returns>
        internal static string Name(Type type)
        {
            return ObjectInteractionCatalog.Find(type).Name ?? ObjectNames.NicifyVariableName(type.Name);
        }

        /// <summary>Builds the property caption with its enclosing settings path.</summary>
        /// <param name="path">Exact Unity property path.</param>
        /// <returns>Caption used to tell equally named settings apart.</returns>
        internal static string DisplayPath(string path)
        {
            if (path == "m_Enabled")
                return "Enabled";
            return string.Join(" / ", path.Replace(".Array.data[", "[").Split('.').Select(ObjectNames.NicifyVariableName));
        }

        /// <summary>Formats the saved value for result rows and current-value searches.</summary>
        /// <param name="property">Saved field from the indexed component.</param>
        /// <returns>Searchable value including object names and array contents.</returns>
        private static string ReadValue(SerializedProperty property)
        {
            // Collection values include their entries so a flag or prefab can be found by name.
            if (property.isArray && property.propertyType != SerializedPropertyType.String)
            {
                if (property.arraySize == 0)
                    return "Empty";
                string[] entries = new string[property.arraySize];
                for (int index = 0; index < entries.Length; index++)
                    entries[index] = ReadValue(property.GetArrayElementAtIndex(index));
                return entries.Length + " · " + string.Join(", ", entries);
            }
            switch (property.propertyType)
            {
                case SerializedPropertyType.ObjectReference:
                    UnityEngine.Object reference = property.objectReferenceValue;
                    if (reference == null)
                        return property.objectReferenceEntityIdValue != default ? "Missing" : "None";
                    return reference is ObjectFlag flag ? flag.DisplayName : reference.name;
                case SerializedPropertyType.Enum:
                    int index = property.enumValueIndex;
                    string[] names = property.enumDisplayNames;
                    return index >= 0 && index < names.Length ? names[index] : property.intValue.ToString(CultureInfo.InvariantCulture);
                case SerializedPropertyType.LayerMask:
                    return LayerMaskText(property.intValue);
                case SerializedPropertyType.Generic:
                    return ReadChildren(property);
                case SerializedPropertyType.AnimationCurve:
                    return property.animationCurveValue.length + " keys";
                case SerializedPropertyType.Gradient:
                    return property.gradientValue.colorKeys.Length + " colors";
                default:
                    return Convert.ToString(property.boxedValue, CultureInfo.InvariantCulture) ?? "None";
            }
        }

        /// <summary>Formats visible children when an array entry stores a settings block.</summary>
        /// <param name="property">Structured array entry.</param>
        /// <returns>Text containing the visible setting values.</returns>
        private static string ReadChildren(SerializedProperty property)
        {
            List<string> values = new List<string>();
            using SerializedProperty child = property.Copy();
            using SerializedProperty end = property.GetEndProperty();
            // Stay inside this entry and let recursive formatting handle each direct child.
            if (child.NextVisible(true))
                do
                {
                    if (SerializedProperty.EqualContents(child, end) || child.depth <= property.depth)
                        break;
                    if (ObjectMassEditVisibility.IsVisible(child))
                        values.Add(child.displayName + " " + ReadValue(child));
                }
                while (child.NextVisible(false));
            return string.Join(", ", values);
        }

        /// <summary>Resolves the configured layer mask to labels used in Unity's layer picker.</summary>
        /// <param name="mask">Saved layer bits.</param>
        /// <returns>Layer names, or the empty-mask label.</returns>
        private static string LayerMaskText(int mask)
        {
            if (mask == 0)
                return "Nothing";
            if (mask == -1)
                return "Everything";
            // Layer masks retain the original Unity layer indices.
            List<string> layers = new List<string>();
            for (int index = 0; index < 32; index++)
                if ((mask & (1 << index)) != 0)
                {
                    string name = LayerMask.LayerToName(index);
                    layers.Add(name.Length > 0 ? name : index.ToString(CultureInfo.InvariantCulture));
                }
            return string.Join(", ", layers);
        }

        #endregion
        #endregion
    }
}
