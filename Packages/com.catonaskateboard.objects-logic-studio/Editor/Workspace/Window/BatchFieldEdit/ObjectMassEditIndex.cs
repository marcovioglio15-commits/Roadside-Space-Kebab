using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CatOnASkateboard.StudioIdentity;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Finds saved prefab components with a field compatible with the selected setting.</summary>
    internal static class ObjectMassEditIndex
    {
        #region Types

        /// <summary>Stores a matching component and the value found in the scan.</summary>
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

            /// <summary>Stores a result row for display and later conflict checks.</summary>
            /// <param name="path">Containing prefab path.</param>
            /// <param name="id">Component file ID in the prefab.</param>
            /// <param name="owner">Saved component.</param>
            /// <param name="hierarchy">Object path and interaction name.</param>
            /// <param name="property">Field read from the prefab.</param>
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

        /// <summary>Scans supported prefabs for an editable field of the same type and path.</summary>
        /// <param name="target">Component type, field path and value shape.</param>
        /// <returns>Matching fields in prefab order.</returns>
        internal static List<Row> Scan(ObjectFieldTarget target)
        {
            List<Row> rows = new List<Row>();
            foreach (string path in ObjectBatchPrefabs.Paths())
            {
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path) is not GameObject root)
                    continue;
                // Keep duplicate interaction types separate by component file ID.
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

        /// <summary>Names a batch destination by its prefab path in the hierarchy and interaction.</summary>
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

        /// <summary>Looks up the component label used in the Studio catalog.</summary>
        /// <param name="type">Indexed component type.</param>
        /// <returns>Label shown in the component picker.</returns>
        internal static string Name(Type type)
        {
            return ObjectInteractionCatalog.Find(type).Name ?? ObjectNames.NicifyVariableName(type.Name);
        }

        /// <summary>Formats the settings path so the batch title identifies the field and its group.</summary>
        /// <param name="path">Exact Unity property path.</param>
        /// <returns>Caption used to tell equally named settings apart.</returns>
        internal static string DisplayPath(string path)
        {
            if (path == "m_Enabled")
                return "Enabled";
            return string.Join(" / ", path.Replace(".Array.data[", "[").Split('.').Select(ObjectNames.NicifyVariableName));
        }

        /// <summary>Formats the saved value for display and search.</summary>
        /// <param name="property">Saved field from the indexed component.</param>
        /// <returns>Searchable value including object names and array contents.</returns>
        private static string ReadValue(SerializedProperty property)
        {
            // Include array entries so search can find flags and prefabs by name.
            if (property.isArray && property.propertyType != SerializedPropertyType.String)
            {
                if (property.arraySize == 0)
                    return "Empty";
                string[] entries = new string[property.arraySize];
                for (int index = 0; index < entries.Length; index++)
                {
                    using SerializedProperty entry = property.GetArrayElementAtIndex(index);
                    entries[index] = ReadValue(entry);
                }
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

        /// <summary>Lists the active fields inside an array entry.</summary>
        /// <param name="property">Structured array entry.</param>
        /// <returns>Text containing the visible setting values.</returns>
        private static string ReadChildren(SerializedProperty property)
        {
            List<string> values = new List<string>();
            using SerializedProperty child = property.Copy();
            using SerializedProperty end = property.GetEndProperty();
            // Stop at the next array entry. Format nested fields through ReadValue.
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

        /// <summary>Lists names for the layers selected in Unity's mask field.</summary>
        /// <param name="mask">Saved layer bits.</param>
        /// <returns>Layer names, or the empty-mask label.</returns>
        private static string LayerMaskText(int mask)
        {
            if (mask == 0)
                return "Nothing";
            if (mask == -1)
                return "Everything";
            // Keep the layer number if the project no longer has a name for it.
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
