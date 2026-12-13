using System.Collections.Generic;
using CatOnASkateboard.StudioIdentity;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Applies the shot's force and simulated degradation to accepted bodies.</summary>
    internal sealed class PlayerToolImpactForce
    {
        #region State

        private readonly List<IPlayerToolImpactTarget> interactions = new List<IPlayerToolImpactTarget>(4);
        private readonly HashSet<Rigidbody> pushed = new HashSet<Rigidbody>();

        #endregion

        #region Methods

        #region Contact

        /// <summary>Starts a hit and clears the bodies already affected by the previous one.</summary>
        internal void Begin() => pushed.Clear();

        /// <summary>Applies eligible force and damage once per Rigidbody, even if several colliders were hit.</summary>
        /// <param name="settings">Impulse and target filters selected by the weapon.</param>
        /// <param name="collider">Confirmed primary or nearby surface.</param>
        /// <param name="point">World point on that surface.</param>
        /// <param name="direction">Normalized shot direction or the outward direction for an area hit.</param>
        /// <param name="strength">Relative force after area falloff.</param>
        /// <param name="radial">Whether a nearby target already has an outward direction.</param>
        internal void Apply(PlayerToolImpactForceSettings settings, Collider collider, Vector3 point, Vector3 direction, float strength, bool radial)
        {
            // Skip triggers, duplicate bodies, and layers outside the force mask.
            Rigidbody body = collider != null ? collider.attachedRigidbody : null;
            if (body == null || collider.isTrigger || pushed.Contains(body)
                || settings.FilterLayers && (settings.Layers.value & (1 << collider.gameObject.layer)) == 0)
                return;
            // Kinematic held bodies can take degradation only when the settings allow it.
            bool carried = (settings.IgnoreCarriedObjects || body.isKinematic)
                && body.TryGetComponent(out IPlayerToolShotOwner ownership) && ownership.IsCarried;
            if (settings.IgnoreCarriedObjects && carried || body.isKinematic && (!carried || !settings.AffectImpactDegradation))
                return;
            if (settings.FilterFlags && !MatchesFlags(settings, collider.transform, body.transform)
                || settings.Interactions != PlayerToolImpactInteraction.None && !MatchesInteractions(settings.Interactions, collider.transform, body.transform))
                return;
            pushed.Add(body);
            float impulse = settings.Impulse * strength;
            if (settings.ExplosiveResponse)
                impulse = Burst(settings, body, direction, strength, radial);
            else if (!body.isKinematic)
                body.AddForceAtPosition(direction * impulse, point, ForceMode.Impulse);
            // Report the impulse with area falloff and the degradation multiplier applied.
            if (settings.AffectImpactDegradation && settings.DegradationImpulseMultiplier > 0f
                && body.TryGetComponent(out IPlayerToolImpactReceiver receiver))
                receiver.ReceiveToolImpact(impulse * settings.DegradationImpulseMultiplier);
        }

        /// <summary>Applies a burst in velocity units and measures its impact for degradation.</summary>
        /// <param name="settings">Burst speed, lift and tumble.</param>
        /// <param name="body">Body to launch if it is dynamic.</param>
        /// <param name="direction">Incoming shot or outward blast direction.</param>
        /// <param name="strength">Relative force after area falloff.</param>
        /// <param name="radial">Whether the launch must fan away from the impact centre.</param>
        /// <returns>The body's mass times the applied speed change.</returns>
        private static float Burst(PlayerToolImpactForceSettings settings, Rigidbody body, Vector3 direction, float strength, bool radial)
        {
            // Direct hits spread sideways with some bias in the shot direction.
            Vector3 horizontal = Vector3.ProjectOnPlane(direction, Vector3.up).normalized;
            if (!radial || horizontal.sqrMagnitude < 0.001f)
                horizontal = (Quaternion.AngleAxis(Random.Range(0f, 360f), Vector3.up) * Vector3.forward + horizontal * 0.4f).normalized;
            settings.SampleBurst(horizontal, strength, out Vector3 velocity, out Vector3 tumble);
            if (!body.isKinematic)
            {
                body.AddForce(velocity, ForceMode.VelocityChange);
                if (tumble.sqrMagnitude > 0f)
                    body.AddTorque(tumble, ForceMode.VelocityChange);
            }
            return body.mass * velocity.magnitude;
        }

        /// <summary>Looks for the required flags between the hit collider and its Rigidbody.</summary>
        /// <param name="settings">Flags and Any or All matching rule.</param>
        /// <param name="hit">Transform of the struck collider.</param>
        /// <param name="root">Transform that owns the attached Rigidbody.</param>
        /// <returns>True when an identity on the hit path matches the selected flags.</returns>
        private static bool MatchesFlags(PlayerToolImpactForceSettings settings, Transform hit, Transform root)
        {
            // Stop at the Rigidbody so a parent object cannot provide unrelated flags.
            for (Transform node = hit; node != null; node = node.parent)
            {
                if (node.TryGetComponent(out ObjectIdentity identity) && identity.Matches(settings.Flags, settings.FlagMatch))
                    return true;
                if (node == root)
                    break;
            }
            return false;
        }

        /// <summary>Looks for matching interaction types between the hit collider and its Rigidbody.</summary>
        /// <param name="mask">Interaction categories accepted by this weapon.</param>
        /// <param name="hit">Transform of the struck collider.</param>
        /// <param name="root">Transform that owns the attached Rigidbody.</param>
        /// <returns>True when a target on that body reports a matching interaction type.</returns>
        private bool MatchesInteractions(PlayerToolImpactInteraction mask, Transform hit, Transform root)
        {
            // Reuse the same component list for each part of the body.
            for (Transform node = hit; node != null; node = node.parent)
            {
                node.GetComponents(interactions);
                bool matches = false;
                foreach (IPlayerToolImpactTarget candidate in interactions)
                    if ((candidate.ImpactInteraction & mask) != 0)
                    {
                        matches = true;
                        break;
                    }
                interactions.Clear();
                if (matches || node == root)
                    return matches;
            }
            return false;
        }

        #endregion

        #endregion
    }
}
