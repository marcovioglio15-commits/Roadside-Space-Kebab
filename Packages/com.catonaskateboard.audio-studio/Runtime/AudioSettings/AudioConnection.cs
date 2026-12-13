using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.AudioStudio
{
    /// <summary>Selects where Unity gets the FMOD project or built banks.</summary>
    [Serializable]
    public sealed class AudioConnection
    {
        #region Fields
        [Header("Source")]
        [Tooltip("Use an FMOD Studio project when enabled, or a built-bank folder when cleared.")]
        public bool UseStudioProject = true;
        [Tooltip("Path to the .fspro file. Use an absolute path or one relative to the Unity project.")]
        public string ProjectPath = "";
        [Tooltip("Folder with built banks. Use an absolute path or one relative to the Unity project.")]
        public string BankPath = "";
        [Tooltip("Enable if the bank folder has a subfolder for each platform.")]
        public bool BanksHavePlatforms = true;
        [Tooltip("Let the FMOD Unity integration load event banks at startup.")]
        public bool AutomaticBankLoading = true;
        #endregion
    }
}
