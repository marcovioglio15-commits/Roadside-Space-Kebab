using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Chooses pressure-sensitive fire or an immediate stream while the button is held.</summary>
    public enum SprayWeaponFireMode { TapOrHold, Continuous }

    /// <summary>Controls sauce shots while a Temporary Weapon owns the bottle.</summary>
    [Serializable]
    public sealed class SprayWeaponFire
    {
        #region Fields

        [Header("Weapon Fire")]
        [Tooltip("Tap Or Hold fires a burst on a short press. Continuous starts as soon as the button is pressed.")]
        public SprayWeaponFireMode Mode;

        [Tooltip("Release sooner for a single burst. Hold this long to start continuous fire.")]
        [Range(0.03f, 1f)]
        public float HoldThreshold = 0.2f;

        [Tooltip("Emission time in seconds for one short press.")]
        [Range(0.02f, 2f)]
        public float BurstDuration = 0.16f;

        [Tooltip("Stop a held stream after a maximum duration.")]
        public bool LimitContinuous;

        [Tooltip("Maximum emission time in seconds per held press.")]
        [Range(0.1f, 30f)]
        public float MaximumDuration = 3f;

        [Tooltip("Curve auto-aimed droplets toward the cursor using scene gravity.")]
        public bool Arc = true;

        [Tooltip("Flight time in seconds for an aimed arc. Longer flights give taller arcs.")]
        [Range(0.08f, 2f)]
        public float ArcDuration = 0.6f;

        #endregion
        #region Methods
        #region Validation And Flight

        /// <summary>Checks the weapon's emission timings and optional arc.</summary>
        /// <param name="lifetime">Maximum airborne lifetime of the spray samples.</param>
        /// <returns>True when the selected modes have positive and reachable timings.</returns>
        internal bool IsValid(float lifetime)
        {
            // An arc must reach its destination before the sample returns to the pool.
            return Mode is (SprayWeaponFireMode.TapOrHold or SprayWeaponFireMode.Continuous)
                && (Mode == SprayWeaponFireMode.Continuous || InteractionValues.Positive(HoldThreshold) && InteractionValues.Positive(BurstDuration))
                && (!LimitContinuous || InteractionValues.Positive(MaximumDuration))
                && (!Arc || InteractionValues.Positive(ArcDuration) && ArcDuration < lifetime);
        }

        /// <summary>Calculates a velocity that follows gravity and terminates at the cursor point.</summary>
        /// <param name="delta">Displacement from the outlet to the aim point.</param>
        /// <param name="speed">Straight shot speed used when Arc is disabled.</param>
        /// <param name="lifetime">Maximum time the droplet can spend in flight.</param>
        /// <param name="age">Partial step integrated before the first full physics step.</param>
        /// <returns>World launch velocity for the selected trajectory.</returns>
        internal Vector3 Velocity(Vector3 delta, float speed, float lifetime, float age)
        {
            float step = Time.fixedDeltaTime;
            if (!Arc)
                return delta.normalized * Mathf.Max(speed, delta.magnitude / Mathf.Max(step, lifetime - step));

            Vector3 offset = GravityOffset(lifetime, age, out float duration);
            return (delta - offset) / duration;
        }

        /// <summary>Compensates for gravity in both the held pose and the actual launch.</summary>
        /// <param name="lifetime">Maximum time the droplet can spend in flight.</param>
        /// <param name="age">Partial step integrated before the first full physics step.</param>
        /// <param name="duration">Receives the total flight time.</param>
        /// <returns>World displacement added by gravity before impact.</returns>
        internal Vector3 GravityOffset(float lifetime, float age, out float duration)
        {
            duration = 0f;
            if (!Arc)
                return Vector3.zero;

            // PhysX applies gravity before advancing position. Keep the fractional first step explicit.
            float step = Time.fixedDeltaTime;
            float steps = Mathf.Round((ArcDuration - age) / step);
            float full = Mathf.Max(1f, Mathf.Min(steps, Mathf.Floor((lifetime - step - age) / step))) * step;
            duration = full + age;
            float gravityTime = age * (0.5f * age + full) + 0.5f * full * (full + step);
            return Physics.gravity * gravityTime;
        }

        #endregion
        #endregion
    }
}

