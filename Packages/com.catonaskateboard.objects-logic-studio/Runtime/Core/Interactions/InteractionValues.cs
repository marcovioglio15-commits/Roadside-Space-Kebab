using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Shares finite-value checks without silently repairing interaction configuration.</summary>
    public static class InteractionValues
    {
        #region Methods

        #region Collisions

        /// <summary>Measures contact closing speed without counting tangential sliding as a new impact.</summary>
        /// <param name="collision">Physics contact manifold.</param>
        /// <returns>The largest absolute normal speed in metres per second.</returns>
        internal static float ClosingSpeed(Collision collision)
        {
            float speed = 0f;
            // Compound contacts share their strongest normal component.
            for (int index = 0; index < collision.contactCount; index++)
                speed = Mathf.Max(speed, Mathf.Abs(Vector3.Dot(collision.relativeVelocity, collision.GetContact(index).normal)));
            return speed;
        }

        #endregion

        #region Validation

        /// <summary>Checks a scalar before it reaches a physics operation.</summary>
        /// <param name="value">Authored scalar.</param>
        /// <returns>True for a finite number.</returns>
        public static bool Finite(float value)
        {
            // Infinity and NaN cannot describe an authored physical quantity.
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        /// <summary>Checks all axes of an offset, angle or velocity.</summary>
        /// <param name="value">Authored vector.</param>
        /// <returns>True when every component is finite.</returns>
        public static bool Finite(Vector3 value)
        {
            // Keep all vector checks consistent with scalar checks.
            return Finite(value.x) && Finite(value.y) && Finite(value.z);
        }

        /// <summary>Checks a quantity that cannot be zero or negative.</summary>
        /// <param name="value">Authored distance, speed, mass or duration.</param>
        /// <returns>True for a positive finite number.</returns>
        public static bool Positive(float value)
        {
            // Check finiteness even though comparisons already reject NaN.
            return Finite(value) && value > 0f;
        }

        #endregion

        #endregion
    }
}
