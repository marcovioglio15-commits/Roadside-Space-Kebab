using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Shares impact speed and numeric checks across interactions.</summary>
    public static class InteractionValues
    {
        #region Methods

        #region Collisions

        /// <summary>Measures impact speed along the contact normals for collision sound and effects.</summary>
        /// <param name="collision">Unity collision and its contact points.</param>
        /// <returns>The largest absolute normal speed in metres per second.</returns>
        internal static float ClosingSpeed(Collision collision)
        {
            float speed = 0f;
            // Use the strongest normal speed when the collision reports several points.
            for (int index = 0; index < collision.contactCount; index++)
                speed = Mathf.Max(speed, Mathf.Abs(Vector3.Dot(collision.relativeVelocity, collision.GetContact(index).normal)));
            return speed;
        }

        #endregion

        #region Validation

        /// <summary>Checks that a configured number can be used by physics.</summary>
        /// <param name="value">Value to validate.</param>
        /// <returns>True for a finite number.</returns>
        public static bool Finite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        /// <summary>Checks all axes of an offset, angle or velocity.</summary>
        /// <param name="value">Configured vector.</param>
        /// <returns>True when every component is finite.</returns>
        public static bool Finite(Vector3 value)
        {
            return Finite(value.x) && Finite(value.y) && Finite(value.z);
        }

        /// <summary>Checks a quantity that cannot be zero or negative.</summary>
        /// <param name="value">Configured distance, speed, mass or duration.</param>
        /// <returns>True for a positive finite number.</returns>
        public static bool Positive(float value)
        {
            return Finite(value) && value > 0f;
        }

        #endregion

        #endregion
    }
}
