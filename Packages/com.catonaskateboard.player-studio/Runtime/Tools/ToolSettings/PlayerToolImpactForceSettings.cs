using System;
using CatOnASkateboard.StudioIdentity;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Lists target interaction types used by the tool's impact filter.</summary>
    [Flags]
    public enum PlayerToolImpactInteraction
    {
        None = 0,
        Grab = 1 << 0,
        Drop = 1 << 1,
        Throw = 1 << 2,
        Dispenser = 1 << 3,
        Container = 1 << 4,
        TriggerAnimation = 1 << 5,
        Eject = 1 << 6,
        Hover = 1 << 7,
        ModifyByContact = 1 << 8,
        Dialogue = 1 << 9,
        Outline = 1 << 10,
        Unlock = 1 << 11,
        AssemblyStation = 1 << 12,
        AssemblyProduct = 1 << 13,
        SpawnManagement = 1 << 14,
        Slice = 1 << 15,
        PlayAmbient = 1 << 16,
        AvailableOrders = 1 << 17,
        ObjectDegradation = 1 << 18,
        GravityGenerator = 1 << 19,
        ElasticDeformation = 1 << 20,
        DirtTrail = 1 << 21,
        SpraySauce = 1 << 22,
        Deathbox = 1 << 23,
        PresenceCap = 1 << 24,
        All = (1 << 25) - 1
    }

    /// <summary>Sets push, burst, degradation, and loose-piece effects for accepted hits.</summary>
    [Serializable]
    public sealed class PlayerToolImpactForceSettings
    {
        #region Fields

        [Header("Simulated Impact Force")]
        [Tooltip("Enable simulated hit effects for cursor shots and projectiles.")]
        public bool Enabled;
        [Tooltip("Give bodies the same change in speed, lift, and spin regardless of mass.")]
        public bool ExplosiveResponse;
        [Tooltip("Strength of the push in newton-seconds. Heavier objects move less.")]
        [Range(0.01f, 30f)]
        public float Impulse = 1.2f;
        [Tooltip("Horizontal speed in metres per second at the center of the blast.")]
        [Range(0.1f, 16f)]
        public float BurstSpeed = 4.8f;
        [Tooltip("Upward speed in metres per second at the center of the blast.")]
        [Range(0f, 10f)]
        public float BurstLift = 2.8f;
        [Tooltip("Spinning speed in radians per second at the center of the blast.")]
        [Range(0f, 30f)]
        public float BurstSpin = 12f;
        [Tooltip("Send the hit to Object Degradation. Its threshold and cooldown still apply.")]
        public bool AffectImpactDegradation;
        [Tooltip("Scale the impulse reported to Object Degradation. Use 0 to report no damage.")]
        [Range(0f, 100f)]
        public float DegradationImpulseMultiplier = 50f;
        [Tooltip("Launch loose pieces after a Slice step. Pieces transferred to the carry slot stay held.")]
        public bool SliceShattering;
        [Tooltip("Multiplier for how far loose Slice pieces fly.")]
        [Range(0.001f, 4f)]
        public float SliceDistanceMultiplier = 1f;
        [Tooltip("Protect held objects from push, degradation, and loose-piece launch.")]
        public bool IgnoreCarriedObjects = true;
        [Tooltip("Limit these impact effects to the selected collider layers.")]
        public bool FilterLayers;
        [Tooltip("Layers that can receive impact effects after the shot hits.")]
        public LayerMask Layers = ~0;
        [Tooltip("Target needs one of these interaction types. None skips this filter.")]
        public PlayerToolImpactInteraction Interactions;
        [Tooltip("Also check the target's current Object Identity flags.")]
        public bool FilterFlags;
        [Tooltip("Flags to look for on the object hit by the shot.")]
        public ObjectFlag[] Flags = Array.Empty<ObjectFlag>();
        [Tooltip("Any needs one selected flag. All needs every selected flag.")]
        public ObjectFlagMatch FlagMatch;

        #endregion

        #region Methods

        #region Burst

        /// <summary>Calculates launch speed and spin for hit bodies and loose Slice pieces.</summary>
        /// <param name="horizontal">Normalized world direction along the ground.</param>
        /// <param name="strength">Multiplier from distance falloff or the caller.</param>
        /// <param name="velocity">World velocity change.</param>
        /// <param name="tumble">World angular velocity change.</param>
        public void SampleBurst(Vector3 horizontal, float strength, out Vector3 velocity, out Vector3 tumble)
        {
            // Vary lift and spin so nearby pieces do not follow the same path.
            velocity = (horizontal * BurstSpeed + Vector3.up * (BurstLift * UnityEngine.Random.Range(0.85f, 1.15f))) * strength;
            tumble = BurstSpin > 0f ? UnityEngine.Random.onUnitSphere * (BurstSpin * strength) : Vector3.zero;
        }

        #endregion

        #region Validation

        /// <summary>Checks the enabled response options and target filters.</summary>
        /// <param name="warning">Receives the first invalid impulse or filter.</param>
        /// <returns>True when the settings can be used by a weapon.</returns>
        internal bool TryValidate(out string warning)
        {
            warning = string.Empty;
            if (!Enabled)
                return true;
            if ((ExplosiveResponse || SliceShattering) && (!float.IsFinite(BurstSpeed) || BurstSpeed is < 0.1f or > 16f
                || !float.IsFinite(BurstLift) || BurstLift is < 0f or > 10f || !float.IsFinite(BurstSpin) || BurstSpin is < 0f or > 30f))
                warning = "Set burst speed from 0.1 to 16, lift from 0 to 10 and spin from 0 to 30.";
            else if (SliceShattering && (!float.IsFinite(SliceDistanceMultiplier) || SliceDistanceMultiplier is < 0.001f or > 4f))
                warning = "Set Slice Distance Multiplier from 0.001 to 4.";
            else if (AffectImpactDegradation && (!float.IsFinite(DegradationImpulseMultiplier) || DegradationImpulseMultiplier is < 0f or > 100f))
                warning = "Set Degradation Impulse Multiplier from 0 to 100.";
            else if (!ExplosiveResponse && (!float.IsFinite(Impulse) || Impulse <= 0f))
                warning = "Simulated impact force needs a positive finite impulse.";
            // An enabled filter needs at least one valid target choice.
            else if (FilterLayers && Layers.value == 0)
                warning = "Select at least one layer for simulated impact force.";
            else if (Interactions != (PlayerToolImpactInteraction)(-1) && (Interactions & ~PlayerToolImpactInteraction.All) != 0)
                warning = "Select supported interactions for simulated impact force.";
            else if (FilterFlags)
            {
                if (FlagMatch is ObjectFlagMatch.Any or ObjectFlagMatch.All)
                    return ObjectFlagRules.TryValidate(Flags, false, out warning);
                warning = "Select a supported flag match for simulated impact force.";
            }
            return warning.Length == 0;
        }

        #endregion

        #endregion
    }
}
