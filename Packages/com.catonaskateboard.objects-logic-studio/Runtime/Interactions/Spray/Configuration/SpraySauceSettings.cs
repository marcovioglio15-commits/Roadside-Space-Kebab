using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Sets how the bottle sprays outside a weapon slot.</summary>
    public enum SprayEmissionMode { Hold, TimedBurst }

    /// <summary>Sets what another press does during a timed burst.</summary>
    public enum SprayRepeatPolicy { Ignore, ResetDuration, RepeatSqueeze, RepeatSqueezeAndReset }

    /// <summary>Places the nozzle relative to the bottle.</summary>
    [Serializable]
    public sealed class SprayNozzle
    {
        #region Fields
        [Header("Nozzle Pose")]
        [Tooltip("Nozzle position relative to the bottle. Edit it in Nozzle Layout.")]
        public Vector3 Position;
        [Tooltip("Nozzle rotation in local degrees. The blue Z axis points along the jet.")]
        public Vector3 Rotation;
        #endregion
        #region Methods
        /// <summary>Checks the pose before placing the preview handles or starting a spray.</summary>
        /// <returns>True for finite local position and rotation.</returns>
        public bool IsValid()
        {
            return InteractionValues.Finite(Position) && InteractionValues.Finite(Rotation);
        }
        #endregion
    }

    /// <summary>Sets how a bottle sprays and what its hits leave behind.</summary>
    [Serializable]
    public sealed class SpraySauceSettings
    {
        #region Fields
        [Header("Input")]
        [Tooltip("Hold sprays while pressed. Timed Burst sprays for a set time after any squeeze.")]
        public SprayEmissionMode Emission;
        [Tooltip("Seconds of spray per timed burst. Squeeze time is separate.")]
        [Range(0.05f, 30f)]
        public float BurstDuration = 1f;
        [Tooltip("Another press can reset the timer, squeeze again, do both, or be ignored.")]
        public SprayRepeatPolicy Repeat = SprayRepeatPolicy.Ignore;
        [Tooltip("Spray only while carrying the bottle. Turn off to use the Target checks.")]
        public bool HeldOnly = true;
        [Tooltip("How the player points at this bottle to trigger it from the scene.")]
        public TransferTargetSettings Target = new TransferTargetSettings();
        [Tooltip("How the bottle fires when equipped through Temporary Weapon.")]
        public SprayWeaponFire WeaponFire = new SprayWeaponFire();

        [Header("Nozzle")]
        [Tooltip("Where and in which direction the jet leaves the bottle.")]
        public SprayNozzle Nozzle = new SprayNozzle();
        [Tooltip("Drops emitted per second. Increase this to fill gaps in a fast jet.")]
        [Range(1f, 120f)]
        public float Rate = 50f;
        [Tooltip("Launch speed range in metres per second, before Launch Power.")]
        public Vector2 Speed = new Vector2(7f, 8f);
        [Tooltip("Multiplier on forward launch speed.")]
        [Range(0.1f, 5f)]
        public float LaunchPower = 1f;
        [Tooltip("Half the spray cone in degrees. Zero points every drop straight out of the nozzle.")]
        [Range(0f, 45f)]
        public float Spread = 1.5f;
        [Tooltip("Higher values make drops start with more similar speed, size, and direction. Zero draws them separately.")]
        [Range(0f, 1f)]
        public float Cohesion = 0.95f;
        [Tooltip("Maximum seconds a drop stays connected at full Cohesion.")]
        [Range(0.01f, 5f)]
        public float BreakupTime = 0.65f;
        [Tooltip("How much extra space the jet allows between drops before it splits.")]
        [Range(1f, 10f)]
        public float StretchLimit = 3f;
        [Tooltip("Smallest and largest drop radius in metres. This affects both the visible jet and the hit sweep.")]
        public Vector2 Radius = new Vector2(0.0065f, 0.0095f);
        [Tooltip("Drop mass in kilograms. Gravity fields use it when applying force.")]
        [Range(0.0001f, 0.1f)]
        public float Mass = 0.003f;
        [Tooltip("How quickly drops lose speed in flight.")]
        [Range(0f, 5f)]
        public float Damping = 0.1f;
        [Tooltip("Seconds before an airborne drop disappears.")]
        [Range(0.1f, 10f)]
        public float Lifetime = 3f;
        [Tooltip("Maximum distance in metres from each drop's launch point.")]
        [Range(0.25f, 50f)]
        public float MaximumRange = 8f;
        [Tooltip("How much nozzle movement carries into the drop. One adds the nozzle's full velocity.")]
        [Range(0f, 2f)]
        public float InheritVelocity = 1f;
        [Tooltip("Let gravity fields catch drops fired along the nozzle. Cursor-aimed drops follow their own path.")]
        public bool AllowGravitySuspension = true;
        [Tooltip("Renderer layers that can stop the jet.")]
        public LayerMask Layers = ~0;
        [Header("Capacity")]
        [Tooltip("Stop when Capacity runs out. Turning this off keeps the amount already used.")]
        public bool Limited;
        [Tooltip("Seconds of liquid in a fresh bottle. Squeezing alone uses none.")]
        [Range(0.1f, 120f)]
        public float Capacity = 10f;
        [Header("Surface")]
        [Tooltip("Leave sauce on the visible surface. A matching surface rule can also leave its own mark.")]
        public bool LeaveTrail = true;

        [Tooltip("Renderer layers that can keep sauce marks, including marks enabled by rules.")]
        public LayerMask DepositLayers = ~0;
        [Tooltip("Seconds between deposits while hitting the same renderer. Other hits still count toward exposure.")]
        [Range(0.01f, 1f)]
        public float DepositInterval = 0.08f;
        [Tooltip("Choose the jet colors and the way sauce looks after it lands.")]
        public SurfaceTrailSettings Trail = new SurfaceTrailSettings
        {
            Liquidity = 1f, Shape = SurfaceMarkShape.Rounded, DetectColors = false,
            Colors = new[] { new Color(0.58f, 0.11f, 0.075f), new Color(0.7f, 0.17f, 0.09f) },
            Patches = 1, Radius = new Vector2(0.025f, 0.045f), Scatter = 0.01f, SurfaceOffset = 0.00015f
        };
        [Tooltip("Allow a matching rule to change how an object looks after it gets wet.")]
        public bool ChangeAppearance;
        [Tooltip("First matching rule wins. Put specific flag filters before broader ones.")]
        public SpraySurfaceRule[] Rules = Array.Empty<SpraySurfaceRule>();
        [Header("Squeeze")]
        [Tooltip("Compress the bottle with Elastic Deformation. Timed Burst waits for the squeeze.")]
        public bool Squeeze = true;
        [Tooltip("Loop the spray sound while liquid leaves the nozzle.")]
        public bool FlowSound = true;
        [Tooltip("Play the squeeze sound when the bottle starts to compress.")]
        public bool SqueezeSound = true;
        [Tooltip("Local axis along which the bottle gets thinner.")]
        public Vector3 SqueezeAxis = Vector3.right;
        [Tooltip("Fraction of the bottle's size to compress along the squeeze axis.")]
        [Range(0f, 0.65f)]
        public float Compression = 0.025f;
        [Tooltip("Seconds to compress or release the bottle.")]
        [Range(0.01f, 2f)]
        public float SqueezeDuration = 0.15f;
        #endregion
        #region Methods
        #region Validation
        /// <summary>Checks the settings needed to run the selected spray modes.</summary>
        /// <param name="warning">First setting that needs a fix.</param>
        /// <returns>True when the bottle can use these settings.</returns>
        public bool TryValidate(out string warning)
        {
            warning = "Select a supported emission and repeat policy; a timed burst needs a positive duration.";
            if (Emission is not (SprayEmissionMode.Hold or SprayEmissionMode.TimedBurst)
                || Emission == SprayEmissionMode.TimedBurst && (!InteractionValues.Positive(BurstDuration)
                    || Repeat is not (SprayRepeatPolicy.Ignore or SprayRepeatPolicy.ResetDuration or SprayRepeatPolicy.RepeatSqueeze or SprayRepeatPolicy.RepeatSqueezeAndReset)))
                return false;
            warning = "Set a valid nozzle and positive rate (up to 120), radius, speed, launch power, mass and lifetime. Set the maximum range from 0.25 to 50 metres. A coherent jet needs positive breakup time and a stretch limit of at least one.";
            if (Nozzle == null || !InteractionValues.Finite(Nozzle.Position) || !InteractionValues.Finite(Nozzle.Rotation)
                || !InteractionValues.Positive(Rate) || Rate > 120f || !SurfaceValues.Range(Speed)
                || !InteractionValues.Positive(LaunchPower) || !float.IsFinite(Speed.y * LaunchPower)
                || !SurfaceValues.Range(Radius) || !InteractionValues.Positive(Mass) || !InteractionValues.Positive(Lifetime)
                || !float.IsFinite(MaximumRange) || MaximumRange < 0.25f || MaximumRange > 50f
                || !SurfaceValues.Nonnegative(Damping) || !SurfaceValues.Nonnegative(InheritVelocity)
                || !SurfaceValues.Nonnegative(Spread) || Spread > 89f || !SurfaceValues.Unit(Cohesion) || Layers.value == 0
                || Cohesion > 0f && (!InteractionValues.Positive(BreakupTime) || !float.IsFinite(StretchLimit) || StretchLimit < 1f))
                return false;
            warning = "Capacity must be positive; squeeze needs a nonzero axis, compression below 65 percent and a positive duration.";
            if (Limited && !InteractionValues.Positive(Capacity) || UsesDeposits && !InteractionValues.Positive(DepositInterval)
                || Squeeze && (!InteractionValues.Finite(SqueezeAxis) || SqueezeAxis.sqrMagnitude < 0.000001f
                    || !SurfaceValues.Nonnegative(Compression) || Compression > 0.65f || !InteractionValues.Positive(SqueezeDuration)))
                return false;
            warning = "Configure the liquid appearance and targeting settings.";
            if (Trail == null || !Trail.TryValidate(out warning, UsesDeposits) || !HeldOnly && (Target == null || !Target.TryValidate(out warning)))
                return false;
            warning = "Add at least one complete surface rule when appearance changes are enabled.";
            if (ChangeAppearance)
            {
                if (Rules == null || Rules.Length == 0)
                    return false;
                foreach (SpraySurfaceRule rule in Rules)
                    if (rule == null || !rule.TryValidate(out warning))
                        return false;
            }
            warning = string.Empty;
            return true;
        }
        #endregion
        #endregion
        #region Properties
        /// <summary>Whether the bottle or any enabled rule can leave a mark.</summary>
        public bool UsesDeposits
        {
            get
            {
                if (LeaveTrail)
                    return true;
                if (ChangeAppearance && Rules != null)
                    foreach (SpraySurfaceRule rule in Rules)
                        if (rule != null && rule.TrailMode != SprayTrailMode.Normal)
                            return true;
                return false;
            }
        }
        #endregion
    }
}
