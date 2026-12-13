using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Gives a dialogue text color a name for use in color tags.</summary>
    [Serializable]
    public struct DialogueNamedColor
    {
        #region Fields

        [Header("Text Color")]
        [Tooltip("Name used in color tags. Letter case does not matter. Leave brackets, slashes and equals signs out of the name.")]
        public string Name;
        [Tooltip("Color and opacity used by this tag.")]
        public Color Color;

        #endregion
    }

    /// <summary>Checks palette entries and looks up colors when a dialogue page is parsed.</summary>
    public static class DialogueNamedColors
    {
        #region State

        private static readonly char[] delimiters = { '[', ']', '=', '/', '\\', '\n', '\r' };

        #endregion

        #region Methods

        #region Validation

        /// <summary>Checks that every palette name is unique and safe to use in a text tag.</summary>
        /// <param name="colors">Entry palette or reusable palette preset.</param>
        /// <param name="warning">First palette entry to fix, or an empty string when valid.</param>
        /// <returns>True when the palette can be used by color tokens.</returns>
        public static bool TryValidate(DialogueNamedColor[] colors, out string warning)
        {
            warning = "Text Colors must contain a valid color list.";
            if (colors == null)
                return false;
            HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            // Name lookup ignores case, so names that differ only by case conflict.
            foreach (DialogueNamedColor color in colors)
            {
                warning = "Text colors need unique names without outer spaces, brackets, slashes or equals signs.";
                if (string.IsNullOrWhiteSpace(color.Name) || color.Name != color.Name.Trim()
                    || color.Name.IndexOfAny(delimiters) >= 0 || !names.Add(color.Name))
                    return false;
                warning = color.Name + ": color channels must be finite and between zero and one.";
                if (!Channel(color.Color.r) || !Channel(color.Color.g) || !Channel(color.Color.b) || !Channel(color.Color.a))
                    return false;
            }
            warning = string.Empty;
            return true;
        }

        /// <summary>Checks a color channel before it is written to a text tag.</summary>
        /// <param name="value">Color or opacity channel.</param>
        /// <returns>True for finite values between zero and one.</returns>
        private static bool Channel(float value)
        {
            return float.IsFinite(value) && value >= 0f && value <= 1f;
        }

        #endregion

        #region Lookup

        /// <summary>Looks up the color named in a text tag.</summary>
        /// <param name="colors">Validated entry palette.</param>
        /// <param name="name">Name inside a color token.</param>
        /// <param name="color">Matching color, or white if the name is missing.</param>
        /// <returns>True when the palette contains this token name.</returns>
        internal static bool TryFind(DialogueNamedColor[] colors, string name, out Color color)
        {
            foreach (DialogueNamedColor entry in colors)
                if (string.Equals(entry.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    color = entry.Color;
                    return true;
                }
            color = Color.white;
            return false;
        }

        #endregion

        #endregion
    }
}
