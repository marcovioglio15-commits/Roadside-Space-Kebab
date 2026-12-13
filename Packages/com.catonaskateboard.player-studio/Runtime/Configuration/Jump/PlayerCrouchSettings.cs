using System;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Sets crouch input, capsule size, camera movement, and clearance checks.</summary>
    [Serializable]
    public sealed class PlayerCrouchSettings
    {
        #region Fields

        [Header("Crouch")]
        [Tooltip("Use the Crouch Button action from the Input preset.")]
        public bool Enabled;
        [Tooltip("Press to switch between crouching and standing. Turn off to hold the button to crouch.")]
        public bool Toggle = true;
        [Tooltip("Crouched height as a fraction of standing height. The capsule must stay at least two radii tall.")]
        [Range(0.25f, 0.95f)]
        public float HeightRatio = 0.65f;
        [Tooltip("Movement speed while fully crouched, as a fraction of standing speed.")]
        [Range(0f, 1f)]
        public float SpeedMultiplier = 0.5f;
        [Tooltip("Seconds to change between standing and crouched height. Use 0 for an instant change.")]
        [Range(0f, 1f)]
        public float Transition = 0.18f;
        [Tooltip("Lower the camera with the capsule while crouching.")]
        public bool LowerCamera = true;
        [Tooltip("Allow jumping with the crouched capsule.")]
        public bool AllowJump;
        [Tooltip("Layers that can block standing up. The check skips triggers and the player's own colliders.")]
        public LayerMask ClearanceLayers = ~0;

        #endregion
        #region Methods
        #region Validation

        /// <summary>Checks size, speed, and timing when crouch is enabled.</summary>
        /// <param name="warning">Explains an invalid ratio or transition time.</param>
        /// <returns>True when crouch is disabled or its numeric settings are valid.</returns>
        public bool TryValidate(out string warning)
        {
            warning = string.Empty;
            if (Enabled && (!float.IsFinite(HeightRatio) || HeightRatio <= 0f || HeightRatio >= 1f
                || !float.IsFinite(SpeedMultiplier) || SpeedMultiplier < 0f || SpeedMultiplier > 1f
                || !float.IsFinite(Transition) || Transition < 0f))
                warning = "Crouch needs a height ratio between zero and one, a speed multiplier from zero to one and finite nonnegative transition time.";
            return warning.Length == 0;
        }

        #endregion
        #endregion
    }
}
