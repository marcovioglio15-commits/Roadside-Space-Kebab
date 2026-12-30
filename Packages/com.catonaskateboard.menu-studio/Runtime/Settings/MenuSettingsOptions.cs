using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.MenuStudio
{
    /// <summary>Chooses which Settings sections to build and where to save their values.</summary>
    [Serializable]
    public sealed class MenuSettingsOptions
    {
        #region Fields
        [Header("Persistence")]
        [Tooltip("Prefix for the saved settings. Use the same key on menus that should share preferences.")]
        public string PreferenceKey = "MenuStudio";
        [Header("Sections")]
        [Tooltip("Generate audio settings.")]
        public bool Audio = true;
        [Tooltip("Generate display settings.")]
        public bool Video = true;
        [Tooltip("Build the Controls tab with the preset's help text.")]
        public bool Controls = true;
        [Header("Audio")]
        [Tooltip("Apply Master volume to Unity's AudioListener. Clear this for a separate audio backend such as FMOD.")]
        public bool UseUnityAudioListener = true;
        [Tooltip("Radio prefab component that supplies the default station names to Audio settings.")]
        public MonoBehaviour DefaultRadioSource;
        [Header("Video")]
        [Tooltip("Let the player switch between fullscreen and windowed mode.")]
        public bool Fullscreen = true;
        [Tooltip("Let the player cycle through the display resolutions reported by Unity.")]
        public bool Resolution = true;
        [Tooltip("Let the player turn VSync on or off from Video Settings.")]
        public bool VSync = true;
        [Tooltip("Expose a frame-rate target when VSync is disabled.")]
        public bool FrameRate = true;
        [Tooltip("Frame rates the player can choose. Use -1 for the platform default.")]
        public List<int> FrameRates = new List<int> { 30, 60, 90, 120, 144, 240, -1 };
        #endregion
    }
}
