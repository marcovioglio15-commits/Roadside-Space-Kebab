using System;
using UnityEngine;

namespace CatOnASkateboard.AudioStudio
{
    /// <summary>Selects catalog keys used by the main menu and menu feedback.</summary>
    [Serializable]
    public sealed class MenuAudioSettings
    {
        #region Fields

        [Header("Main Menu")]
        [Tooltip("Play background music while a main-menu host is visible.")]
        public bool Music;
        [Tooltip("Audio Studio event key used for main-menu background music.")]
        public string MusicEvent = "mus_title";
        [Header("UI Feedback")]
        [Tooltip("Play feedback on pointer entry or keyboard and controller selection.")]
        public bool Hover;
        [Tooltip("Audio Studio event key used for menu focus feedback.")]
        public string HoverEvent = "ui_hover";
        [Tooltip("Play feedback when a menu action is confirmed.")]
        public bool Confirm;
        [Tooltip("Audio Studio event key used for confirmed menu actions.")]
        public string ConfirmEvent = "ui_select";

        #endregion
    }
}
