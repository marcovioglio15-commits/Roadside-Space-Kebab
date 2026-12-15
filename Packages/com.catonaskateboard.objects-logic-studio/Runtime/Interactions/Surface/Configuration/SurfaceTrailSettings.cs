using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Base outline of a dirt or sauce mark.</summary>
    public enum SurfaceMarkShape { Rounded, Splatter, Streak, Fragments }

    /// <summary>Sets the look, spread and fade of dirt and sauce marks.</summary>
    [Serializable]
    public sealed class SurfaceTrailSettings
    {
        #region Fields

        [Header("Appearance")]
        [Tooltip("Controls how dry or wet the edges look.")]
        [Range(0f, 1f)]
        public float Liquidity = 0.3f;
        [Tooltip("Base outline of the mark.")]
        public SurfaceMarkShape Shape = SurfaceMarkShape.Splatter;
        [Tooltip("Smallest and largest radius of a mark in metres.")]
        public Vector2 Radius = new Vector2(0.025f, 0.07f);
        [Tooltip("Range of stretch along the surface. One keeps the original length.")]
        public Vector2 Stretch = new Vector2(1f, 1.7f);
        [Tooltip("Maximum number of marks per impact.")]
        [Range(1, 12)]
        public int Patches = 3;
        [Tooltip("Distance in metres that marks can scatter from the contact point.")]
        [Range(0f, 1f)]
        public float Scatter = 0.035f;
        [Tooltip("How uneven the edges look. Zero keeps smooth edges.")]
        [Range(0f, 1f)]
        public float Irregularity = 0.55f;
        [Tooltip("Strength of the wet highlight. Liquidity also affects how visible it is.")]
        [Range(0f, 1f)]
        public float Gloss = 0.75f;
        [Header("Colour")]
        [Tooltip("Read colors from the object's current materials.")]
        public bool DetectColors = true;
        [Tooltip("Colors used when material sampling is off or unavailable. For spray, the first is the main color.")]
        public Color[] Colors = { new Color(0.35f, 0.5f, 0.16f, 1f), new Color(0.65f, 0.7f, 0.25f, 1f) };
        [Tooltip("How much of the second color to mix in. Zero keeps the main color.")]
        [Range(0f, 1f)]
        public float ColorBlend = 0.6f;
        [Tooltip("Opacity of a fresh mark before fading.")]
        [Range(0f, 1f)]
        public float Opacity = 0.9f;
        [Header("Surface And Lifetime")]
        [Tooltip("Seconds a mark lasts. A nearby hit can restart this timer.")]
        [Range(0.1f, 120f)]
        public float Lifetime = 16f;
        [Tooltip("Final seconds of the mark's lifetime spent fading out.")]
        [Range(0.1f, 60f)]
        public float FadeDuration = 6f;
        [Tooltip("Metres to search on either side of the impact when fitting the mark.")]
        [Range(0.001f, 1f)]
        public float ProjectionDepth = 0.08f;
        [Tooltip("Small gap in metres between the mark and the mesh. Increase it if the mark flickers.")]
        [Range(0f, 0.02f)]
        public float SurfaceOffset = 0.001f;
        [Tooltip("Maximum surface angle in degrees the mark can follow around the contact.")]
        [Range(0.1f, 89f)]
        public float MaximumAngle = 70f;

        #endregion
        #region Methods
        #region Validation

        /// <summary>Checks the palette and the geometry and timing used by marks.</summary>
        /// <param name="warning">Receives the first setting to fix.</param>
        /// <param name="deposits">Whether this effect leaves marks and needs projection and fade settings.</param>
        /// <returns>True when the settings used by this effect pass.</returns>
        public bool TryValidate(out string warning, bool deposits = true)
        {
            // The jet can still use the appearance settings when it leaves no marks.
            warning = "Use positive mark sizes in order, 1–12 patches, non-negative scatter and appearance sliders from 0 to 1.";
            if (!SurfaceValues.Unit(Liquidity) || !SurfaceValues.Unit(Gloss) || !SurfaceValues.Unit(Opacity)
                || !SurfaceValues.Unit(ColorBlend)
                || deposits && (!SurfaceValues.Range(Radius) || !SurfaceValues.Range(Stretch) || Patches < 1 || Patches > 12
                    || !SurfaceValues.Nonnegative(Scatter) || !SurfaceValues.Unit(Irregularity)
                    || Shape is not (SurfaceMarkShape.Rounded or SurfaceMarkShape.Splatter or SurfaceMarkShape.Streak or SurfaceMarkShape.Fragments)))
                return false;
            warning = "Use a positive lifetime and projection depth. Fade must be positive and fit within the lifetime. Check Surface Offset and Maximum Angle.";
            if (deposits && (!InteractionValues.Positive(Lifetime) || !InteractionValues.Positive(FadeDuration) || FadeDuration > Lifetime
                || !InteractionValues.Positive(ProjectionDepth) || !SurfaceValues.Nonnegative(SurfaceOffset)
                || !InteractionValues.Positive(MaximumAngle) || MaximumAngle > 89f))
                return false;
            // Keep a fallback palette even when material colours are enabled.
            warning = "Add at least one valid fallback color with alpha from 0 to 1.";
            if (Colors == null || Colors.Length == 0)
                return false;
            foreach (Color color in Colors)
                if (!SurfaceValues.Color(color))
                    return false;
            warning = string.Empty;
            return true;
        }

        #endregion
        #endregion
    }
}
