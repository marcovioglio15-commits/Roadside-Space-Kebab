using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Calculates the horizontal move requested by the player's input.</summary>
    public static class PlayerPlanarMotion
    {
        #region Methods

        #region Integration

        /// <summary>Accelerates or brakes toward the requested velocity and measures the distance for this step.</summary>
        /// <param name="velocity">Planar velocity before and after the step.</param>
        /// <param name="input">Movement direction and strength. Input X maps to world X and input Y to world Z.</param>
        /// <param name="settings">Previously validated speed and response rates.</param>
        /// <param name="deltaTime">Positive elapsed simulation time in seconds.</param>
        /// <returns>Horizontal displacement to pass to the movement motor.</returns>
        public static Vector3 Advance(ref Vector3 velocity, Vector2 input, PlayerLocomotionSettings settings, float deltaTime)
        {
            // Keep partial stick input and prevent diagonals from exceeding full speed.
            input = Vector2.ClampMagnitude(input, 1f);
            Vector3 target = new Vector3(input.x, 0f, input.y) * settings.Speed;
            Vector3 difference = target - velocity;
            float distance = difference.magnitude;
            float rate = input.Equals(Vector2.zero) ? settings.Deceleration : settings.Acceleration;
            float transitionTime = Mathf.Min(deltaTime, distance / rate);

            // Use the target speed for any time left after acceleration or braking finishes.
            Vector3 nextVelocity = distance <= rate * deltaTime ? target
                : velocity + difference * (rate * deltaTime / distance);
            Vector3 displacement = (velocity + nextVelocity) * (0.5f * transitionTime)
                + target * (deltaTime - transitionTime);
            velocity = nextVelocity;
            return displacement;
        }

        #endregion

        #endregion
    }
}
