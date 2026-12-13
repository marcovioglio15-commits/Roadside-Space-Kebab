using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Pairs a station name with the value sent to this radio's FMOD event.</summary>
    [Serializable]
    public sealed class RadioChannel
    {
        #region Fields

        [Tooltip("Name of this entry in the station list.")]
        public string Name = "Channel";
        [Tooltip("Zero turns the radio off. Values above zero select a station in FMOD.")]
        [Range(0f, 3f)]
        public float Value;

        #endregion
    }

    /// <summary>Sets the stations, sound and player input for one radio.</summary>
    [Serializable]
    public sealed class RadioSettings
    {
        #region Fields

        [Header("Radio")]
        [Tooltip("Keep background music playing. Turn this off to mute it while the radio is available, even on the OFF station.")]
        public bool SeparateBackgroundMusic = true;
        [Tooltip("Zero centres the sound. One pans it in 3D. Distance still changes the volume at zero.")]
        [Range(0f, 1f)]
        public float SpatialBlend = 0.65f;
        [Tooltip("Play a button click when the station value changes, including when it turns off.")]
        public bool ChannelSound = true;
        [Tooltip("FMOD parameter that picks the station. The current bank uses Channels, from 0 to 3.")]
        public string Parameter = "Channels";
        [Tooltip("Station index at the start of Play Mode. Zero is the first entry. Disabling the radio keeps the current station.")]
        [Range(0, 16)]
        public int InitialChannel = 1;
        [Tooltip("Stations in button-press order. The last entry wraps back to the first.")]
        public RadioChannel[] Channels =
        {
            new RadioChannel { Name = "OFF", Value = 0f },
            new RadioChannel { Name = "ONE", Value = 1f },
            new RadioChannel { Name = "TWO", Value = 2f },
            new RadioChannel { Name = "THREE", Value = 3f }
        };
        [Tooltip("How close the player must be and how they aim at the radio to change station.")]
        public TransferTargetSettings Target = new TransferTargetSettings();

        #endregion

        #region Methods
        #region Validation

        /// <summary>Checks station values and targeting before registering the radio for input.</summary>
        /// <param name="warning">First setting that needs a correction.</param>
        /// <returns>True if the radio can start and cycle stations.</returns>
        public bool TryValidate(out string warning)
        {
            warning = "Radio Spatial Blend must be finite and between zero and one.";
            if (!float.IsFinite(SpatialBlend) || SpatialBlend < 0f || SpatialBlend > 1f)
                return false;
            warning = "Choose a local radio parameter, one to seventeen named channels, and an initial entry from that list.";
            if (string.IsNullOrWhiteSpace(Parameter) || Channels == null || Channels.Length < 1 || Channels.Length > 17
                || InitialChannel < 0 || InitialChannel >= Channels.Length)
                return false;
            // Check each station before the button can select it.
            foreach (RadioChannel channel in Channels)
                if (channel == null || string.IsNullOrWhiteSpace(channel.Name) || !float.IsFinite(channel.Value) || channel.Value < 0f || channel.Value > 3f)
                    return false;
            warning = "Configure radio interaction targeting.";
            return Target != null && Target.TryValidate(out warning);
        }

        #endregion
        #endregion
    }
}
