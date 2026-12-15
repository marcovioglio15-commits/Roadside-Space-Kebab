using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Chooses automatic ambience or a radio the player can use.</summary>
    public enum AmbientMode { Ambient, Radio }

    /// <summary>Sets the sound and listening distance for an ambient emitter.</summary>
    [Serializable]
    public sealed class AmbientSettings
    {
        #region Fields

        [Header("Ambient Sound")]
        [Tooltip("Ambient plays automatically. Radio lets the player cycle stations with a button.")]
        public AmbientMode Mode;
        [Tooltip("Audio Studio event to play in Ambient mode.")]
        public string Event = "amb_neonsign";
        [Tooltip("Distance in metres where the sound fades to silence, including a radio with centred sound.")]
        [Range(0.1f, 50f)]
        public float Radius = 6f;
        [Tooltip("Station list, start station and input settings for Radio mode.")]
        public RadioSettings Radio = new RadioSettings();

        #endregion

        #region Methods
        #region Validation

        /// <summary>Checks the listening range and the settings for the selected mode.</summary>
        /// <param name="warning">First missing or invalid setting.</param>
        /// <returns>True if the selected mode can try to play.</returns>
        public bool TryValidate(out string warning)
        {
            warning = "Choose a supported ambient mode and a positive finite listening radius.";
            if (Mode is not (AmbientMode.Ambient or AmbientMode.Radio) || !InteractionValues.Positive(Radius))
                return false;
            if (Mode == AmbientMode.Radio)
            {
                warning = "Configure radio channels.";
                return Radio != null && Radio.TryValidate(out warning);
            }
            // The audio adapter checks that the key exists when it loads the bank.
            warning = string.IsNullOrWhiteSpace(Event) ? "Select an ambient event." : string.Empty;
            return warning.Length == 0;
        }

        #endregion
        #endregion
    }
}
