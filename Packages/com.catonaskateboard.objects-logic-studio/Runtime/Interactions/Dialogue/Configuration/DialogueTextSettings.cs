using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Sets typing, color and letter effects for the pages of one entry.</summary>
    [Serializable]
    public sealed class DialogueTextSettings : DialogueTextEffectValues
    {
        #region Fields

        [Tooltip("Show one letter at a time. Press once to finish typing, then again to advance.")]
        public bool Typewriter;
        [Tooltip("Drop every letter into place.")]
        public bool Slam;
        [Tooltip("Shake all letters on the entry's pages.")]
        public bool Shake;
        [Tooltip("Move all letters in a wave.")]
        public bool Wave;
        [Tooltip("Bounce the text in short hops with a rest between jumps.")]
        public bool Jumpy;
        [Tooltip("Leave a translucent vertical echo that shivers behind each letter.")]
        public bool Tremble;
        [Tooltip("Briefly replace scattered letters with other letters from the font.")]
        public bool Glitch;
        [Tooltip("Fade letters in and out at different points in the cycle.")]
        public bool Ghost;
        [Tooltip("Add a soft halo that follows the text motion and can use its own color.")]
        public bool Highlight;
        [Tooltip("Move a low wriggle through the letters from left to right.")]
        public bool Crawl;
        [Tooltip("Cycle the colors of all letters.")]
        public bool Rainbow;
        [Tooltip("Rotate the text on each line by the selected angle.")]
        public bool Rotation;
        [Tooltip("Wait once before the first letter of each page, even when Typewriter is off.")]
        public bool Pause;
        [Tooltip("Apply the selected color to the whole entry. A local color or rainbow token can change it.")]
        public bool Tint;
        [Tooltip("Default text color and opacity for the entry.")]
        public Color DefaultColor = Color.white;
        [Tooltip("Named colors available to color tokens on each page.")]
        public DialogueNamedColor[] Colors = Array.Empty<DialogueNamedColor>();
        [Tooltip("Named effect settings available to text tokens on each page.")]
        public DialogueTextPresets Presets = new DialogueTextPresets();

        #endregion

        #region Methods

        #region Validation

        /// <summary>Checks entry defaults and named token presets before the pages are parsed.</summary>
        /// <param name="warning">First default or preset to fix.</param>
        /// <returns>True when all effect values can be used.</returns>
        public bool TryValidate(out string warning)
        {
            // A bare token may read defaults even when its effect is off for the entry.
            foreach (DialogueTextEffect effect in DialogueTextPresets.Categories)
                if (!TryValidate(effect, out warning))
                    return false;
            if (!DialogueNamedColors.ValidColor(DefaultColor))
            {
                warning = "Default Color channels must be finite and between zero and one.";
                return false;
            }
            return DialogueNamedColors.TryValidate(Colors, out warning) && (Presets == null || Presets.TryValidate(out warning));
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
