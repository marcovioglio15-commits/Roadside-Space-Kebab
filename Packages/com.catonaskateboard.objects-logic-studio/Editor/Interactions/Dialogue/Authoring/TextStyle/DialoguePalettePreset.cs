using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Saves a reusable collection of named text effects and colors that entries can import.</summary>
    [CreateAssetMenu(fileName = "SO_DialogueTextPresets", menuName = "Objects Logic Studio/Dialogue Text Effect Presets")]
    internal sealed class DialoguePalettePreset : ScriptableObject
    {
        #region Fields

        [Header("Text Effect Presets")]
        [Tooltip("Colors and token names copied into an entry by Import Presets.")]
        public DialogueNamedColor[] Colors = Array.Empty<DialogueNamedColor>();
        [Tooltip("Named effects copied into an entry by Import Presets.")]
        public DialogueTextPresets Presets = new DialogueTextPresets();

        #endregion

        #region Methods

        /// <summary>Checks the reusable collection before saving or importing it.</summary>
        /// <param name="warning">First preset or color to fix.</param>
        /// <returns>True when the collection can be used by text tokens.</returns>
        internal bool TryValidate(out string warning) =>
            DialogueNamedColors.TryValidate(Colors, out warning) && (Presets == null || Presets.TryValidate(out warning));

        #endregion
    }
}
