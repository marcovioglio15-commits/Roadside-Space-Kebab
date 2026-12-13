using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.AudioStudio
{
    /// <summary>Maps the menu volume controls to FMOD buses and their default levels.</summary>
    [Serializable]
    public sealed class AudioRouting
    {
        #region Fields
        [Header("Buses")]
        [Tooltip("Master FMOD bus path.")]
        public string MasterBus = "bus:/";
        [Tooltip("Sound-effects bus path.")]
        public string SfxBus = "bus:/SFX";
        [Tooltip("Music bus path.")]
        public string MusicBus = "bus:/Music";
        [Tooltip("Preset SFX bus level. The menu slider multiplies this value.")]
        [Range(0f, 1f)]
        public float SfxVolume = 1f;
        [Tooltip("Preset Music bus level. The menu slider multiplies this value.")]
        [Range(0f, 1f)]
        public float MusicVolume = 1f;
        #endregion
    }
}
