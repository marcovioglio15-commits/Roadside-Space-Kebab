using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.AudioStudio
{
    /// <summary>Lists the FMOD events and playback settings the game looks up by key.</summary>
    [CreateAssetMenu(menuName = "Studio/Audio Preset", fileName = "AudioPreset")]
    public sealed class AudioPreset : ScriptableObject
    {
        #region Fields
        [Header("Metadata")]
        [Tooltip("Purpose of this audio setup.")]
        public string Description = "";
        [Tooltip("Version label displayed in Audio Studio.")]
        public string Version = "1.0.0";
        [Header("FMOD")]
        [Tooltip("Studio project or built-bank source.")]
        public AudioConnection Connection = new AudioConnection();
        [Tooltip("Playback switch, volume and default 3D distances for the scene.")]
        public AudioPlayback Playback = new AudioPlayback();
        [Tooltip("FMOD buses and starting mix levels for the menu volume controls.")]
        public AudioRouting Routing = new AudioRouting();
        [Header("Menu")]
        [Tooltip("Event keys for menu music, focus and confirmation sounds.")]
        public MenuAudioSettings Menu = new MenuAudioSettings();
        [Header("Music")]
        [Tooltip("Saved crossfade time for music contexts, in real seconds.")]
        [Range(0.01f, 10f)]
        public float MusicCrossfadeSeconds = 1.5f;
        [Tooltip("Music setups saved in the editor. Scene and menu components pick their tracks separately.")]
        public List<AudioMusic> Music = new List<AudioMusic>();
        [Header("Events")]
        [Tooltip("Events that items, interactions and menus can request by key.")]
        public List<AudioBinding> Events = new List<AudioBinding>();
        #endregion
    }
}
