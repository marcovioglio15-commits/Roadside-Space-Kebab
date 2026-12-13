using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Chooses saved Euler turns, the shortest rotation, or a direction around each axis.</summary>
    public enum TransformRotationDirection { AsAuthored, Shortest, Clockwise, CounterClockwise }

    /// <summary>Calculates rotation between poses for object interactions and tool animations.</summary>
    public static class TransformRotation
    {
        #region Methods

        #region Sampling

        /// <summary>Calculates how far each Euler axis should turn between the two poses.</summary>
        /// <param name="from">Initial local Euler angles.</param>
        /// <param name="to">Destination local Euler angles.</param>
        /// <param name="direction">Clockwise uses negative angles around each changed positive local axis.</param>
        /// <returns>Signed Euler travel ending at the requested orientation.</returns>
        public static Vector3 Delta(Vector3 from, Vector3 to, TransformRotationDirection direction)
        {
            return new Vector3(Delta(from.x, to.x, direction), Delta(from.y, to.y, direction), Delta(from.z, to.z, direction));
        }

        /// <summary>Finds the rotation at a point along the selected turn.</summary>
        /// <param name="from">Starting local Euler angles.</param>
        /// <param name="to">Destination local Euler angles.</param>
        /// <param name="amount">Progress from zero to one.</param>
        /// <param name="direction">Requested rotation policy.</param>
        /// <returns>A local orientation reaching the exact destination.</returns>
        public static Quaternion Sample(Vector3 from, Vector3 to, float amount, TransformRotationDirection direction)
        {
            // Use quaternion interpolation for the shortest path. Euler paths keep their full turns.
            return direction == TransformRotationDirection.Shortest
                ? Quaternion.SlerpUnclamped(Quaternion.Euler(from), Quaternion.Euler(to), amount)
                : Quaternion.Euler(from + Delta(from, to, direction) * amount);
        }

        /// <summary>Calculates the signed turn for one axis and keeps any saved full revolutions.</summary>
        /// <param name="from">Initial angle in degrees.</param>
        /// <param name="to">Destination angle in degrees.</param>
        /// <param name="direction">Requested signed travel.</param>
        /// <returns>Degrees to add to the initial angle.</returns>
        private static float Delta(float from, float to, TransformRotationDirection direction)
        {
            // Keep the number of full turns when reversing the direction.
            float delta = to - from;
            switch (direction)
            {
                case TransformRotationDirection.Shortest:
                    return Mathf.DeltaAngle(from, to);
                case TransformRotationDirection.Clockwise when delta > 0f:
                    return delta % 360f == 0f ? -delta : delta % 360f - 360f * (1f + Mathf.Floor(delta / 360f));
                case TransformRotationDirection.CounterClockwise when delta < 0f:
                    return delta % 360f == 0f ? -delta : delta % 360f + 360f * (1f + Mathf.Floor(-delta / 360f));
                default:
                    return delta;
            }
        }

        #endregion

        #region Validation

        /// <summary>Checks that a pose or preset uses a supported rotation mode.</summary>
        /// <param name="direction">Configured rotation policy.</param>
        /// <returns>True for a supported rotation policy.</returns>
        public static bool IsValid(TransformRotationDirection direction)
        {
            return direction is TransformRotationDirection.AsAuthored or TransformRotationDirection.Shortest
                or TransformRotationDirection.Clockwise or TransformRotationDirection.CounterClockwise;
        }

        #endregion

        #endregion
    }
}
