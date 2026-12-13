using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CatOnASkateboard.ExcelExchangeStudio.Editor
{
    /// <summary>Describes a preset field the Excel layout picker can map.</summary>
    public sealed class ExcelField
    {
        #region Fields

        public readonly string Path;
        public readonly string Label;
        public readonly string Tooltip;
        public readonly Type Type;
        public readonly string Collection;
        public readonly string CollectionLabel;
        public readonly string CollectionTooltip;

        #endregion
        #region Methods

        /// <summary>Keeps the path, type, and field labels used in the layout picker.</summary>
        /// <param name="path">Field path with [] for a repeated item.</param>
        /// <param name="label">Name shown in the field tree.</param>
        /// <param name="tooltip">Instructions from the original serialized field.</param>
        /// <param name="type">Value type for reading or writing the cell.</param>
        /// <param name="collection">Closest containing list, or empty for a standalone field.</param>
        /// <param name="collectionLabel">List name shown in the layout.</param>
        /// <param name="collectionTooltip">Tooltip on the list field.</param>
        internal ExcelField(string path, string label, string tooltip, Type type, string collection, string collectionLabel, string collectionTooltip)
        {
            Path = path;
            Label = label;
            Tooltip = tooltip;
            Type = type;
            Collection = collection;
            CollectionLabel = collectionLabel;
            CollectionTooltip = collectionTooltip;
        }

        #endregion
    }

    /// <summary>Lists fields that can be mapped when a preset opens in Excel Exchange.</summary>
    public static class ExcelFieldCatalog
    {
        #region Methods
        #region Schema

        /// <summary>Reads the preset type so the picker can offer fields even in empty lists.</summary>
        /// <param name="root">Preset or working copy supplied by the tool.</param>
        /// <param name="paths">Optional paths limiting the picker to the current section.</param>
        /// <returns>Unique fields in declaration order.</returns>
        public static List<ExcelField> Build(Object root, string[] paths = null)
        {
            List<ExcelField> result = new List<ExcelField>();
            Collect(root.GetType(), string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, paths, result, new HashSet<Type>());
            return result;
        }

        /// <summary>Walks nested field types to find values that fit into cells.</summary>
        /// <param name="type">Current managed settings type.</param>
        /// <param name="prefix">Path up to the current owner.</param>
        /// <param name="label">Display label up to the current owner.</param>
        /// <param name="collection">Closest containing list path.</param>
        /// <param name="collectionLabel">Name of the containing list.</param>
        /// <param name="collectionTooltip">Tooltip on the containing list.</param>
        /// <param name="paths">Allowed group fields.</param>
        /// <param name="result">Supported fields found so far.</param>
        /// <param name="ancestors">Types already visited on this branch to prevent a loop.</param>
        private static void Collect(Type type, string prefix, string label, string collection, string collectionLabel, string collectionTooltip, string[] paths,
            List<ExcelField> result, HashSet<Type> ancestors)
        {
            if (!ancestors.Add(type))
                return;
            foreach (FieldInfo field in ExcelPropertyPath.Fields(type))
            {
                string path = prefix + field.Name;
                if (paths != null && !Array.Exists(paths, allowed => path == allowed || path.StartsWith(allowed + ".", StringComparison.Ordinal)
                    || path.StartsWith(allowed + "[]", StringComparison.Ordinal) || allowed.StartsWith(path + ".", StringComparison.Ordinal)))
                    continue;
                Type element = ExcelPropertyPath.ElementType(field.FieldType);
                string caption = label + (field.GetCustomAttribute<InspectorNameAttribute>()?.displayName ?? ObjectNames.NicifyVariableName(field.Name));
                string tooltip = field.GetCustomAttribute<TooltipAttribute>()?.tooltip ?? caption;
                // Put a list of simple values in one cell. Offer each child field for complex items.
                if (ExcelValueCodec.Supported(field.FieldType) || element != null && ExcelValueCodec.Supported(element))
                    result.Add(new ExcelField(path, caption, tooltip, field.FieldType, collection, collectionLabel, collectionTooltip));
                else if (element != null)
                    Collect(element, path + "[].", caption + " / ", path + "[]", caption, tooltip, paths, result, ancestors);
                else if (field.FieldType.IsSerializable)
                    Collect(field.FieldType, path + ".", caption + " / ", collection, collectionLabel, collectionTooltip, paths, result, ancestors);
            }
            ancestors.Remove(type);
        }

        #endregion
        #endregion
    }
}
