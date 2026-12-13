using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Tells the ray test which faces can receive sauce and how to draw the mark.</summary>
    internal readonly struct SprayFaceMaterial
    {
        #region State
        private static readonly int cullId = Shader.PropertyToID("_Cull");
        private static readonly int baseColorId = Shader.PropertyToID("_BaseColor");
        private readonly Texture2D mask;
        private readonly Vector2 scale;
        private readonly Vector2 offset;
        private readonly float cutoff;
        private readonly int cull;
        private readonly bool linearize;
        internal readonly bool Visible;
        internal readonly bool PaintInUv;
        internal readonly int Queue;

        #endregion
        #region Properties
        internal bool HasMask => mask != null;

        #endregion
        #region Methods
        /// <summary>Reads the material once for both the drop hit and mark projection.</summary>
        /// <param name="material">Material in this renderer slot.</param>
        internal SprayFaceMaterial(Material material)
        {
            // Transparent faces can receive sauce if their base color has alpha.
            Queue = material != null ? material.renderQueue : 2000;
            Visible = material == null || Queue < 2501 || !material.HasProperty(baseColorId) || material.GetColor(baseColorId).a > 0f;
            PaintInUv = material != null && material.GetTag("SprayUvPaint", false) == "true";
            cull = material != null && string.Equals(material.GetTag("SprayTwoSided", false), "true", StringComparison.OrdinalIgnoreCase) ? 0
                : material != null && material.HasProperty(cullId) ? (int)material.GetFloat(cullId) : 2;
            string binding = material != null ? material.GetTag("SprayMask", false) : string.Empty;
            mask = binding.Length > 0 && material.HasProperty(binding) ? material.GetTexture(binding) as Texture2D : null;
            if (mask != null && !mask.isReadable)
                mask = null;
            scale = mask != null ? material.GetTextureScale(binding) : Vector2.one;
            offset = mask != null ? material.GetTextureOffset(binding) : Vector2.zero;
            cutoff = mask != null && float.TryParse(material.GetTag("SprayMaskCutoff", false), NumberStyles.Float,
                CultureInfo.InvariantCulture, out float value) && float.IsFinite(value) ? value : 0.5f;
            linearize = mask != null && mask.isDataSRGB && QualitySettings.activeColorSpace == ColorSpace.Linear;
        }

        /// <summary>Checks whether the material draws the side hit by the ray.</summary>
        /// <param name="reverse">True if the ray hit the back of the triangle.</param>
        /// <returns>True if the face can receive sauce from this side.</returns>
        internal bool Faces(bool reverse) => cull == 0 || (reverse ? cull == 1 : cull == 2);

        /// <summary>Checks the mask so drops can pass through cutouts in the mesh.</summary>
        /// <param name="uv">Mesh UV where the ray hit.</param>
        /// <returns>True if the sampled red value meets the cutoff.</returns>
        internal bool Includes(Vector2 uv)
        {
            Vector2 sample = Vector2.Scale(uv, scale) + offset;
            float red = mask.GetPixelBilinear(sample.x, sample.y).r;
            return (linearize ? Mathf.GammaToLinearSpace(red) : red) >= cutoff;
        }
        #endregion
    }
}
