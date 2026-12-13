using CatOnASkateboard.PlayerStudio;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Guides an existing air particle effect toward the Black Hole collector.</summary>
    internal sealed class BlackHoleAir
    {
        #region State

        private ParticleSystem system;
        private ParticleSystem.Particle[] particles;
        private ParticleSystemCullingMode originalCullingMode;

        #endregion
        #region Methods
        #region Playback

        /// <summary>Starts the assigned air effect when suction particles are enabled.</summary>
        /// <param name="root">Ejector hierarchy containing the saved particle system.</param>
        /// <param name="settings">Black Hole settings with the air effect path.</param>
        internal void Begin(Transform root, BlackHoleSettings settings)
        {
            Stop();
            if (!settings.Air)
                return;
            Transform target = PlayerHierarchy.Resolve(root, settings.AirPath);
            system = target != null ? target.GetComponent<ParticleSystem>() : null;
            if (system == null)
                return;
            // Reuse the particle array unless this effect needs more space.
            if (particles == null || particles.Length < system.main.maxParticles)
                particles = new ParticleSystem.Particle[system.main.maxParticles];
            ParticleSystem.MainModule main = system.main;
            originalCullingMode = main.cullingMode;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            system.Play();
        }

        /// <summary>Steers each live particle toward the collector and clears particles that arrive.</summary>
        /// <param name="destination">World collector center plus offset.</param>
        /// <param name="speed">World speed in metres per second.</param>
        internal void Tick(Vector3 destination, float speed)
        {
            if (system == null)
                return;
            // Convert particle positions and velocities through the system's simulation space.
            ParticleSystem.MainModule main = system.main;
            Transform frame = main.simulationSpace == ParticleSystemSimulationSpace.Custom ? main.customSimulationSpace
                : main.simulationSpace == ParticleSystemSimulationSpace.Local ? system.transform : null;
            int count = system.GetParticles(particles);
            for (int index = 0; index < count; index++)
            {
                Vector3 position = frame != null ? frame.TransformPoint(particles[index].position) : particles[index].position;
                Vector3 difference = destination - position;
                if (difference.sqrMagnitude < 0.04f)
                    particles[index].remainingLifetime = 0f;
                else
                {
                    Vector3 velocity = difference.normalized * speed;
                    particles[index].velocity = frame != null ? frame.InverseTransformVector(velocity) : velocity;
                }
            }
            system.SetParticles(particles, count);
        }

        /// <summary>Stops the air effect and restores its culling mode.</summary>
        internal void Stop()
        {
            if (system != null)
            {
                ParticleSystem.MainModule main = system.main;
                main.cullingMode = originalCullingMode;
                system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            system = null;
        }

        #endregion
        #endregion
    }
}
