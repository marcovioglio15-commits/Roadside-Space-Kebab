using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Calculates floating movement from the gravity fields that affect the player.</summary>
    internal sealed class PlayerFloatingMotion
    {
        #region State

        /// <summary>Stores an active field, its settings, and any force time still left.</summary>
        private sealed class Lease
        {
            internal readonly Object Owner;
            internal readonly PlayerFloatSettings Settings;
            internal readonly Vector3 Force;
            internal float Remaining;

            #region Methods

            /// <summary>Records a suspension when a new field starts affecting the player.</summary>
            /// <param name="owner">Field or pulse that will release the suspension.</param>
            /// <param name="settings">Floating settings supplied by the field.</param>
            /// <param name="force">Scaled world force sampled when suspension starts.</param>
            /// <param name="duration">Seconds left to apply a sustained force.</param>
            internal Lease(Object owner, PlayerFloatSettings settings, Vector3 force, float duration)
            {
                Owner = owner;
                Settings = settings;
                Force = force;
                Remaining = duration;
            }

            #endregion
        }

        private readonly List<Lease> leases = new List<Lease>();
        private Vector3 velocity;

        #endregion
        #region Properties

        /// <summary>Whether any active field keeps the player floating.</summary>
        internal bool Active => leases.Count > 0;
        /// <summary>Current velocity after forces and collision response.</summary>
        internal Vector3 Velocity => velocity;
        /// <summary>Floating controls and limits from the newest active field.</summary>
        internal PlayerFloatSettings Settings => Active ? leases[leases.Count - 1].Settings : null;

        #endregion
        #region Methods
        #region Ownership

        /// <summary>Adds a suspension and carries walking velocity only when floating first begins.</summary>
        /// <param name="owner">Field or pulse starting the suspension.</param>
        /// <param name="settings">Checked floating settings for that source.</param>
        /// <param name="initial">Velocity achieved by the last controller move.</param>
        /// <param name="force">World impulse or acceleration, before the player multiplier.</param>
        /// <param name="duration">Zero for an impulse, otherwise sustained-force seconds.</param>
        /// <returns>True when this source was added.</returns>
        internal bool Acquire(Object owner, PlayerFloatSettings settings, Vector3 initial, Vector3 force, float duration)
        {
            foreach (Lease lease in leases)
                if (lease.Owner == owner)
                    return false;
            // Later fields add their effects to the current floating velocity.
            if (!Active)
                velocity = initial * settings.InitialMomentum;
            force *= settings.ForceMultiplier;
            if (duration <= 0f)
                velocity += force / settings.Mass;
            velocity = Vector3.ClampMagnitude(velocity, settings.MaximumSpeed);
            leases.Add(new Lease(owner, settings, force, duration));
            return true;
        }

        /// <summary>Removes one field and returns control to normal movement when the last one leaves.</summary>
        /// <param name="owner">Suspension source being restored or cancelled.</param>
        /// <param name="restored">Velocity to pass to the motor when suspension ends.</param>
        /// <returns>True when the last source was removed.</returns>
        internal bool Release(Object owner, out Vector3 restored)
        {
            restored = Vector3.zero;
            for (int index = leases.Count - 1; index >= 0; index--)
                if (leases[index].Owner == owner)
                {
                    restored = velocity * Settings.RestoredMomentum;
                    leases.RemoveAt(index);
                    return !Active;
                }
            return false;
        }

        /// <summary>Clears floating state when the motor stops or starts again.</summary>
        internal void Reset()
        {
            leases.Clear();
            velocity = Vector3.zero;
        }

        #endregion
        #region Simulation

        /// <summary>Combines field forces, input, and damping into one requested movement step.</summary>
        /// <param name="command">World-space movement intent, bounded to unit length.</param>
        /// <param name="jump">Jump input used for upward thrust when enabled.</param>
        /// <param name="delta">Positive scaled frame duration.</param>
        /// <returns>Requested displacement for the current frame.</returns>
        internal Vector3 Advance(Vector3 command, PlayerButtonSignal jump, float delta)
        {
            PlayerFloatSettings policy = Settings;
            Vector3 acceleration = policy.DriftAcceleration + Vector3.ClampMagnitude(command, 1f) * policy.ControlAcceleration;
            if (policy.JumpThrust && jump.IsActive && !jump.Interrupted && (jump.Held || jump.Pressed))
                acceleration += Vector3.up * policy.JumpAcceleration;
            // A force that expires this frame acts only for its remaining time.
            foreach (Lease lease in leases)
                if (lease.Remaining > 0f)
                {
                    float duration = Mathf.Min(delta, lease.Remaining);
                    acceleration += lease.Force * (duration / delta);
                    lease.Remaining -= duration;
                }
            Vector3 previous = velocity;
            // Apply damping over elapsed time, then cap the resulting speed.
            float decay = Mathf.Exp(-policy.Damping * delta);
            velocity = previous * decay + acceleration * (policy.Damping > 0.00001f ? (1f - decay) / policy.Damping : delta);
            velocity = Vector3.ClampMagnitude(velocity, policy.MaximumSpeed);
            return (previous + velocity) * (0.5f * delta);
        }

        /// <summary>Handles pushes, bounces, and sliding from a controller hit.</summary>
        /// <param name="normal">World normal from an existing CharacterController collision.</param>
        /// <param name="body">Contacted body, or null for static geometry.</param>
        internal void Contact(Vector3 normal, Rigidbody body = null)
        {
            if (!Active)
                return;
            if (PlayerSuspendedBodyPush.TryPush(body, normal, ref velocity))
                return;
            // Apply surface response only while moving into the contact.
            float inward = Vector3.Dot(velocity, normal);
            if (inward >= 0f)
                return;
            velocity = (velocity - normal * inward) * (1f - Settings.ContactFriction) - normal * inward * Settings.Bounce;
        }

        #endregion
        #endregion
    }
}
