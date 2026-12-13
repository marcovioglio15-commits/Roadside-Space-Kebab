using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.StudioColors.Editor
{
    /// <summary>Reads declared field types and attributes for Studio controls in the Unity editor.</summary>
    internal static class StudioPropertySchema
    {
        #region State

        private static readonly Dictionary<(Type Owner, string Path), (Type Type, RangeAttribute Range, string Header, float Space, int TextLines)> fields =
            new Dictionary<(Type Owner, string Path), (Type Type, RangeAttribute Range, string Header, float Space, int TextLines)>();

        #endregion
        #region Methods
        #region Resolution

        /// <summary>Finds the C# type behind a serialized field or array element.</summary>
        /// <param name="property">Field being copied or checked for Paste.</param>
        /// <returns>Its declared type, or null for native fields without a managed declaration.</returns>
        internal static Type Resolve(SerializedProperty property)
        {
            return Schema(property).Type;
        }

        /// <summary>Reads the field's Range attribute for its slider limits.</summary>
        /// <param name="property">Bound field, including nested settings and array elements.</param>
        /// <returns>The field's range, or null for unbounded and native fields.</returns>
        internal static RangeAttribute Range(SerializedProperty property)
        {
            return property == null ? null : Schema(property).Range;
        }

        /// <summary>Looks up slider limits for controls drawn from a field name and type.</summary>
        /// <param name="owner">Settings class declaring the field.</param>
        /// <param name="path">Field path within that class.</param>
        /// <returns>The cached interval, or null when no range is declared.</returns>
        internal static RangeAttribute Range(Type owner, string path)
        {
            return Schema(owner, path).Range;
        }

        /// <summary>Finds Header and Space attributes for the custom numeric drawer.</summary>
        /// <param name="property">Serialized scalar being drawn.</param>
        /// <returns>The optional header and extra vertical spacing.</returns>
        internal static (string Header, float Space) Decorations(SerializedProperty property)
        {
            (Type Type, RangeAttribute Range, string Header, float Space, int TextLines) schema = Schema(property);
            return (schema.Header, schema.Space);
        }

        /// <summary>Reads the minimum line count declared for a multiline text control.</summary>
        /// <param name="property">Serialized string being drawn.</param>
        /// <returns>Minimum lines, or zero when the field uses single-line input.</returns>
        internal static int TextLines(SerializedProperty property)
        {
            return Schema(property).TextLines;
        }

        /// <summary>Looks up the editor schema for this serialized field path.</summary>
        /// <param name="property">Serialized path whose declaration is needed.</param>
        /// <returns>Declared type, slider range and drawing attributes.</returns>
        private static (Type Type, RangeAttribute Range, string Header, float Space, int TextLines) Schema(SerializedProperty property)
        {
            return Schema(property.serializedObject.targetObject.GetType(), property.propertyPath);
        }

        /// <summary>Walks nested and inherited fields and caches the result for later draws.</summary>
        /// <param name="owner">Type at the root of the path.</param>
        /// <param name="path">Nested field and optional array-element path.</param>
        /// <returns>Declared type and the attributes used by editor controls.</returns>
        private static (Type Type, RangeAttribute Range, string Header, float Space, int TextLines) Schema(Type owner, string path)
        {
            if (fields.TryGetValue((owner, path), out (Type Type, RangeAttribute Range, string Header, float Space, int TextLines) cached))
                return cached;
            Type current = owner;
            FieldInfo field = null;
            string[] segments = path.Split('.');
            for (int index = 0; index < segments.Length && current != null; index++)
            {
                // Unity stores list elements and their size under the Array segment.
                if (segments[index] == "Array" && index + 1 < segments.Length && typeof(IList).IsAssignableFrom(current))
                {
                    index++;
                    current = segments[index] == "size" ? typeof(int) : current.IsArray ? current.GetElementType() : current.GetGenericArguments()[0];
                    continue;
                }
                field = null;
                for (Type declaring = current; declaring != null && field == null; declaring = declaring.BaseType)
                    field = declaring.GetField(segments[index], BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                current = field?.FieldType;
            }
            return fields[(owner, path)] = (current, field?.GetCustomAttribute<RangeAttribute>(),
                field?.GetCustomAttribute<HeaderAttribute>()?.header, field?.GetCustomAttribute<SpaceAttribute>()?.height ?? 0f,
                current == typeof(string) ? field?.GetCustomAttribute<TextAreaAttribute>()?.minLines
                    ?? field?.GetCustomAttribute<MultilineAttribute>()?.lines ?? 0 : 0);
        }

        #endregion
        #endregion
    }
}
