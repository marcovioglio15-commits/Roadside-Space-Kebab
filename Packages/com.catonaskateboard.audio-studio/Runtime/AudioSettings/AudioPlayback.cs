using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.AudioStudio
{
    /// <summary>Stores the preset's playback switch, volume and default 3D distances.</summary>
    [Serializable]
    public sealed class AudioPlayback
    {
        #region Fields
        [Header("Playback")]
        [Tooltip("Let gameplay and menu sounds play through the scene audio component.")]
        public bool Enabled = true;
        [Tooltip("Preset volume multiplier applied to the Master bus with the saved menu setting.")]
        [Range(0f, 1f)]
        public float MasterVolume = 1f;
        [Tooltip("Default distance in metres at which a 3D sound starts to get quieter.")]
        [Range(0f, 100f)]
        public float MinimumDistance = 8f;
        [Tooltip("Default distance in metres where a 3D sound reaches its far-volume limit.")]
        [Range(1f, 200f)]
        public float MaximumDistance = 45f;
        [Tooltip("Warn when gameplay asks for a key with no event assigned.")]
        public bool LogMissingEvents = true;
        #endregion
    }
}
