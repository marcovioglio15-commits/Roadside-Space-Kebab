using System;
using UnityEngine;

namespace CatOnASkateboard.AudioStudio
{
    /// <summary>Selects the tracks and button sounds requested by menu hosts.</summary>
    [Serializable]
    public sealed class MenuAudioSettings
    {
        #region Fields

        [Header("Main Menu")]
        [Tooltip("Play music while the main menu is visible.")]
        public bool Music;
        [Tooltip("Event key for the title track.")]
        public string MusicEvent = "mus_title";
        [Header("UI Feedback")]
        [Tooltip("Play a sound when the pointer or navigation moves focus to a menu control.")]
        public bool Hover;
        [Tooltip("Default event key for menu focus.")]
        public string HoverEvent = "ui_hover";
        [Tooltip("Play a sound when the player confirms a menu action.")]
        public bool Confirm;
        [Tooltip("Default event key for menu confirmation.")]
        public string ConfirmEvent = "ui_select";

        #endregion
    }
}
