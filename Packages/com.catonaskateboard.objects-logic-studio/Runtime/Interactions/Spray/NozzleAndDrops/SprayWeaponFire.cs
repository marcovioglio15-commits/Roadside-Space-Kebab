using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Chooses between tap-or-hold fire and a stream that starts on press.</summary>
    public enum SprayWeaponFireMode { TapOrHold, Continuous }

    /// <summary>Sets the fire timing and aim path of an equipped bottle.</summary>
    [Serializable]
    public sealed class SprayWeaponFire
    {
        #region Fields

        [Header("Weapon Fire")]
        [Tooltip("Tap Or Hold fires on a quick release or streams on a hold. Continuous streams from the first press.")]
        public SprayWeaponFireMode Mode;

        [Tooltip("Seconds to hold before streaming. Release sooner for one burst.")]
        [Range(0.03f, 1f)]
        public float HoldThreshold = 0.2f;

        [Tooltip("Seconds of spray after a quick release.")]
        [Range(0.02f, 2f)]
        public float BurstDuration = 0.16f;

        [Tooltip("Stop the stream at Maximum Duration, even while the button stays held.")]
        public bool LimitContinuous;

        [Tooltip("Seconds of spray allowed per held press.")]
        [Range(0.1f, 30f)]
        public float MaximumDuration = 3f;

        [Tooltip("Use gravity for cursor-aimed drops. Turn off for a straight aimed shot.")]
        public bool Arc = true;

        [Tooltip("Seconds for an aimed drop to reach the target. More time gives a higher arc.")]
        [Range(0.08f, 2f)]
        public float ArcDuration = 0.6f;

        #endregion
        #region Methods
        #region Validation And Flight

        /// <summary>Checks the timings used by this fire mode.</summary>
        /// <param name="lifetime">Seconds before a drop expires.</param>
        /// <returns>True if the active timings are positive and the arc fits before expiry.</returns>
        internal bool IsValid(float lifetime)
        {
            return Mode is (SprayWeaponFireMode.TapOrHold or SprayWeaponFireMode.Continuous)
                && (Mode == SprayWeaponFireMode.Continuous || InteractionValues.Positive(HoldThreshold) && InteractionValues.Positive(BurstDuration))
                && (!LimitContinuous || InteractionValues.Positive(MaximumDuration))
                && (!Arc || InteractionValues.Positive(ArcDuration) && ArcDuration < lifetime);
        }

        /// <summary>Finds the speed and direction needed to reach the aim point.</summary>
        /// <param name="delta">Displacement from the outlet to the aim point.</param>
        /// <param name="speed">Straight shot speed used when Arc is disabled.</param>
        /// <param name="lifetime">Maximum time the droplet can spend in flight.</param>
        /// <param name="age">Time already due for this drop in the current physics step.</param>
        /// <returns>World launch velocity for the selected trajectory.</returns>
        internal Vector3 Velocity(Vector3 delta, float speed, float lifetime, float age)
        {
            float step = Time.fixedDeltaTime;
            if (!Arc)
                return delta.normalized * Mathf.Max(speed, delta.magnitude / Mathf.Max(step, lifetime - step));

            Vector3 offset = GravityOffset(lifetime, age, out float duration);
            return (delta - offset) / duration;
        }

        /// <summary>Finds how far gravity moves the drop so the bottle and shot can aim above the target.</summary>
        /// <param name="lifetime">Maximum time the droplet can spend in flight.</param>
        /// <param name="age">Partial step integrated before the first full physics step.</param>
        /// <param name="duration">Receives the total flight time.</param>
        /// <returns>World displacement added by gravity before impact.</returns>
        internal Vector3 GravityOffset(float lifetime, float age, out float duration)
        {
            duration = 0f;
            if (!Arc)
                return Vector3.zero;

            // Count the partial launch step separately from the full PhysX steps.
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

