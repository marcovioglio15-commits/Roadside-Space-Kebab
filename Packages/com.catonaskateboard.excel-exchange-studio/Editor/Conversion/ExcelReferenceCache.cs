using System;
using System.Collections.Generic;
using System.Globalization;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CatOnASkateboard.ExcelExchangeStudio.Editor
{
    /// <summary>Converts asset references to spreadsheet text and back.</summary>
    [InitializeOnLoad]
    public static class ExcelReferenceCache
    {
        #region Fields

        private static readonly Dictionary<Type, Dictionary<string, List<Object>>> labels = new Dictionary<Type, Dictionary<string, List<Object>>>();

        #endregion
        #region Methods
        #region Lifecycle

        /// <summary>Clears cached asset labels after project changes.</summary>
        static ExcelReferenceCache()
        {
            EditorApplication.projectChanged += labels.Clear;
        }

        #endregion
        #region Conversion

        /// <summary>Finds the expected asset from a GUID and local ID, path, or unique label.</summary>
        /// <param name="text">Spreadsheet reference text.</param>
        /// <param name="type">Expected project asset type.</param>
        /// <returns>The matching asset, or null for a blank cell.</returns>
        /// <exception cref="FormatException">The reference is invalid, missing, or ambiguous.</exception>
        public static Object Read(string text, Type type)
        {
            if (text.Length == 0)
                return null;
            // A GUID and local ID can address a subasset without relying on its name.
            if (text.StartsWith("guid:", StringComparison.Ordinal))
            {
                string[] parts = text.Split(':');
                if (parts.Length != 3 || !long.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out long identity))
                    throw new FormatException("Use guid:asset-guid:local-id for a stable reference.");
                foreach (Object candidate in AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GUIDToAssetPath(parts[1])))
                    if (type.IsInstanceOfType(candidate) && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(candidate, out string _, out long localId) && localId == identity)
                        return candidate;
                throw new FormatException("Referenced asset no longer exists: " + text);
            }
            if (text.StartsWith("Assets/", StringComparison.Ordinal) || text.StartsWith("Packages/", StringComparison.Ordinal))
                return AssetDatabase.LoadAssetAtPath(text, type) ?? throw new FormatException("No matching asset at " + text);
            // A label is accepted only when exactly one asset of this type matches.
            Dictionary<string, List<Object>> index = Index(type);
            if (!index.TryGetValue(text, out List<Object> found))
                throw new FormatException("No project item named '" + text + "' was found.");
            if (found.Count != 1)
                throw new FormatException("Several project items are named '" + text + "'. Use the file's project path instead.");
            return found[0];
        }

        /// <summary>Exports a unique asset label, or a GUID and local ID when the label is not unique.</summary>
        /// <param name="asset">Referenced project asset.</param>
        /// <returns>Asset reference text, or an empty string for no reference.</returns>
        /// <exception cref="FormatException">The object belongs to a scene instead of an asset.</exception>
        public static string Write(Object asset)
        {
            if (asset == null)
                return string.Empty;
            if (!EditorUtility.IsPersistent(asset))
                throw new FormatException("Scene object references cannot be exported as project assets.");
            string label = StudioPresetActions.ReferenceLabel(asset);
            if (Index(asset.GetType()).TryGetValue(label, out List<Object> matches) && matches.Count == 1)
                return label;
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(asset, out string guid, out long localId);
            return "guid:" + guid + ":" + localId.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Builds or reuses the label lookup for one asset type.</summary>
        /// <param name="type">Expected reference type.</param>
        /// <returns>All matching assets by label, including duplicate labels.</returns>
        private static Dictionary<string, List<Object>> Index(Type type)
        {
            if (labels.TryGetValue(type, out Dictionary<string, List<Object>> cached))
                return cached;
            Dictionary<string, List<Object>> result = new Dictionary<string, List<Object>>(StringComparer.Ordinal);
            // Read subassets as well as main assets so each can be resolved by label.
            foreach (string guid in AssetDatabase.FindAssets("t:" + type.Name))
                foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GUIDToAssetPath(guid)))
                    if (asset != null && type.IsInstanceOfType(asset))
                    {
                        string label = StudioPresetActions.ReferenceLabel(asset);
                        if (!result.TryGetValue(label, out List<Object> matches))
                            result.Add(label, matches = new List<Object>());
                        matches.Add(asset);
                    }
            return labels[type] = result;
        }

        #endregion
        #endregion
    }
}
