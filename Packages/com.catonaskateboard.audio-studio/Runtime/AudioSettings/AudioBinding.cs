using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.AudioStudio
{
    /// <summary>Connects a gameplay sound key to an FMOD event and its playback settings.</summary>
    [Serializable]
    public sealed class AudioBinding
    {
        #region Fields
        [Header("Identity")]
        [Tooltip("Name that gameplay uses to ask for this sound. Use a unique key in this preset.")]
        public string Key = "";
        [Tooltip("Name shown in the Audio Studio event list.")]
        public string DisplayName = "";
        [Tooltip("When the game uses this sound.")]
        public string Description = "";
        [Header("FMOD Event")]
        [Tooltip("FMOD event path. Choose an event from the catalog to fill it.")]
        public string EventPath = "";
        [Tooltip("FMOD ID copied when you pick an event.")]
        public string EventGuid = "";
        [Tooltip("Event volume multiplier. One keeps the original level.")]
        [Range(0f, 1f)]
        public float Volume = 1f;
        [Tooltip("Event pitch multiplier. One keeps the original pitch.")]
        [Range(0.1f, 3f)]
        public float Pitch = 1f;
        [Tooltip("Play from the emitter's position in the scene. Turn this off for UI sounds or music.")]
        public bool Spatialize = true;
        [Tooltip("Use these distances in place of the preset defaults for this 3D event.")]
        public bool OverrideDistances = false;
        [Tooltip("Distance in metres where the event starts to get quieter.")]
        [Range(0f, 100f)]
        public float MinimumDistance = 8f;
        [Tooltip("Distance in metres where the FMOD rolloff reaches its far limit.")]
        [Range(1f, 200f)]
        public float MaximumDistance = 45f;
        [Tooltip("Allow one voice per emitter for this key. Requests with no emitter share one voice.")]
        public bool SingleInstance = false;
        [Tooltip("Pause this sound with gameplay. Turn it off for sounds you want to hear in the pause menu.")]
        public bool PauseWithGameplay = true;
        [Tooltip("Let one-shots finish across scene changes when FMOD banks are ready.")]
        public bool FinishOnSceneExit;
        [Header("Rate Limit")]
        [Tooltip("Limit starts for this key across all emitters.")]
        public bool LimitRate = false;
        [Tooltip("Maximum starts within the time window below.")]
        [Range(1, 128)]
        public int MaxPlays = 8;
        [Tooltip("Seconds over which to count starts. Uses real time for sounds that play through pause.")]
        [Range(0.01f, 10f)]
        public float WindowSeconds = 0.25f;
        [Header("Parameters")]
        [Tooltip("FMOD parameter values to set before playing this event.")]
        public List<AudioParameter> Parameters = new List<AudioParameter>();
        #endregion
    }
}
