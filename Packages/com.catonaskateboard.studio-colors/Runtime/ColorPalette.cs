using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace CatOnASkateboard.StudioColors
{
    /// <summary>Stores named colors that scene graphics and editor controls can share.</summary>
    [CreateAssetMenu(menuName = "Studio/Color Palette", fileName = "ColorPalette")]
    public sealed class ColorPalette : ScriptableObject
    {
        #region Fields
        [Header("Palette")]
        [Tooltip("Unique, case-sensitive keys referenced by graphics and tools.")]
        [SerializeField]
        private List<PaletteEntry> entries = new List<PaletteEntry>();
        #endregion

        #region Methods
        #region Lookup
        /// <summary>Finds the color for an exact key in the palette.</summary>
        /// <param name="key">Case-sensitive color key.</param>
        /// <param name="color">Resolved color, or white when absent.</param>
        /// <returns>True if the palette has the key.</returns>
        public bool TryGet(string key, out Color color)
        {
            // Palettes are small. Read the current list so edits are available on the next lookup.
            foreach (PaletteEntry entry in entries)
                if (entry != null && entry.Key == key)
                {
                    color = entry.Color;
                    return true;
                }

            color = Color.white;
            return false;
        }

        /// <summary>Sets the text or background color of an existing UI Toolkit element.</summary>
        /// <param name="element">Existing label, button or container.</param>
        /// <param name="key">Color key to find.</param>
        /// <param name="background">True for the background. False for text.</param>
        /// <returns>Whether a color was applied.</returns>
        public bool Apply(VisualElement element, string key, bool background = false)
        {
            if (element == null || !TryGet(key, out Color color))
                return false;

            if (background)
                element.style.backgroundColor = color;
            else
                element.style.color = color;
            return true;
        }
        #endregion
        #endregion
    }

    /// <summary>Pairs a palette key with its color.</summary>
    [Serializable]
    public sealed class PaletteEntry
    {
        #region Fields
        [Tooltip("Unique name that graphics and controls use to find this color.")]
        public string Key;
        [Tooltip("Color returned for this key.")]
        public Color Color = Color.white;
        #endregion
    }
}
