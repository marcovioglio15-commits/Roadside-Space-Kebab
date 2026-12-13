using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Selects the character voice used by a visible dialogue.</summary>
    public enum DialogueVoice { None, Hellfury, Mothman, Fishy }
    /// <summary>Plays the voice on a timer or as text appears.</summary>
    public enum DialogueAudioMode { Interval, Characters }
    /// <summary>Selects a sound for finishing the last page.</summary>
    public enum DialogueResultSound { None, OrderOK, OrderNO }

    /// <summary>Sets when dialogue plays its voice and final sound.</summary>
    [Serializable]
    public sealed class DialogueAudioSettings
    {
        #region Fields

        [Header("Dialogue Audio")]
        [Tooltip("Voice to play while the dialogue box is open.")]
        public DialogueVoice Voice;
        [Tooltip("Interval plays the voice on a timer. Characters plays it as letters appear and keeps Talk active during typing and voice playback.")]
        public DialogueAudioMode Mode = DialogueAudioMode.Characters;
        [Tooltip("Seconds between voice sounds in Interval mode.")]
        [Range(0.01f, 30f)]
        public float Interval = 3f;
        [Tooltip("Characters to type before playing the voice. Each page starts a new count. Spaces, tags, sprites and instant reveal stay silent.")]
        [Range(1, 120)]
        public int CharactersPerVoice = 1;
        [Tooltip("Skip new voice requests while the last sound is still playing.")]
        public bool PreventVoiceOverlap;
        [Tooltip("Sound played when you advance past the last page.")]
        public DialogueResultSound Completion;

        #endregion

        #region Methods
        #region Validation

        /// <summary>Checks the sound choices and settings used by the selected voice mode.</summary>
        /// <returns>True if the dialogue can use these audio settings.</returns>
        internal bool IsValid()
        {
            // The interval or character count matters only when a voice is selected.
            return Voice is >= DialogueVoice.None and <= DialogueVoice.Fishy
                && Mode is DialogueAudioMode.Interval or DialogueAudioMode.Characters
                && Completion is >= DialogueResultSound.None and <= DialogueResultSound.OrderNO
                && (Voice == DialogueVoice.None || (Mode == DialogueAudioMode.Characters
                    ? CharactersPerVoice > 0 : InteractionValues.Positive(Interval)));
        }

        #endregion
        #endregion
    }
}
