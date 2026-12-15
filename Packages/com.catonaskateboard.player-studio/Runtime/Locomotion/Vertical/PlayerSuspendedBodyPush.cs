using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Helps players push objects that a gravity field has suspended.</summary>
    public static class PlayerSuspendedBodyPush
    {
        #region Fields

        private static readonly Dictionary<Object, PlayerFloatSettings> sources = new Dictionary<Object, PlayerFloatSettings>();

        #endregion
        #region Methods
        #region Ownership

        /// <summary>Clears registered gravity pulses on Play entry.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            sources.Clear();
        }

        /// <summary>Registers a pulse that lets the player push its floating bodies more easily.</summary>
        /// <param name="owner">Pulse that can report which bodies it suspends.</param>
        /// <param name="settings">Mass and push settings for this pulse.</param>
        public static void Register(Object owner, PlayerFloatSettings settings)
        {
            if (owner is IPlayerSuspensionSource && settings != null && settings.PushSuspendedBodies && settings.ValidatePush(out _))
                sources[owner] = settings;
        }

        /// <summary>Stops using this pulse for collision assistance when it ends.</summary>
        /// <param name="owner">Pulse being restored or disabled.</param>
        public static void Release(Object owner)
        {
            sources.Remove(owner);
        }

        #endregion
        #region Collision

        /// <summary>Shares impact speed between the player and a suspended body.</summary>
        /// <param name="body">Rigidbody hit by the player controller.</param>
        /// <param name="normal">Surface normal pointing toward the player.</param>
        /// <param name="velocity">Player velocity before and after the push.</param>
        /// <returns>True when a registered pulse covers this contact.</returns>
        internal static bool TryPush(Rigidbody body, Vector3 normal, ref Vector3 velocity)
        {
            // Only movable bodies can receive the push.
            if (body == null || body.isKinematic
                || (body.constraints & RigidbodyConstraints.FreezePosition) == RigidbodyConstraints.FreezePosition)
                return false;
            PlayerFloatSettings policy = null;
            float share = -1f;
            // If fields overlap, use the one that sends the largest share into this body.
            foreach (KeyValuePair<Object, PlayerFloatSettings> source in sources)
                if (source.Key != null && ((IPlayerSuspensionSource)source.Key).IsBodySuspended(body))
                {
                    float candidate = (float)(source.Value.Mass / (source.Value.Mass + (double)body.mass * source.Value.SuspendedMassScale));
                    if (candidate > share)
                    {
                        share = candidate;
                        policy = source.Value;
                    }
                }
            if (policy == null)
                return false;
            float closing = -Vector3.Dot(velocity - body.linearVelocity, normal);
            if (closing > 0f)
            {
                // Later hits from the same move see the updated velocities.
                body.linearVelocity -= normal * (closing * share * policy.SuspendedPushSpeed);
                velocity += normal * (closing * (1f - share));
                body.WakeUp();
            }
            return true;
        }

        #endregion
        #endregion
    }
}
