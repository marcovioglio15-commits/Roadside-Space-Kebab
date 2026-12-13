using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Sets the colour, width and visibility of the glow along an object's outline.</summary>
    [Serializable]
    public sealed class OutlineSettings
    {
        #region Fields

        [Header("Edge Glow")]
        [Tooltip("Width in pixels inside the visible outline. Zero hides the glow.")]
        [Range(0f, 16f)]
        public float Thickness = 3f;
        [Tooltip("Glow colour. Lower alpha dims the glow without changing the object's material.")]
        public Color Color = Color.white;
        [Tooltip("Glow brightness added after the camera applies bloom.")]
        [Range(0f, 10f)]
        public float Intensity = 2f;
        [Tooltip("With Hover on this object, show the outline while the player aims at a valid Hover target.")]
        public bool HoverOnly;

        #endregion

        #region Methods

        #region Validation

        /// <summary>Checks width, brightness and colour before sending them to the render pass.</summary>
        /// <param name="warning">Message listing the values to check.</param>
        /// <returns>True if the settings can be used by the glow shader.</returns>
        public bool TryValidate(out string warning)
        {
            warning = string.Empty;
            if (!InteractionValues.Finite(Thickness) || Thickness < 0f || Thickness > 16f
                || !InteractionValues.Finite(Intensity) || Intensity < 0f
                || !InteractionValues.Finite(new Vector3(Color.r, Color.g, Color.b))
                || !InteractionValues.Finite(Color.a) || Color.a < 0f || Color.a > 1f)
                warning = "Use width from 0 to 16 pixels, intensity of 0 or more, finite colour and alpha from 0 to 1.";
            return warning.Length == 0;
        }

        #endregion

        #endregion
    }
}
