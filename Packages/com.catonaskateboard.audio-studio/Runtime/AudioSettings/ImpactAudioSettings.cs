using System;
using UnityEngine;

namespace CatOnASkateboard.AudioStudio
{
    /// <summary>Controls when a held or released item can play its collision sound.</summary>
    [Serializable]
    public sealed class ImpactAudioSettings
    {
        #region Fields

        [Header("Collision Audio")]
        [Tooltip("Play collision audio at or above the minimum impact speed.")]
        public bool Enabled = true;
        [Tooltip("Minimum closing speed in metres per second, measured along a contact normal.")]
        [Range(0f, 20f)]
        public float MinimumSpeed = 1.5f;
        [Tooltip("Minimum gameplay seconds between impact sounds from this item.")]
        [Range(0f, 2f)]
        public float Cooldown = 0.15f;

        #endregion

        #region Methods
        #region Validation

        /// <summary>Checks the speed and cooldown used when collision audio is enabled.</summary>
        /// <returns>True if audio is off or both values are finite and zero or higher.</returns>
        public bool IsValid()
        {
            return !Enabled || float.IsFinite(MinimumSpeed) && MinimumSpeed >= 0f
                && float.IsFinite(Cooldown) && Cooldown >= 0f;
        }

        #endregion
        #endregion
    }
}
