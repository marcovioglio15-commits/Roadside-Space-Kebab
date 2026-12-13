using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Saves the Rigidbody settings Grab overrides during pickup and carry.</summary>
    internal readonly struct CarryBodyState
    {
        #region Fields

        private readonly bool kinematic;
        private readonly bool gravity;
        private readonly bool collisions;
        private readonly RigidbodyConstraints constraints;
        private readonly CollisionDetectionMode detection;
        private readonly RigidbodyInterpolation interpolation;
        private readonly float linearDamping;
        private readonly float angularDamping;
        private readonly float maxAngularSpeed;

        #endregion

        #region Methods

        #region Snapshot

        /// <summary>Saves the pre-grab settings, including gravity before any active field suspended it.</summary>
        /// <param name="body">Body about to be carried.</param>
        internal CarryBodyState(Rigidbody body)
        {
            kinematic = body.isKinematic;
            gravity = GravitySuspension.Original(body);
            collisions = body.detectCollisions;
            constraints = body.constraints;
            detection = body.collisionDetectionMode;
            interpolation = body.interpolation;
            linearDamping = body.linearDamping;
            angularDamping = body.angularDamping;
            maxAngularSpeed = body.maxAngularVelocity;
        }

        /// <summary>Restores the saved settings and clears velocity before Drop or Throw adds motion.</summary>
        /// <param name="body">Body that just left the carry pose.</param>
        /// <param name="release">True to enable physics for Drop or Throw. False restores the old kinematic state.</param>
        internal void Restore(Rigidbody body, bool release)
        {
            // Switch through Discrete, which works for both dynamic and kinematic bodies.
            body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            body.isKinematic = !release && kinematic;
            GravitySuspension.Set(body, gravity);
            body.detectCollisions = collisions;
            body.constraints = constraints;
            body.collisionDetectionMode = detection;
            body.interpolation = interpolation;
            body.linearDamping = linearDamping;
            body.angularDamping = angularDamping;
            body.maxAngularVelocity = maxAngularSpeed;
            if (!body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
        }

        #endregion

        #endregion
    }
}
