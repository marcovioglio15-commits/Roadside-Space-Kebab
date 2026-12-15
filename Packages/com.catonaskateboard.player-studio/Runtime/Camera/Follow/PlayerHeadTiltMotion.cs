using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Turns horizontal movement into first-person camera bob, roll and step signals.</summary>
    internal struct PlayerHeadTiltMotion
    {
        #region State

        private float phase;
        private float variation;
        private Vector3 offset;
        private float roll;

        #endregion

        #region Methods

        #region Step Motion

        /// <summary>Advances the step cycle from actual movement and adds its smoothed offset to the camera pose.</summary>
        /// <param name="settings">Validated first-person camera configuration.</param>
        /// <param name="velocity">World velocity the controller achieved.</param>
        /// <param name="grounded">Whether the controller has downward support.</param>
        /// <param name="deltaTime">Elapsed render time in seconds.</param>
        /// <param name="position">Base camera position receiving the displacement.</param>
        /// <param name="rotation">Base camera rotation receiving lateral roll.</param>
        /// <returns>True when the cycle reaches a footstep.</returns>
        internal bool Apply(PlayerHeadTiltSettings settings, Vector3 velocity, bool grounded, float deltaTime,
            ref Vector3 position, ref Quaternion rotation)
        {
            // Count horizontal travel and use camera yaw to separate strafe from forward movement.
            velocity.y = 0f;
            float speed = settings.GroundedOnly && !grounded ? 0f : velocity.magnitude;
            float strength = Mathf.Clamp01(speed / settings.ReferenceSpeed);
            Quaternion heading = Quaternion.Euler(0f, rotation.eulerAngles.y, 0f);
            float side = speed > 0.001f ? Vector3.Dot(heading * Vector3.right, velocity) / speed : 0f;
            bool irregular = settings.Irregular && (settings.AmplitudeVariation > 0f || settings.CadenceVariation > 0f);
            float noise = irregular ? Mathf.PerlinNoise((settings.Seed & 65535) * 0.031f, variation) * 2f - 1f : 0f;
            float nextPhase = phase + speed * deltaTime / settings.StrideLength * Mathf.PI * 2f
                * (irregular ? 1f + noise * settings.CadenceVariation : 1f);
            bool step = Mathf.Floor((nextPhase + Mathf.PI * 0.25f) / Mathf.PI) > Mathf.Floor((phase + Mathf.PI * 0.25f) / Mathf.PI);
            phase = Mathf.Repeat(nextPhase, Mathf.PI * 2f);
            if (irregular)
                variation = Mathf.Repeat(variation + speed * deltaTime / settings.StrideLength * settings.VariationRate, 4096f);

            // Keep the strafe direction in the sideways offset and lean.
            float amplitude = strength * (irregular ? 1f + noise * settings.AmplitudeVariation : 1f);
            Vector3 desired = new Vector3(side * settings.SideAmplitude * Mathf.Sin(phase),
                settings.Height * Mathf.Sin(phase * 2f), 0f) * amplitude;
            float response = 1f - Mathf.Exp(-settings.Response * deltaTime);
            offset = Vector3.Lerp(offset, desired, response);
            roll = Mathf.Lerp(roll, settings.Lean > 0f
                ? -side * strength * (settings.Lean + settings.RollAmplitude * Mathf.Sin(phase)) : 0f, response);
            position += heading * offset;
            rotation *= Quaternion.Euler(0f, 0f, roll);
            return step;
        }

        #endregion

        #endregion
    }
}
