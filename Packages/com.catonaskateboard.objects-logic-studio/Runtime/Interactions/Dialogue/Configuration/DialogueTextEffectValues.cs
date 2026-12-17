using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Stores the values shared by entry defaults and named text effects.</summary>
    [Serializable]
    public class DialogueTextEffectValues
    {
        #region Fields

        [Tooltip("Letters per game second during the typewriter reveal.")]
        [Range(1f, 120f)]
        public float LettersPerSecond = 35f;
        [Tooltip("Extra game seconds to wait after punctuation.")]
        [Range(0f, 1f)]
        public float PunctuationPause = 0.12f;
        [Tooltip("Size of each letter before it lands. One is normal size.")]
        [Range(1f, 5f)]
        public float SlamScale = 2.5f;
        [Tooltip("Starting height of the fall, in letter heights.")]
        [Range(0f, 3f)]
        public float SlamHeight = 0.75f;
        [Tooltip("Game seconds for each letter to fall into place.")]
        [Range(0.01f, 1f)]
        public float SlamDuration = 0.15f;
        [Tooltip("How much a landing letter compresses before returning to normal size.")]
        [Range(0f, 0.5f)]
        public float SlamOvershoot = 0.12f;
        [Tooltip("How far letters shake, as a fraction of their height.")]
        [Range(0f, 0.5f)]
        public float ShakeAmount = 0.07f;
        [Tooltip("Shake steps per game second.")]
        [Range(1f, 60f)]
        public float ShakeRate = 20f;
        [Tooltip("How far letters wave, as a fraction of their height.")]
        [Range(0f, 0.5f)]
        public float WaveAmount = 0.1f;
        [Tooltip("Wave cycles per game second.")]
        [Range(0.1f, 12f)]
        public float WaveRate = 2f;
        [Tooltip("Wave phase difference between neighboring letters, in radians. Negative values reverse the direction.")]
        [Range(-3.14f, 3.14f)]
        public float WaveSpacing = 0.55f;
        [Tooltip("Height of each hop as a fraction of the letter height.")]
        [Range(0f, 0.75f)]
        public float JumpHeight = 0.26f;
        [Tooltip("Hops per game second, including the rest between hops.")]
        [Range(0.1f, 5f)]
        public float JumpRate = 1.6f;
        [Tooltip("Maximum distance of the trembling echo as a fraction of the letter height.")]
        [Range(0f, 0.5f)]
        public float TrembleAmount = 0.17f;
        [Tooltip("Vertical shivers per game second.")]
        [Range(0.1f, 24f)]
        public float TrembleRate = 7f;
        [Tooltip("Chance from zero to one that a visible letter changes during each glitch step.")]
        [Range(0f, 1f)]
        public float GlitchAmount = 0.16f;
        [Tooltip("Glitch steps per game second. Each step briefly swaps a different set of letters.")]
        [Range(1f, 40f)]
        public float GlitchRate = 16f;
        [Tooltip("Minimum letter opacity during the ghost fade, from zero to one.")]
        [Range(0f, 1f)]
        public float GhostOpacity = 0.28f;
        [Tooltip("Fade cycles per game second.")]
        [Range(0.1f, 8f)]
        public float GhostRate = 1.2f;
        [Tooltip("Halo radius as a fraction of the letter height.")]
        [Range(0f, 0.5f)]
        public float HighlightRadius = 0.16f;
        [Tooltip("Halo strength from zero to one. Zero hides the halo.")]
        [Range(0f, 1f)]
        public float HighlightIntensity = 0.8f;
        [Tooltip("Give the halo its own color. Turn this off to follow the current letter color.")]
        public bool HighlightUseCustomColor;
        [Tooltip("Tint of the halo. Its alpha scales the halo strength.")]
        public Color HighlightColor = Color.white;
        [Tooltip("Depth of the crawling motion as a fraction of the letter height.")]
        [Range(0f, 0.5f)]
        public float CrawlAmount = 0.14f;
        [Tooltip("Crawl cycles per game second.")]
        [Range(0.1f, 8f)]
        public float CrawlRate = 1.3f;
        [Tooltip("Rainbow color cycles per game second.")]
        [Range(0.1f, 5f)]
        public float RainbowRate = 0.4f;
        [Tooltip("Starting hue on the color wheel. Zero is red.")]
        [Range(0f, 1f)]
        public float RainbowHue;
        [Tooltip("Hue difference between neighboring letters as a fraction of the color wheel.")]
        [Range(-0.25f, 0.25f)]
        public float RainbowSpacing = 0.025f;
        [Tooltip("Color saturation. Zero produces gray tones.")]
        [Range(0f, 1f)]
        public float RainbowSaturation = 0.75f;
        [Tooltip("Color brightness. Zero produces black.")]
        [Range(0f, 1f)]
        public float RainbowBrightness = 1f;
        [Tooltip("Counterclockwise angle in degrees for each fragment on a line.")]
        [Range(-180f, 180f)]
        public float RotationDegrees = 15f;
        [Tooltip("Game seconds to wait before showing the following text.")]
        [Range(0f, 5f)]
        public float PauseDuration = 0.3f;

        #endregion

        #region Methods

        #region Validation

        /// <summary>Checks only the values used by the selected effect.</summary>
        /// <param name="effect">Effect that reads the values.</param>
        /// <param name="warning">First issue to fix, or an empty string when valid.</param>
        /// <returns>True when the selected settings can be used.</returns>
        internal bool TryValidate(DialogueTextEffect effect, out string warning)
        {
            warning = effect switch
            {
                DialogueTextEffect.Typewriter when !InteractionValues.Positive(LettersPerSecond) || !Nonnegative(PunctuationPause)
                    => "Typewriter needs a positive speed and a finite, nonnegative punctuation pause.",
                DialogueTextEffect.Slam when !float.IsFinite(SlamScale) || SlamScale < 1f || !Nonnegative(SlamHeight)
                    || !InteractionValues.Positive(SlamDuration) || !Nonnegative(SlamOvershoot) || SlamOvershoot > 1f
                    => "Slam needs a scale of at least one, a positive duration, a finite height and compression from zero to one.",
                DialogueTextEffect.Shake when !Nonnegative(ShakeAmount) || !InteractionValues.Positive(ShakeRate)
                    => "Shake needs a finite, nonnegative amount and a positive rate.",
                DialogueTextEffect.Wave when !Nonnegative(WaveAmount) || !InteractionValues.Positive(WaveRate) || !float.IsFinite(WaveSpacing)
                    => "Wave needs a finite, nonnegative amount, a positive rate and finite spacing.",
                DialogueTextEffect.Jumpy when !Nonnegative(JumpHeight) || !InteractionValues.Positive(JumpRate)
                    => "Jump Height must be finite and nonnegative. Jump Rate must be finite and positive.",
                DialogueTextEffect.Tremble when !Nonnegative(TrembleAmount) || !InteractionValues.Positive(TrembleRate)
                    => "Tremble Amount must be finite and nonnegative. Tremble Rate must be finite and positive.",
                DialogueTextEffect.Glitch when !DialogueNamedColors.Channel(GlitchAmount) || !InteractionValues.Positive(GlitchRate)
                    => "Glitch Amount must be between zero and one. Glitch Rate must be finite and positive.",
                DialogueTextEffect.Ghost when !DialogueNamedColors.Channel(GhostOpacity) || !InteractionValues.Positive(GhostRate)
                    => "Ghost Opacity must be between zero and one. Ghost Rate must be finite and positive.",
                DialogueTextEffect.Highlight when !Nonnegative(HighlightRadius) || !DialogueNamedColors.Channel(HighlightIntensity)
                    => "Highlight Radius must be finite and nonnegative. Highlight Intensity must be between zero and one.",
                DialogueTextEffect.Highlight when HighlightUseCustomColor && !DialogueNamedColors.ValidColor(HighlightColor)
                    => "Highlight Color channels must be finite and between zero and one.",
                DialogueTextEffect.Crawl when !Nonnegative(CrawlAmount) || !InteractionValues.Positive(CrawlRate)
                    => "Crawl Amount must be finite and nonnegative. Crawl Rate must be finite and positive.",
                DialogueTextEffect.Rainbow when !InteractionValues.Positive(RainbowRate) || !float.IsFinite(RainbowHue)
                    || !float.IsFinite(RainbowSpacing) || !DialogueNamedColors.Channel(RainbowSaturation)
                    || !DialogueNamedColors.Channel(RainbowBrightness)
                    => "Rainbow needs a positive rate, finite hue and spacing, and saturation and brightness from zero to one.",
                DialogueTextEffect.Rotation when !float.IsFinite(RotationDegrees) || RotationDegrees < -180f || RotationDegrees > 180f
                    => "Rotation Degrees must be finite and between -180 and 180.",
                DialogueTextEffect.Pause when !Nonnegative(PauseDuration)
                    => "Pause Duration must be finite and nonnegative.",
                _ => string.Empty
            };
            return warning.Length == 0;
        }

        /// <summary>Checks a duration or amount that may be zero.</summary>
        /// <param name="value">Value entered in the draft.</param>
        /// <returns>True for finite, nonnegative values.</returns>
        private static bool Nonnegative(float value) => float.IsFinite(value) && value >= 0f;

        #endregion

        #endregion
    }
}
