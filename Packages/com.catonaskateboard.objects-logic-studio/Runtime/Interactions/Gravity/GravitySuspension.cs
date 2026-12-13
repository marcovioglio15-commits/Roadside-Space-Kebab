using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Keeps gravity off until the last field releases a Rigidbody.</summary>
    internal static class GravitySuspension
    {
        #region State

        /// <summary>Stores the gravity setting to restore and which fields currently own the body.</summary>
        private sealed class Lease
        {
            internal bool Gravity;
            internal Object MotionOwner;
            internal readonly HashSet<Object> Owners = new HashSet<Object>();
        }

        private static readonly Dictionary<Rigidbody, Lease> bodies = new Dictionary<Rigidbody, Lease>();

        #endregion
        #region Methods
        #region Ownership

        /// <summary>Checks whether a generator is actively suspending the body.</summary>
        /// <param name="body">Contacted or newly activated body.</param>
        /// <param name="owner">Generator to check. Null accepts any active generator.</param>
        /// <returns>True when the body is suspended by a matching generator.</returns>
        internal static bool Contains(Rigidbody body, Object owner = null)
        {
            return body != null && bodies.TryGetValue(body, out Lease lease)
                && (owner == null ? lease.Owners.Count > 0 : lease.Owners.Contains(owner));
        }

        /// <summary>Registers a generator on the body and turns gravity off.</summary>
        /// <param name="body">Active dynamic body selected by a pulse.</param>
        /// <param name="owner">Generator acquiring the suspension.</param>
        internal static void Acquire(Rigidbody body, Object owner)
        {
            if (!bodies.TryGetValue(body, out Lease lease))
            {
                // Remember the base gravity setting before the first generator changes it.
                lease = new Lease { Gravity = body.useGravity };
                bodies.Add(body, lease);
                // Mark the ingredient so drifting into an assembly station cannot place it by itself.
                if (body.TryGetComponent(out ObjectGrab grab))
                    grab.RequiresAssemblyPlacement = true;
            }
            lease.Owners.Add(owner);
            body.useGravity = false;
        }

        /// <summary>Removes a generator and restores gravity when the last one leaves.</summary>
        /// <param name="body">Suspended body, which may have been destroyed since registration.</param>
        /// <param name="owner">Generator relinquishing ownership.</param>
        internal static void Release(Rigidbody body, Object owner)
        {
            if (ReferenceEquals(body, null) || !bodies.TryGetValue(body, out Lease lease))
                return;
            lease.Owners.Remove(owner);
            if (lease.MotionOwner == owner)
                lease.MotionOwner = null;
            if (lease.Owners.Count > 0)
                return;
            if (body != null)
                body.useGravity = lease.Gravity;
            bodies.Remove(body);
        }

        /// <summary>Lets one generator at a time control a floating path.</summary>
        /// <param name="body">Suspended body ready for continuous motion.</param>
        /// <param name="owner">Generator requesting control of the float path.</param>
        /// <returns>True when this generator can steer the body.</returns>
        internal static bool OwnMotion(Rigidbody body, Object owner)
        {
            // Keep the first field in control until it gives up steering.
            if (!bodies.TryGetValue(body, out Lease lease) || lease.MotionOwner != null && lease.MotionOwner != owner)
                return false;
            lease.MotionOwner = owner;
            return true;
        }

        /// <summary>Stops one generator from steering while the body stays suspended.</summary>
        /// <param name="body">Body now controlled by carrying or another interaction.</param>
        /// <param name="owner">Generator that may currently steer the body.</param>
        internal static void YieldMotion(Rigidbody body, Object owner)
        {
            if (bodies.TryGetValue(body, out Lease lease) && lease.MotionOwner == owner)
                lease.MotionOwner = null;
        }

        /// <summary>Reads the gravity setting to keep in a carry snapshot.</summary>
        /// <param name="body">Body whose carry snapshot is being captured.</param>
        /// <returns>The gravity setting before suspension, or the body's current setting when free.</returns>
        internal static bool Original(Rigidbody body)
        {
            return bodies.TryGetValue(body, out Lease lease) ? lease.Gravity : body.useGravity;
        }

        /// <summary>Sets the gravity value that will apply when the body is no longer suspended.</summary>
        /// <param name="body">Body restored by carrying or an explicit release profile.</param>
        /// <param name="gravity">Desired policy after suspension ends.</param>
        internal static void Set(Rigidbody body, bool gravity)
        {
            if (bodies.TryGetValue(body, out Lease lease))
            {
                lease.Gravity = gravity;
                body.useGravity = false;
            }
            else
                body.useGravity = gravity;
        }

        /// <summary>Restores bodies still recorded from the previous Play session and clears the lookup.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            foreach (KeyValuePair<Rigidbody, Lease> pair in bodies)
                if (pair.Key != null)
                    pair.Key.useGravity = pair.Value.Gravity;
            bodies.Clear();
        }

        #endregion
        #endregion
    }
}
