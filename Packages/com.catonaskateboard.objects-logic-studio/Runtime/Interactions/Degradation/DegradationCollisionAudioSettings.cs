using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Combines the counterpart types allowed to produce a dish clash.</summary>
    [Flags]
    public enum DegradationCollisionTargets { None = 0, SamePrefab = 1, SharedFlag = 2, DispenserPrefab = 4, DispenserFlag = 8, All = 15 }

    /// <summary>Configures collision cues that never replace the final degradation sound.</summary>
    [Serializable]
    public sealed class DegradationCollisionAudioSettings
    {
        #region Fields

        [Header("Collision Audio")]
        [Tooltip("Play sfx_dishclash on collisions that do not reach the final degradation step.")]
        public bool Enabled;
        [Tooltip("Also play when the collision does not count toward degradation, including impacts below its impulse threshold.")]
        public bool WithoutDegradation = true;
        [Tooltip("Require at least one selected prefab, flag or dispenser match. Disable to accept any solid counterpart.")]
        public bool FilterTargets = true;
        [Tooltip("Accepted alternatives. Shared Flag needs any common active identity flag. Dispenser matches use its supplied prefab.")]
        public DegradationCollisionTargets Targets = DegradationCollisionTargets.All;
        [Tooltip("Minimum closing speed in metres per second. Filters stationary contact noise independently of degradation impulse.")]
        [Range(0f, 10f)]
        public float MinimumSpeed = 0.1f;
        [Tooltip("Minimum scaled seconds between clashes on this object. Both sides of a shared collision use the same cooldown.")]
        [Range(0f, 2f)]
        public float Cooldown = 0.1f;

        #endregion

        #region Methods
        #region Validation

        /// <summary>Checks enabled collision filters without replacing their stored values.</summary>
        /// <param name="warning">Receives an invalid speed, cooldown or counterpart selection.</param>
        /// <returns>True when disabled or ready for collision playback.</returns>
        internal bool TryValidate(out string warning)
        {
            // Inactive options retain their values until they are enabled again.
            warning = "Collision audio needs finite non-negative speed and cooldown, and at least one supported target when filtering.";
            if (Enabled && (!float.IsFinite(MinimumSpeed) || MinimumSpeed < 0f || !float.IsFinite(Cooldown) || Cooldown < 0f
                || FilterTargets && (Targets == DegradationCollisionTargets.None || (Targets & ~DegradationCollisionTargets.All) != 0)))
                return false;
            warning = string.Empty;
            return true;
        }

        #endregion
        #endregion
    }
}
