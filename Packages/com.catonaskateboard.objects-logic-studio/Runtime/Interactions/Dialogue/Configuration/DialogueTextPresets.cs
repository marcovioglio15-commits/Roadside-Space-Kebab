using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Stores the named settings available to text tokens in each effect category.</summary>
    [Serializable]
    public sealed class DialogueTextPresets
    {
        #region State

        internal static readonly DialogueTextEffect[] Categories = (DialogueTextEffect[])Enum.GetValues(typeof(DialogueTextEffect));

        #endregion

        #region Fields

        [Tooltip("Named typewriter speeds and punctuation pauses.")]
        public DialogueNamedTextEffect[] Typewriter = Array.Empty<DialogueNamedTextEffect>();
        [Tooltip("Named letter drops for slam tokens.")]
        public DialogueNamedTextEffect[] Slam = Array.Empty<DialogueNamedTextEffect>();
        [Tooltip("Named shake amounts and rates.")]
        public DialogueNamedTextEffect[] Shake = Array.Empty<DialogueNamedTextEffect>();
        [Tooltip("Named wave amounts, rates and letter spacing.")]
        public DialogueNamedTextEffect[] Wave = Array.Empty<DialogueNamedTextEffect>();
        [Tooltip("Named rainbow speeds and color settings.")]
        public DialogueNamedTextEffect[] Rainbow = Array.Empty<DialogueNamedTextEffect>();
        [Tooltip("Named rotation angles.")]
        public DialogueNamedTextEffect[] Rotation = Array.Empty<DialogueNamedTextEffect>();
        [Tooltip("Named delays to insert before the following text.")]
        public DialogueNamedTextEffect[] Pause = Array.Empty<DialogueNamedTextEffect>();

        #endregion

        #region Methods

        #region Lookup

        /// <summary>Returns the named presets in the requested token category.</summary>
        /// <param name="effect">Category that reads the preset.</param>
        /// <returns>Presets for that category.</returns>
        internal DialogueNamedTextEffect[] For(DialogueTextEffect effect) => (effect switch
        {
            DialogueTextEffect.Typewriter => Typewriter,
            DialogueTextEffect.Slam => Slam,
            DialogueTextEffect.Shake => Shake,
            DialogueTextEffect.Wave => Wave,
            DialogueTextEffect.Rainbow => Rainbow,
            DialogueTextEffect.Rotation => Rotation,
            DialogueTextEffect.Pause => Pause,
            _ => null
        }) ?? Array.Empty<DialogueNamedTextEffect>();

        /// <summary>Resolves a token argument to values in its own effect category.</summary>
        /// <param name="effect">Category identified by the opening token.</param>
        /// <param name="name">Name inside the token.</param>
        /// <returns>Matching settings or null when the name is missing.</returns>
        internal DialogueNamedTextEffect Find(DialogueTextEffect effect, string name)
        {
            foreach (DialogueNamedTextEffect preset in For(effect))
                if (preset != null && string.Equals(preset.Name, name, StringComparison.OrdinalIgnoreCase))
                    return preset;
            return null;
        }

        #endregion

        #region Validation

        /// <summary>Checks names and settings before saving an entry or a reusable preset collection.</summary>
        /// <param name="warning">First category or preset to fix.</param>
        /// <returns>True when all presets can be read by text tokens.</returns>
        internal bool TryValidate(out string warning)
        {
            foreach (DialogueTextEffect effect in Categories)
            {
                HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (DialogueNamedTextEffect preset in For(effect))
                {
                    if (preset == null || !DialogueNamedColors.ValidName(preset.Name) || !names.Add(preset.Name)
                        || ((effect is DialogueTextEffect.Rotation or DialogueTextEffect.Pause)
                            && float.TryParse(preset.Name, NumberStyles.Float, CultureInfo.InvariantCulture, out _)))
                    {
                        warning = effect + " presets need unique names without outer spaces, brackets, slashes or equals signs. Rotation and Pause names cannot be numbers.";
                        return false;
                    }
                    if (!preset.TryValidate(effect, out warning))
                    {
                        warning = preset.Name + ": " + warning;
                        return false;
                    }
                }
            }
            warning = string.Empty;
            return true;
        }

        #endregion

        #endregion
    }
}
