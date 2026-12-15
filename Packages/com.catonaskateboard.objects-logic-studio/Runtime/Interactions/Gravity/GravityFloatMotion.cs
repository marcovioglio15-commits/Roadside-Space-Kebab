using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Moves a body along a floating path that starts at its position when it joins a field.</summary>
    internal readonly struct GravityFloatMotion
    {
        #region State

        private readonly Vector3 anchor;
        private readonly Vector3 center;
        private readonly Vector3 axis;
        private readonly double start;

        #endregion

        #region Methods

        #region Motion

        /// <summary>Records the starting position and chooses the nearest orbit center, if used.</summary>
        /// <param name="body">Suspended dynamic body.</param>
        /// <param name="frame">Generator transform the path follows.</param>
        /// <param name="settings">Checked floating and orbit settings.</param>
        internal GravityFloatMotion(Rigidbody body, Transform frame, GravityFloatSettings settings)
        {
            anchor = frame.InverseTransformPoint(body.worldCenterOfMass);
            center = default;
            axis = Vector3.up;
            start = Time.fixedTimeAsDouble;
            if (settings.Rotation != GravityFloatRotation.Orbit)
                return;

            // Choose the closest center using actual world distances.
            float nearest = float.PositiveInfinity;
            foreach (GravityOrbitCenter candidate in settings.Centers)
            {
                float distance = (frame.TransformPoint(candidate.Position) - body.worldCenterOfMass).sqrMagnitude;
                if (distance >= nearest)
                    continue;
                nearest = distance;
                center = candidate.Position;
                axis = Quaternion.Euler(candidate.Rotation) * Vector3.up;
            }
        }

        /// <summary>Applies force toward the floating path and torque when spin is enabled.</summary>
        /// <param name="body">Body currently assigned to this motion.</param>
        /// <param name="frame">Current generator transform.</param>
        /// <param name="settings">Float path and acceleration limits.</param>
        internal void Tick(Rigidbody body, Transform frame, GravityFloatSettings settings)
        {
            double time = Time.fixedTimeAsDouble - start;
            Vector3 target = frame.TransformPoint(anchor);
            if (settings.Rotation == GravityFloatRotation.Orbit)
            {
                // Rotate in world space so the body keeps its orbit radius under uneven scale.
                Vector3 worldCenter = frame.TransformPoint(center);
                Quaternion orbit = Quaternion.AngleAxis((float)(time * settings.OrbitSpeed % 360d), frame.TransformDirection(axis));
                target = worldCenter + orbit * (target - worldCenter);
            }
            if (settings.Height > 0f)
                target += frame.up * (settings.Height * Mathf.Sin((float)(time * settings.Frequency % 1d) * (2f * Mathf.PI)));

            // Pull toward the path and damp velocity so hits can move the body without snapping it back.
            Vector3 acceleration = (target - body.worldCenterOfMass) * 32f - body.linearVelocity * 7f;
            body.AddForce(Vector3.ClampMagnitude(acceleration, settings.Acceleration), ForceMode.Acceleration);
            if (settings.Rotation == GravityFloatRotation.Spin)
            {
                Vector3 spin = frame.up * (settings.SpinSpeed * Mathf.Deg2Rad);
                body.AddTorque((spin - body.angularVelocity) * 6f, ForceMode.Acceleration);
            }
        }

        #endregion

        #endregion
    }
}

