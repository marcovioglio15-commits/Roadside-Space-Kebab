using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Keeps a self-ejected body rolling around its local forward axis.</summary>
    internal sealed class EjectSpin
    {
        #region State

        private Rigidbody body;
        private RigidbodyConstraints constraints;
        private float maximumSpeed;
        private Vector3 originalVelocity;
        private float speed;

        #endregion
        #region Properties

        /// <summary>Whether the roll still has a body to control.</summary>
        internal bool Active => body != null;

        #endregion
        #region Methods
        #region Motion

        /// <summary>Saves the rotation state, frees the rotation axes and starts the requested roll.</summary>
        /// <param name="target">Dynamic body that successfully received the self-ejection impulse.</param>
        /// <param name="degreesPerSecond">Signed local-forward rotation speed.</param>
        internal void Begin(Rigidbody target, float degreesPerSecond)
        {
            // Save the rotation state after the launch profile has been applied.
            Restore();
            body = target;
            constraints = body.constraints;
            maximumSpeed = body.maxAngularVelocity;
            originalVelocity = body.angularVelocity;
            speed = degreesPerSecond * Mathf.Deg2Rad;
            body.constraints &= ~RigidbodyConstraints.FreezeRotation;
            body.maxAngularVelocity = Mathf.Max(maximumSpeed, Mathf.Abs(speed));
            Tick();
        }

        /// <summary>Sets the forward roll speed while keeping rotation from collisions on other axes.</summary>
        internal void Tick()
        {
            if (body == null || body.isKinematic)
                return;
            Vector3 forward = body.rotation * Vector3.forward;
            body.angularVelocity += forward * (speed - Vector3.Dot(body.angularVelocity, forward));
        }

        /// <summary>Restores the constraints, speed limit and angular velocity saved before the roll.</summary>
        internal void Restore()
        {
            // Undo the roll's changes before the launch profile restores the rest of the body.
            if (body == null)
                return;
            body.constraints = constraints;
            body.maxAngularVelocity = maximumSpeed;
            if (!body.isKinematic)
                body.angularVelocity = originalVelocity;
            body = null;
        }

        #endregion
        #endregion
    }
}
