using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace CatOnASkateboard.ExcelExchangeStudio.Editor
{
    /// <summary>Finds and edits fields and lists in preset copies used by Excel Exchange.</summary>
    public static class ExcelPropertyPath
    {
        #region Fields

        private static readonly Dictionary<(Type, string), FieldInfo> fields = new Dictionary<(Type, string), FieldInfo>();
        private static readonly Dictionary<Type, FieldInfo[]> declarations = new Dictionary<Type, FieldInfo[]>();

        #endregion
        #region Methods
        #region Metadata

        /// <summary>Lists fields that the mapping picker can show for this type.</summary>
        /// <param name="type">Settings or preset type.</param>
        /// <returns>Fields in base-to-derived declaration order.</returns>
        internal static FieldInfo[] Fields(Type type)
        {
            if (declarations.TryGetValue(type, out FieldInfo[] cached))
                return cached;
            List<FieldInfo> result = new List<FieldInfo>();
            // Include inherited preset fields and stop before Unity's base object types.
            if (type.BaseType != null && type.BaseType != typeof(UnityEngine.Object)
                && type.BaseType != typeof(ScriptableObject) && type.BaseType != typeof(MonoBehaviour)
                && type.BaseType != typeof(Behaviour) && type.BaseType != typeof(Component))
                result.AddRange(Fields(type.BaseType));
            foreach (FieldInfo field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                if (!field.IsStatic && !field.IsInitOnly && !field.IsNotSerialized
                    && (field.IsPublic || field.IsDefined(typeof(SerializeField)) || field.IsDefined(typeof(SerializeReference)))
                    && !field.IsDefined(typeof(HideInInspector)) && !field.Name.StartsWith("m_", StringComparison.Ordinal))
                    result.Add(field);
            return declarations[type] = result.ToArray();
        }

        /// <summary>Finds the field for a path segment, including private fields on base types.</summary>
        /// <param name="type">Managed owner type.</param>
        /// <param name="name">Declared field name.</param>
        /// <returns>The field to read or write.</returns>
        /// <exception cref="InvalidOperationException">The named field no longer exists on this type.</exception>
        public static FieldInfo Field(Type type, string name)
        {
            if (fields.TryGetValue((type, name), out FieldInfo cached))
                return cached;
            for (Type current = type; current != null; current = current.BaseType)
            {
                FieldInfo found = current.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (found != null)
                    return fields[(type, name)] = found;
            }
            throw new InvalidOperationException("Field no longer exists: " + type.Name + "." + name);
        }

        /// <summary>Recognizes Unity-serializable arrays and generic lists.</summary>
        /// <param name="type">Declared container type.</param>
        /// <returns>Element type or null for a single value.</returns>
        public static Type ElementType(Type type)
        {
            return type.IsArray ? type.GetElementType() : type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>)
                ? type.GetGenericArguments()[0] : null;
        }

        /// <summary>Lists the collection path at each [] marker from outside to inside.</summary>
        /// <param name="path">Mapped field or list path.</param>
        /// <returns>Path prefixes ending at each repeated list.</returns>
        public static string[] Collections(string path)
        {
            List<string> result = new List<string>();
            for (int index = path.IndexOf("[]", StringComparison.Ordinal); index >= 0;
                index = path.IndexOf("[]", index + 2, StringComparison.Ordinal))
                result.Add(path.Substring(0, index + 2));
            return result.ToArray();
        }

        #endregion
        #region Values

        /// <summary>Reads the field, list, or item identified by the path and indices.</summary>
        /// <param name="root">Preset copy where the path starts.</param>
        /// <param name="path">Field path with [] at each repeated list.</param>
        /// <param name="indices">Item indices from the outer list inward. Leave out the last one to get the whole list.</param>
        /// <returns>Value at the requested location.</returns>
        public static object Get(object root, string path, params int[] indices)
        {
            int cursor = 0;
            foreach (string segment in path.Split('.'))
            {
                if (root == null)
                    return null;
                bool repeated = segment.EndsWith("[]", StringComparison.Ordinal);
                root = Field(root.GetType(), repeated ? segment.Substring(0, segment.Length - 2) : segment).GetValue(root);
                if (repeated && cursor < indices.Length)
                    root = ((IList)root)[indices[cursor++]];
            }
            return root;
        }

        /// <summary>Writes a converted cell value into a preset copy.</summary>
        /// <param name="root">Preset copy where the path starts.</param>
        /// <param name="path">Field to receive the value.</param>
        /// <param name="value">Converted value matching the declared type.</param>
        /// <param name="indices">Repeated parent indices.</param>
        public static void Set(object root, string path, object value, params int[] indices)
        {
            SetValue(root, path.Split('.'), 0, indices, 0, value);
        }

        /// <summary>Writes a nested field and assigns edited structs back to their parents.</summary>
        /// <param name="owner">Object or boxed struct that owns this path segment.</param>
        /// <param name="segments">Mapped field path, split at each dot.</param>
        /// <param name="depth">Current path position.</param>
        /// <param name="indices">Collection indices.</param>
        /// <param name="cursor">Next collection index.</param>
        /// <param name="value">Value to assign at the end of the path.</param>
        private static void SetValue(object owner, string[] segments, int depth, int[] indices, int cursor, object value)
        {
            string segment = segments[depth];
            bool repeated = segment.EndsWith("[]", StringComparison.Ordinal);
            FieldInfo field = Field(owner.GetType(), repeated ? segment.Substring(0, segment.Length - 2) : segment);
            if (depth + 1 == segments.Length)
            {
                // A final index writes one list item. Without it, write the field itself.
                if (repeated && cursor < indices.Length)
                    ((IList)field.GetValue(owner))[indices[cursor]] = value;
                else
                    field.SetValue(owner, value);
                return;
            }
            object child = field.GetValue(owner);
            if (child == null)
                child = Activator.CreateInstance(field.FieldType);
            if (repeated)
            {
                IList list = (IList)child;
                object element = list[indices[cursor]];
                SetValue(element, segments, depth + 1, indices, cursor + 1, value);
                // Put the element back because reflection edits the boxed copy of a struct.
                list[indices[cursor]] = element;
            }
            else
                SetValue(child, segments, depth + 1, indices, cursor, value);
            field.SetValue(owner, child);
        }

        /// <summary>Builds the declared array or list from imported items in order.</summary>
        /// <param name="type">Declared array or list type.</param>
        /// <param name="elements">Typed items to put in the new collection.</param>
        /// <returns>A new container preserving the supplied order.</returns>
        public static object Collection(Type type, IList elements)
        {
            IList result = type.IsArray ? Array.CreateInstance(ElementType(type), elements.Count) : (IList)Activator.CreateInstance(type);
            for (int index = 0; index < elements.Count; index++)
                if (type.IsArray)
                    result[index] = elements[index];
                else
                    result.Add(elements[index]);
            return result;
        }

        #endregion
        #endregion
    }
}
