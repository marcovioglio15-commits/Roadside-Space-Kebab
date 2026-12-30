using System;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace RoadsideSpaceKebab.Editor
{
    /// <summary>Keeps transient TextMesh Pro glyph caches out of saved project font assets.</summary>
    internal sealed class DynamicFontCache : AssetModificationProcessor
    {
        #region Fields

        // TMP uses this cache-only operation when exiting Unity. Its public full reset also removes font features.
        private static readonly MethodInfo clearGlyphCache = typeof(TMP_FontAsset).GetMethod(
            "ClearCharacterAndGlyphTablesInternal", BindingFlags.Instance | BindingFlags.NonPublic);
        private static bool warned;

        #endregion

        #region Methods

        /// <summary>Clears generated glyphs from opted-in dynamic fonts before Unity writes the asset.</summary>
        /// <param name="paths">Asset paths Unity is about to save.</param>
        /// <returns>All original paths, including font assets with intentional edits.</returns>
        private static string[] OnWillSaveAssets(string[] paths)
        {
            foreach (string path in paths)
            {
                if (!path.StartsWith("Assets/Fonts/", StringComparison.OrdinalIgnoreCase)
                    || !path.EndsWith(".asset", StringComparison.OrdinalIgnoreCase))
                    continue;
                TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
                if (font == null || font.atlasPopulationMode is not (AtlasPopulationMode.Dynamic or AtlasPopulationMode.DynamicOS)
                    || font.atlasTexture == null)
                    continue;
                using SerializedObject settings = new SerializedObject(font);
                if (settings.FindProperty("m_ClearDynamicDataOnBuild")?.boolValue != true)
                    continue;
                bool hasGlyphCache = font.glyphTable.Count > 0 || font.characterTable.Count > 0
                    || font.atlasTextures.Length > 1 || font.atlasTexture.width > 1 || font.atlasTexture.height > 1;
                if (hasGlyphCache)
                {
                    if (clearGlyphCache == null)
                    {
                        if (!warned)
                        {
                            warned = true;
                            Debug.LogWarning("TextMesh Pro's glyph-only cache clear is unavailable. Dynamic font data will be saved as-is.");
                        }
                        continue;
                    }
                    clearGlyphCache.Invoke(font, null);
                    if (!EditorApplication.isPlayingOrWillChangePlaymode)
                        EditorApplication.delayCall += () =>
                        {
                            if (font != null)
                                TMPro_EventManager.ON_FONT_PROPERTY_CHANGED(true, font);
                        };
                }
                ZeroEmptyAtlas(font.atlasTexture);
            }
            return paths;
        }

        /// <summary>Sets the single empty atlas pixel to a stable transparent value.</summary>
        /// <param name="atlas">One-pixel atlas left after the transient cache is cleared.</param>
        private static void ZeroEmptyAtlas(Texture2D atlas)
        {
            if (atlas == null || !atlas.isReadable || atlas.width != 1 || atlas.height != 1)
                return;
            Unity.Collections.NativeArray<byte> pixels = atlas.GetRawTextureData<byte>();
            bool changed = false;
            for (int index = 0; index < pixels.Length; index++)
                if (pixels[index] != 0)
                {
                    pixels[index] = 0;
                    changed = true;
                }
            if (!changed)
                return;
            atlas.Apply(false);
            EditorUtility.SetDirty(atlas);
        }

        #endregion
    }
}
