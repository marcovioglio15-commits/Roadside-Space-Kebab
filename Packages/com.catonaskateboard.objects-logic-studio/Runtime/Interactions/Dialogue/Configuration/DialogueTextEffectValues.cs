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
