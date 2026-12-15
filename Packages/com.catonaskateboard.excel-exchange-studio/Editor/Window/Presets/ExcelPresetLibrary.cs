using System;
using System.Collections.Generic;
using System.IO;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ExcelExchangeStudio.Editor
{
    /// <summary>Finds Excel layouts for a preset section and remembers the last one used.</summary>
    internal static class ExcelPresetLibrary
    {
        #region Methods

        /// <summary>Finds saved layouts for the current preset and settings section.</summary>
        /// <param name="context">Active preset and section in the source tool.</param>
        /// <returns>Compatible layout assets in name order.</returns>
        internal static ExcelExchangePreset[] Find(StudioPresetContext context)
        {
            List<ExcelExchangePreset> result = new List<ExcelExchangePreset>();
            foreach (string guid in AssetDatabase.FindAssets("t:ExcelExchangePreset"))
            {
                ExcelExchangePreset preset = AssetDatabase.LoadAssetAtPath<ExcelExchangePreset>(AssetDatabase.GUIDToAssetPath(guid));
                if (preset != null && preset.Target == context.Source && preset.Scope == context.Scope)
                    result.Add(preset);
            }
            result.Sort((left, right) => string.Compare(left.name, right.name, StringComparison.OrdinalIgnoreCase));
            return result.ToArray();
        }

        /// <summary>Reads the remembered layout for this project, preset, and section.</summary>
        /// <param name="context">Active preset and section.</param>
        /// <returns>The remembered asset, or null if unavailable.</returns>
        internal static ExcelExchangePreset Last(StudioPresetContext context)
        {
            return AssetDatabase.LoadAssetAtPath<ExcelExchangePreset>(AssetDatabase.GUIDToAssetPath(EditorPrefs.GetString(Key(context), string.Empty)));
        }

        /// <summary>Remembers the selected layout for the next time this section opens.</summary>
        /// <param name="context">Active preset and section.</param>
        /// <param name="preset">Saved layout to remember.</param>
        internal static void Remember(StudioPresetContext context, ExcelExchangePreset preset)
        {
            EditorPrefs.SetString(Key(context), AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(preset)));
        }

        /// <summary>Asks where to save a new or duplicated layout and links it to this preset.</summary>
        /// <param name="context">Preset and section to link.</param>
        /// <param name="source">Layout to copy, or null to start empty.</param>
        /// <returns>The newly saved asset or null after cancellation.</returns>
        internal static ExcelExchangePreset Create(StudioPresetContext context, ExcelExchangePreset source = null)
        {
            string path = EditorUtility.SaveFilePanelInProject(source == null ? "New Excel Mapping" : "Duplicate Excel Mapping",
                source == null ? context.Source.name + " Excel" : source.name + " Copy", "asset", "Save the mapping for this preset.");
            if (path.Length == 0)
                return null;
            ExcelExchangePreset created = source == null ? ScriptableObject.CreateInstance<ExcelExchangePreset>() : UnityEngine.Object.Instantiate(source);
            created.Target = context.Source;
            created.Scope = context.Scope;
            created.name = Path.GetFileNameWithoutExtension(path);
            AssetDatabase.CreateAsset(created, AssetDatabase.GenerateUniqueAssetPath(path));
            AssetDatabase.SaveAssetIfDirty(created);
            Remember(context, created);
            return created;
        }

        /// <summary>Builds a preference key that keeps working when the preset moves or is renamed.</summary>
        /// <param name="context">Selected source asset and scope.</param>
        /// <returns>The preference key.</returns>
        private static string Key(StudioPresetContext context)
        {
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(context.Source, out string guid, out long localId);
            return "ExcelExchange." + Hash128.Compute(Application.dataPath) + "." + guid + "." + localId + "." + context.Scope;
        }

        #endregion
    }
}
