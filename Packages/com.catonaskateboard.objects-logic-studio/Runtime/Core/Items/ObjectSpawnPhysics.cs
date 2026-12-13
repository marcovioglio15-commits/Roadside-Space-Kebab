using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Gives spawned or released bodies launch motion and continuous collision detection.</summary>
    internal static class ObjectSpawnPhysics
    {
        #region Methods
        #region Collision

        /// <summary>Applies launch and tumble to dynamic output bodies and upgrades Discrete collision detection.</summary>
        /// <param name="created">Spawned or restored root about to begin independent simulation.</param>
        /// <param name="launchVelocity">Optional velocity change in world space.</param>
        /// <param name="tumble">Optional angular velocity change in world space.</param>
        internal static void Protect(GameObject created, Vector3 launchVelocity = default, Vector3 tumble = default)
        {
            // Apply the same launch to each dynamic body. Keep any collision mode already set above Discrete.
            bool launch = launchVelocity.sqrMagnitude > 0f;
            foreach (Rigidbody body in created.GetComponentsInChildren<Rigidbody>())
            {
                if (body.isKinematic)
                    continue;
                if (launch)
                    body.AddForce(launchVelocity, ForceMode.VelocityChange);
                if (tumble.sqrMagnitude > 0f)
                    body.AddTorque(tumble, ForceMode.VelocityChange);
                if (body.collisionDetectionMode != CollisionDetectionMode.Discrete)
                    continue;
                // Use Continuous Dynamic only when the body's solid shapes are boxes, capsules or spheres.
                bool primitive = true;
                foreach (Collider collider in body.GetComponentsInChildren<Collider>())
                    if (collider.attachedRigidbody == body && collider.enabled && !collider.isTrigger)
                        primitive &= collider is BoxCollider or SphereCollider or CapsuleCollider;
                body.collisionDetectionMode = primitive ? CollisionDetectionMode.ContinuousDynamic : CollisionDetectionMode.ContinuousSpeculative;
            }
        }

        #endregion
        #endregion
    }
}
