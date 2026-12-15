using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.AudioStudio
{
    /// <summary>Stores a named music setup in the Audio Preset editor.</summary>
    [Serializable]
    public sealed class AudioMusic
    {
        #region Fields
        [Header("Identity")]
        [Tooltip("Unique name for this music setup.")]
        public string Context = "";
        [Tooltip("Mark this setup as enabled and include it in playback validation.")]
        public bool Enabled = true;
        [Header("Music")]
        [Tooltip("FMOD path for the selected music event.")]
        public string EventPath = "";
        [Tooltip("FMOD ID of the selected music event.")]
        public string EventGuid = "";
        [Tooltip("Bank containing the music event.")]
        public string Bank = "";
        [Tooltip("Music event volume.")]
        [Range(0f, 1f)]
        public float Volume = 1f;
        [Tooltip("Save whether playback should start when this music setup opens.")]
        public bool AutoStart = true;
        [Tooltip("Restart when the selected event changes.")]
        public bool RestartWhenPathChanges = true;
        [Tooltip("Save whether the track should stop when this setup is disabled.")]
        public bool StopWhenDisabled = true;
        #endregion
    }
}
