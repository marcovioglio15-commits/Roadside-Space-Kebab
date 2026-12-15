using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Lists target matches that can trigger a dish clash.</summary>
    [Flags]
    public enum DegradationCollisionTargets { None = 0, SamePrefab = 1, SharedFlag = 2, DispenserPrefab = 4, DispenserFlag = 8, All = 15 }

    /// <summary>Sets when contacts play dish clashes before the last degradation step.</summary>
    [Serializable]
    public sealed class DegradationCollisionAudioSettings
    {
        #region Fields

        [Header("Collision Audio")]
        [Tooltip("Play a dish clash on eligible contacts before the last step.")]
        public bool Enabled;
        [Tooltip("Allow a clash even when the hit is too weak to count toward degradation.")]
        public bool WithoutDegradation = true;
        [Tooltip("Require at least one match below. Turn off to allow any solid target.")]
        public bool FilterTargets = true;
        [Tooltip("Matches to accept. Shared Flag checks active flags. Dispenser options check its current supply.")]
        public DegradationCollisionTargets Targets = DegradationCollisionTargets.All;
        [Tooltip("Minimum speed into the contact for a clash, in metres per second.")]
        [Range(0f, 10f)]
        public float MinimumSpeed = 0.1f;
        [Tooltip("Minimum scaled seconds between clashes. Both dishes share a single sound for their contact.")]
        [Range(0f, 2f)]
        public float Cooldown = 0.1f;

        #endregion

        #region Methods
        #region Validation

        /// <summary>Checks the enabled sound's speed, cooldown, and target options.</summary>
        /// <param name="warning">Explains invalid timing or target settings.</param>
        /// <returns>True when clash audio is off or its settings can be used.</returns>
        internal bool TryValidate(out string warning)
        {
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
