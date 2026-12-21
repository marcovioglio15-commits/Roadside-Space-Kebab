using System;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Maps a reusable Tween Studio slot to one branch of a tool hierarchy.</summary>
    [Serializable]
    public struct PlayerTweenBinding
    {
        #region Fields

        [Tooltip("Slot declared by the Tween Preset.")]
        public string Slot;
        [Tooltip("Child path below the animated tool or arm. Empty uses that root.")]
        public string Path;

        #endregion
    }
}
