using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Sets typing, color and letter effects for the pages of one entry.</summary>
    [Serializable]
    public sealed class DialogueTextSettings
    {
        #region Fields

        [Header("Text Reveal")]
        [Tooltip("Show one letter at a time. Press once to finish typing, then again to advance.")]
        public bool Typewriter;
        [Tooltip("Letters per game second. Speed tags can change the pace within a page.")]
        [Range(1f, 120f)]
        public float LettersPerSecond = 35f;
        [Tooltip("Extra seconds to wait after punctuation.")]
        [Range(0f, 1f)]
        public float PunctuationPause = 0.12f;
        [Header("Letter Arrival")]
        [Tooltip("Drop every letter into place. Slam tags can also apply the effect to selected words.")]
        public bool Slam;
        [Tooltip("Size of a falling letter before it lands. One is normal size.")]
        [Range(1f, 5f)]
        public float SlamScale = 2.5f;
        [Tooltip("How high the fall starts, in letter heights.")]
        [Range(0f, 3f)]
        public float SlamHeight = 0.75f;
        [Tooltip("Game seconds for each letter to fall into place.")]
        [Range(0.01f, 1f)]
        public float SlamDuration = 0.15f;
        [Header("Word Effects")]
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
        [Tooltip("Rainbow color cycles per game second.")]
        [Range(0.1f, 5f)]
        public float RainbowRate = 0.4f;
        [Tooltip("Counterclockwise angle used when a rotate tag has no angle of its own.")]
        [Range(-180f, 180f)]
        public float RotationDegrees = 15f;
        [Header("Text Colors")]
        [Tooltip("Named colors available to tags on each page of this entry.")]
        public DialogueNamedColor[] Colors = Array.Empty<DialogueNamedColor>();

        #endregion

        #region Methods

        #region Validation

        /// <summary>Checks typing speed, effect amounts and the palette before text is parsed.</summary>
        /// <param name="warning">First text effect or palette entry to fix.</param>
        /// <returns>True if the text effects and named colors can be used.</returns>
        public bool TryValidate(out string warning)
        {
            // Text tags can use these values on any page in the entry.
            warning = "Use finite text effect values, positive speeds, and a slam scale of at least one.";
            if (!InteractionValues.Positive(LettersPerSecond) || !float.IsFinite(PunctuationPause) || PunctuationPause < 0f
                || !float.IsFinite(SlamScale) || SlamScale < 1f || !float.IsFinite(SlamHeight) || SlamHeight < 0f
                || !InteractionValues.Positive(SlamDuration) || !float.IsFinite(ShakeAmount) || ShakeAmount < 0f
                || !InteractionValues.Positive(ShakeRate) || !float.IsFinite(WaveAmount) || WaveAmount < 0f
                || !InteractionValues.Positive(WaveRate) || !InteractionValues.Positive(RainbowRate))
                return false;
            if (!float.IsFinite(RotationDegrees) || RotationDegrees < -180f || RotationDegrees > 180f)
            {
                warning = "Rotation Degrees must be finite and between -180 and 180.";
                return false;
            }
            return DialogueNamedColors.TryValidate(Colors, out warning);
        }

        #endregion

        #endregion
    }

    /// <summary>Sets how the dialogue box fades and where it shows the speaker.</summary>
    [Serializable]
    public sealed class DialogueBoxSettings
    {
        #region Fields

        [Header("Dialogue Box")]
        [Tooltip("Game seconds to show the dialogue box. Zero shows it at once.")]
        [Range(0f, 2f)]
        public float FadeIn;
        [Tooltip("Game seconds to hide the dialogue box. Zero hides it at once.")]
        [Range(0f, 2f)]
        public float FadeOut;
        [Tooltip("Speaker position above the box. Zero is left, 0.5 is center and one is right.")]
        [Range(0f, 1f)]
        public float SpeakerPosition = 0.5f;

        #endregion

        #region Methods

        #region Validation

        /// <summary>Checks fade times and speaker position for the HUD.</summary>
        /// <param name="warning">Invalid fade or speaker position, or an empty string when valid.</param>
        /// <returns>True if the HUD can use this box setup.</returns>
        internal bool TryValidate(out string warning)
        {
            warning = "Dialogue box fade times must be finite and nonnegative.";
            if (!float.IsFinite(FadeIn) || FadeIn < 0f || !float.IsFinite(FadeOut) || FadeOut < 0f)
                return false;
            if (!float.IsFinite(SpeakerPosition) || SpeakerPosition < 0f || SpeakerPosition > 1f)
            {
                warning = "Speaker Position must be between zero and one.";
                return false;
            }
            warning = string.Empty;
            return true;
        }

        #endregion

        #endregion
    }
}
