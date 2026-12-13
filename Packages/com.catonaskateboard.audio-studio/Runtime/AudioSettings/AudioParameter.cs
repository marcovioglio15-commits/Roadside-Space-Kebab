using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.AudioStudio
{
    /// <summary>Stores an FMOD parameter value to set when an event starts.</summary>
    [Serializable]
    public sealed class AudioParameter
    {
        #region Fields
        [Header("Parameter")]
        [Tooltip("Parameter name as it appears in FMOD Studio.")]
        public string Name = "";
        [Tooltip("Value set before the sound starts. Use the range defined in FMOD.")]
        public float Value = 0f;
        [Tooltip("Set this value on the FMOD system when enabled, or on this voice when cleared.")]
        public bool Global = false;
        #endregion
    }
}
