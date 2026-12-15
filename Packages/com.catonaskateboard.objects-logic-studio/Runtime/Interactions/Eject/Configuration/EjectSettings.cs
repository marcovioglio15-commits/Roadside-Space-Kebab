using System;
using CatOnASkateboard.StudioIdentity;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Chooses whether mass affects the launch vector.</summary>
    public enum EjectForceMode { Impulse, VelocityChange }

    /// <summary>Chooses a direct launch or a Black Hole pull followed by launch.</summary>
    public enum EjectBehavior { Impulse, BlackHole }

    /// <summary>Assigns an impulse to a group of identity flags.</summary>
    [Serializable]
    public sealed class EjectRule
    {
        #region Fields

        [Header("Ejected Objects")]
        [Tooltip("Flags to check on the contacted object or its parents. The first match sets the impulse.")]
        public ObjectFlag[] Flags = Array.Empty<ObjectFlag>();
        [Tooltip("Match any selected flag or require every selected flag.")]
        public ObjectFlagMatch Match;
        [Tooltip("Launch vector applied once to each matching Rigidbody.")]
        public Vector3 Impulse = new Vector3(0f, 5f, 0f);
        [Tooltip("Self uses the ejector's axes. World uses world axes.")]
        public Space Space = Space.Self;

        #endregion
    }

    /// <summary>Sets how Eject starts, moves bodies and handles them after launch.</summary>
    [Serializable]
    public sealed class EjectSettings
    {
        #region Fields

        [Header("Targeting")]
        [Tooltip("Range, aim and visibility checks for the Eject action.")]
        public TransferTargetSettings Target = new TransferTargetSettings();
        [Header("Before Ejection")]
        [Tooltip("Wait for a Trigger Animation before applying an impulse or starting Black Hole.")]
        public bool AnimateBeforeEject;
        [Tooltip("Use an animation from the scene. Turn off to use Trigger Animation on this object.")]
        public bool ExternalAnimation;
        [Tooltip("Saved scene ID of the selected animation.")]
        public string AnimationIdentity = string.Empty;
        [Tooltip("When the animation has Auto Return, wait for the full return including its delay.")]
        public bool WaitForAnimationReturn;
        [Tooltip("Hold the outward pose until Eject reaches the return point, then use the animation's return settings.")]
        public bool ForceAutoReturn;
        [Tooltip("Start Black Hole this percentage before the animation finishes. 25 starts at 75% progress.")]
        [Range(0f, 100f)]
        public float AnimationOverlap;
        [Tooltip("Start the forced return this percentage before the pull ends. Zero waits until the end.")]
        [Range(0f, 100f)]
        public float ReturnOverlap;
        [Header("Ejection")]
        [Tooltip("Impulse launches matching contacts. Black Hole pulls matching bodies to a collector first.")]
        public EjectBehavior Behavior;
        [Tooltip("Collector, attraction, launch and feedback settings for Black Hole.")]
        public BlackHoleSettings BlackHole = new BlackHoleSettings();
        [Tooltip("Launch this object's Rigidbody.")]
        public bool SelfEject;
        [Tooltip("Roll around the local forward axis until the object despawns or is disabled.")]
        public bool TeamRocketSpin;
        [Tooltip("Forward-axis rotation in degrees per second. Negative values reverse the spin.")]
        [Range(-2160f, 2160f)]
        public float SpinSpeed = 720f;
        [Tooltip("Take the launch vector from the triggering projectile or cursor shot.")]
        public bool UseBulletImpulse;
        [Tooltip("Scale the shot velocity used for launch. Impulse mode also uses the body's mass.")]
        [Range(0.001f, 10f)]
        public float BulletImpulseMultiplier = 0.1f;
        [Tooltip("Launch vector and space for Self Eject.")]
        public EjectRule SelfImpulse = new EjectRule();
        [Tooltip("Use a temporary physics profile for Self Eject and restore the original settings on disable.")]
        public bool TemporaryPhysics;
        [Tooltip("Mass, gravity, damping, constraints and surface response used until despawn or disable.")]
        public ReleaseSettings Physics = new ReleaseSettings();
        [Header("Contact")]
        [Tooltip("Include trigger colliders on the ejector and contacted objects.")]
        public bool IncludeTriggers;
        [Tooltip("Maximum surface separation accepted as direct contact, in metres.")]
        [Range(0f, 0.1f)]
        public float Tolerance = 0.005f;
        [Tooltip("Allow launch to release held objects and make eligible kinematic bodies dynamic.")]
        public bool ReleaseKinematic = true;
        [Tooltip("Impulse respects Rigidbody mass. Velocity Change adds the vector directly as velocity.")]
        public EjectForceMode Mode;
        [Tooltip("Launch rules in priority order. Each body uses its first matching rule.")]
        public EjectRule[] Rules = Array.Empty<EjectRule>();
        [Header("Temporary Collisions")]
        [Tooltip("Temporarily exclude selected collision layers on each successfully ejected body.")]
        public bool IgnoreCollisions;
        [Tooltip("Layers ejected bodies ignore during the grace period.")]
        public LayerMask IgnoredLayers;
        [Tooltip("Seconds to ignore the layers after launch. A new launch extends matching layer timers.")]
        [Range(0.01f, 5f)]
        public float IgnoreDuration = 0.5f;
        [Header("Despawn")]
        [Tooltip("Remove launched objects after a delay, even if the ejector is gone.")]
        public bool Despawn;
        [Tooltip("Seconds from the final launch to despawn. Pausing stops the timer.")]
        [Range(0.01f, 60f)]
        public float DespawnDelay = 5f;

        #endregion

        #region Methods

        #region Validation

        /// <summary>Checks targeting, animation and launch settings for the selected Eject mode.</summary>
        /// <param name="warning">Receives invalid targeting, flag groups or timing.</param>
        /// <returns>True when the selected mode and its settings pass.</returns>
        public bool TryValidate(out string warning)
        {
            // Check targeting and the saved scene animation link before mode-specific settings.
            warning = "Configure Eject targeting.";
            if (Target == null || !Target.TryValidate(out warning))
                return false;
            warning = "Select a scene Trigger Animation before enabling an external animation prerequisite.";
            if (AnimateBeforeEject && ExternalAnimation && string.IsNullOrEmpty(AnimationIdentity))
                return false;
            if (Behavior == EjectBehavior.BlackHole)
            {
                warning = "Animation overlap percentages must be finite and between 0 and 100.";
                if (AnimateBeforeEject && (!float.IsFinite(AnimationOverlap) || AnimationOverlap < 0f || AnimationOverlap > 100f
                    || ForceAutoReturn && !WaitForAnimationReturn && (!float.IsFinite(ReturnOverlap) || ReturnOverlap < 0f || ReturnOverlap > 100f)))
                    return false;
                warning = "Configure Black Hole settings and a supported force mode.";
                return BlackHole != null && Mode is (EjectForceMode.Impulse or EjectForceMode.VelocityChange)
                    && BlackHole.TryValidate(out warning) && ValidateLifetime(out warning);
            }
            if (Behavior != EjectBehavior.Impulse)
            {
                warning = "Choose a supported Eject behavior.";
                return false;
            }
            warning = "Assign the temporary physics settings for Self Eject.";
            if (SelfEject && TemporaryPhysics && (Physics == null || !Physics.TryValidate(out warning)))
                return false;
            // These checks apply only while Self Eject uses the relevant option.
            warning = "Set a nonzero Spin Speed for Team Rocket Spin.";
            if (SelfEject && TeamRocketSpin && (!float.IsFinite(SpinSpeed) || SpinSpeed == 0f))
                return false;
            warning = "Bullet Impulse Multiplier must be positive and finite.";
            if (SelfEject && UseBulletImpulse && !InteractionValues.Positive(BulletImpulseMultiplier))
                return false;
            warning = "Use a finite non-negative contact tolerance, a supported force mode and at least one impulse rule.";
            if (Mode is not (EjectForceMode.Impulse or EjectForceMode.VelocityChange)
                || !SelfEject && (!float.IsFinite(Tolerance) || Tolerance < 0f || Rules == null || Rules.Length == 0))
                return false;
            for (int index = 0; index < (SelfEject ? 1 : Rules.Length); index++)
            {
                if (SelfEject && UseBulletImpulse)
                    break;
                EjectRule rule = SelfEject ? SelfImpulse : Rules[index];
                warning = "Each Eject rule needs flags, a finite non-zero impulse, Any or All matching, and Self or World space.";
                if (rule == null || !InteractionValues.Finite(rule.Impulse) || rule.Impulse.sqrMagnitude <= 0f
                    || rule.Space is not (Space.Self or Space.World) || rule.Match is not (ObjectFlagMatch.Any or ObjectFlagMatch.All))
                    return false;
                if (!SelfEject && !ObjectFlagRules.TryValidate(rule.Flags, false, out warning))
                    return false;
            }
            return ValidateLifetime(out warning);
        }

        /// <summary>Checks the collision grace period and despawn delay used after launch.</summary>
        /// <param name="warning">Receives invalid collision layers or timing.</param>
        /// <returns>True when optional post-launch policies are usable.</returns>
        private bool ValidateLifetime(out string warning)
        {
            warning = IgnoreCollisions && (IgnoredLayers.value == 0 || !InteractionValues.Positive(IgnoreDuration))
                ? "Choose collision layers and a positive finite Ignore Duration."
                : Despawn && !InteractionValues.Positive(DespawnDelay) ? "Despawn Delay must be positive and finite." : string.Empty;
            return warning.Length == 0;
        }

        #endregion

        #endregion
    }
}
