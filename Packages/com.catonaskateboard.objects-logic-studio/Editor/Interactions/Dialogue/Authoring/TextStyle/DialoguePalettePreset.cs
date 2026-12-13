using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Saves named text colors that entries can import.</summary>
    [CreateAssetMenu(fileName = "SO_DialogueColors", menuName = "Objects Logic Studio/Dialogue Color Palette")]
    internal sealed class DialoguePalettePreset : ScriptableObject
    {
        #region Fields

        [Header("Text Colors")]
        [Tooltip("Colors and tag names copied into an entry by Import Palette.")]
        public DialogueNamedColor[] Colors = Array.Empty<DialogueNamedColor>();

        #endregion
    }
}
