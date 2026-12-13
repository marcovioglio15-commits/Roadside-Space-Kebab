using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Calculates how far the movement motor should move up or down.</summary>
    public static class PlayerVerticalMotion
    {
        #region Methods

        #region Integration

        /// <summary>Advances vertical speed before the CharacterController checks for collisions.</summary>
        /// <param name="velocity">Vertical speed before and after the step. The initial fall speed must be within the limit.</param>
        /// <param name="grounded">Whether the last movement hit the ground.</param>
        /// <param name="settings">Checked fall and ground speeds.</param>
        /// <param name="deltaTime">Positive frame duration in seconds.</param>
        /// <returns>Distance to request from the controller. Negative moves down.</returns>
        public static float Advance(ref float velocity, bool grounded, PlayerGravitySettings settings, float deltaTime)
        {
            // Clear fall speed when the motor runs with gravity off.
            if (!settings.Enabled)
            {
                velocity = 0f;
                return 0f;
            }

            // A small downward move keeps ground contact current without a separate cast.
            if (grounded && velocity <= 0f)
            {
                velocity = -settings.GroundSpeed;
                return velocity * deltaTime;
            }

            // Accelerate until the fall speed limit, then use that speed for the rest of the step.
            float transitionTime = Mathf.Min(deltaTime, (settings.TerminalSpeed + velocity) / settings.Acceleration);
            float nextVelocity = Mathf.Max(-settings.TerminalSpeed, velocity - settings.Acceleration * deltaTime);
            float displacement = (velocity + nextVelocity) * (0.5f * transitionTime)
                - settings.TerminalSpeed * (deltaTime - transitionTime);
            velocity = nextVelocity;
            return displacement;
        }

        #endregion

        #endregion
    }
}
