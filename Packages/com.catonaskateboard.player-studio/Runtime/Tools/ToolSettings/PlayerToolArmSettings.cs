using System;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Sets the player tool arm, optional rotation lag, and idle animation.</summary>
    [Serializable]
    public sealed class PlayerToolArmSettings
    {
        #region Fields

        [Header("Player Arm")]
        [Tooltip("Use an existing tool arm in the player's hierarchy.")]
        public bool Enabled;
        [Tooltip("Path from Tools Hierarchy Root to the arm. Leave empty to use that root if it is a player child.")]
        public string Path = string.Empty;
        [Tooltip("Let the arm lag behind turns of its parent.")]
        public bool SmoothRotation;
        [Tooltip("How quickly the arm catches up with its parent's rotation. Higher values reduce the delay.")]
        [Range(1f, 40f)]
        public float RotationResponse = 14f;
        [Tooltip("Maximum rotation lag behind the parent, in degrees.")]
        [Range(0.1f, 30f)]
        public float MaximumRotationLag = 10f;
        [Tooltip("Loop the idle animation between use, reload, and switch animations.")]
        public bool IdleEnabled;
        [Tooltip("Idle tracks relative to the arm. Match the first and last poses for a smooth loop.")]
        public PlayerToolAnimationPreset Idle;

        #endregion

        #region Methods

        #region Validation

        /// <summary>Checks the arm path and any enabled smoothing or idle settings.</summary>
        /// <param name="warning">Receives a missing path, invalid motion value or invalid idle clip.</param>
        /// <returns>True when this arm configuration can be bound.</returns>
        public bool TryValidate(out string warning)
        {
            warning = string.Empty;
            if (!Enabled)
                return true;
            warning = "Assign an arm path and positive, finite rotation response and angular delay when smoothing is enabled.";
            if (Path == null || SmoothRotation && !ValidRotation(RotationResponse, MaximumRotationLag))
                return false;
            warning = "Assign a valid idle animation when arm idle is enabled.";
            if (IdleEnabled && (Idle == null || !Idle.TryValidate(out warning)))
                return false;
            warning = string.Empty;
            return true;
        }

        /// <summary>Checks the lag settings for the tool arm or additional weapon rack.</summary>
        /// <param name="response">Catch-up rate per second.</param>
        /// <param name="maximumLag">Maximum angular delay in degrees.</param>
        /// <returns>True when both values can be used by the follow filter.</returns>
        internal static bool ValidRotation(float response, float maximumLag)
        {
            return float.IsFinite(response) && response > 0f && float.IsFinite(maximumLag)
                && maximumLag > 0f && maximumLag <= 30f;
        }

        #endregion

        #endregion
    }
}
