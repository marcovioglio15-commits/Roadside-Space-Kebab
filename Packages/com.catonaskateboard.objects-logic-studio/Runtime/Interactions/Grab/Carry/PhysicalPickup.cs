using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Moves a pickup with the Rigidbody until it reaches the carry pose.</summary>
    internal sealed class PhysicalPickup
    {
        #region State

        private Rigidbody body;
        private GrabSettings settings;
        private Vector3 velocity;
        /// <summary>True while physics is moving the object into the carry pose.</summary>
        internal bool Active { get; private set; }

        #endregion
        #region Methods
        #region Motion

        /// <summary>Lets the body move and collide while Grab guides the pickup.</summary>
        /// <param name="owner">Body Grab has already backed up.</param>
        /// <param name="configuration">Settings for pickup speed and push strength.</param>
        internal void Begin(Rigidbody owner, GrabSettings configuration)
        {
            body = owner;
            settings = configuration;
            Active = true;
            body.isKinematic = false;
            body.detectCollisions = true;
            body.useGravity = false;
            body.constraints = RigidbodyConstraints.None;
            body.linearDamping = body.angularDamping = 0f;
            body.maxAngularVelocity = 100f;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.WakeUp();
        }

        /// <summary>Sets velocity toward the next pickup pose so contacts can affect motion.</summary>
        /// <param name="target">Next point and rotation on the pickup path in world space.</param>
        /// <param name="deltaTime">Seconds in this physics step.</param>
        internal void Move(Pose target, float deltaTime)
        {
            // Start from where the body ended up after the previous step and its collisions.
            velocity = Vector3.ClampMagnitude((target.position - body.position) / deltaTime, settings.PickupSpeed);
            body.linearVelocity = velocity;
            Quaternion delta = target.rotation * Quaternion.Inverse(body.rotation);
            delta.ToAngleAxis(out float angle, out Vector3 axis);
            if (angle > 180f)
                angle -= 360f;
            body.angularVelocity = angle == 0f ? Vector3.zero : axis * (angle * Mathf.Deg2Rad / deltaTime);
        }

        /// <summary>Pushes loose Grab objects that block the pickup.</summary>
        /// <param name="collision">Contact with a body in the pickup's path.</param>
        internal void Contact(Collision collision)
        {
            Rigidbody other = collision.rigidbody;
            if (!Active || other == null || other.isKinematic || !other.TryGetComponent(out ObjectGrab grab)
                || !grab.isActiveAndEnabled || grab.IsHeld || collision.contactCount == 0)
                return;
            // Push only when the pickup is closing the gap along the contact normal.
            ContactPoint contact = collision.GetContact(0);
            Vector3 direction = -contact.normal;
            float speed = Vector3.Dot(velocity - other.linearVelocity, direction);
            if (speed > 0f)
                other.AddForceAtPosition(direction * (speed * settings.PickupPush), contact.point, ForceMode.VelocityChange);
        }

        /// <summary>Stops pickup motion before Grab takes over or restores the body.</summary>
        internal void Stop()
        {
            Active = false;
            body = null;
            velocity = Vector3.zero;
        }

        #endregion
        #endregion
    }
}
