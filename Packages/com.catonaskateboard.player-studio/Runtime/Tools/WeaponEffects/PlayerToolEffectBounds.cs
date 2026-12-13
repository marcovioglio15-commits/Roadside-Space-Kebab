using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Measures how much room an impact effect needs during playback.</summary>
    internal static class PlayerToolEffectBounds
    {
        #region Methods

        #region Measurement

        /// <summary>Samples the effect's visible size while its pool is being set up.</summary>
        /// <param name="root">Pooled instance used for measurement.</param>
        /// <param name="particles">Particle systems on that instance.</param>
        /// <param name="lifetime">Playback limit set by the tool.</param>
        /// <returns>Effect bounds measured in world units along the root's axes.</returns>
        internal static Bounds Measure(Transform root, ParticleSystem[] particles, float lifetime)
        {
            Bounds bounds = new Bounds(Vector3.zero, Vector3.one * 0.01f);
            int capacity = 1;
            float duration = 0.01f;
            foreach (ParticleSystem system in particles)
            {
                if (!system.gameObject.activeInHierarchy)
                    continue;
                ParticleSystem.MainModule main = system.main;
                capacity = Mathf.Max(capacity, main.maxParticles);
                duration = Mathf.Max(duration, SampleDuration(main, lifetime));
                system.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            // Reuse one buffer large enough for the busiest system.
            ParticleSystem.Particle[] samples = new ParticleSystem.Particle[capacity];
            Quaternion inverse = Quaternion.Inverse(root.rotation);
            float previous = 0f;
            // Sample early frames more often to catch brief sparks as well as long particle trails.
            const int frames = 24;
            for (int frame = 1; frame <= frames; frame++)
            {
                float progress = (float)frame / frames;
                float time = Mathf.Min(duration, lifetime) * progress * progress;
                foreach (ParticleSystem system in particles)
                {
                    if (!system.gameObject.activeInHierarchy)
                        continue;
                    system.Simulate(time - previous, false, frame == 1, false);
                    ParticleSystem.MainModule main = system.main;
                    ParticleSystemRenderer renderer = system.GetComponent<ParticleSystemRenderer>();
                    float scale = main.scalingMode == ParticleSystemScalingMode.Hierarchy ? Maximum(system.transform.lossyScale)
                        : main.scalingMode == ParticleSystemScalingMode.Local ? Maximum(system.transform.localScale) : 1f;
                    int count = system.GetParticles(samples);
                    for (int index = 0; index < count; index++)
                    {
                        // Convert each particle to world space, then include its size in the effect's frame.
                        Vector3 position = main.simulationSpace switch
                        {
                            ParticleSystemSimulationSpace.Local => system.transform.TransformPoint(samples[index].position),
                            ParticleSystemSimulationSpace.Custom when main.customSimulationSpace != null => main.customSimulationSpace.TransformPoint(samples[index].position),
                            _ => samples[index].position
                        };
                        float size = Maximum(samples[index].GetCurrentSize3D(system)) * scale;
                        float radius = size * 0.75f;
                        if (renderer != null && renderer.renderMode == ParticleSystemRenderMode.Stretch)
                            radius += (size * renderer.lengthScale + samples[index].velocity.magnitude * renderer.velocityScale) * 0.5f;
                        Vector3 centre = inverse * (position - root.position);
                        bounds.Encapsulate(centre - Vector3.one * radius);
                        bounds.Encapsulate(centre + Vector3.one * radius);
                    }
                }
                previous = time;
            }
            // Clear sampled particles before the first shot and add any other visible geometry.
            foreach (ParticleSystem system in particles)
                system.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
                if (renderer is not ParticleSystemRenderer && renderer.enabled && renderer.gameObject.activeInHierarchy
                    && renderer.bounds.size.sqrMagnitude > 0f)
                {
                    Vector3 centre = inverse * (renderer.bounds.center - root.position);
                    float radius = renderer.bounds.extents.magnitude;
                    bounds.Encapsulate(centre - Vector3.one * radius);
                    bounds.Encapsulate(centre + Vector3.one * radius);
                }
            bounds.Expand(bounds.size * 0.15f + Vector3.one * 0.005f);
            return bounds;
        }

        /// <summary>Finds how long to sample a system given its playback speed and lifetime.</summary>
        /// <param name="main">Particle system settings.</param>
        /// <param name="lifetime">Pool lifetime limiting the visible interval.</param>
        /// <returns>Sampling span in scaled game seconds.</returns>
        private static float SampleDuration(ParticleSystem.MainModule main, float lifetime)
        {
            // Sample the whole effect lifetime when a simple end time cannot be calculated.
            if (main.loop || main.simulationSpeed <= 0f
                || main.startLifetime.mode is ParticleSystemCurveMode.Curve or ParticleSystemCurveMode.TwoCurves
                || main.startDelay.mode is ParticleSystemCurveMode.Curve or ParticleSystemCurveMode.TwoCurves)
                return lifetime;
            return Mathf.Min(lifetime, (main.duration + main.startLifetime.constantMax + main.startDelay.constantMax) / main.simulationSpeed);
        }

        /// <summary>Gets the largest axis when estimating a particle's radius or scale.</summary>
        /// <param name="value">Size or transform scale.</param>
        /// <returns>Largest absolute axis.</returns>
        private static float Maximum(Vector3 value)
        {
            return Mathf.Max(Mathf.Abs(value.x), Mathf.Abs(value.y), Mathf.Abs(value.z));
        }

        #endregion

        #endregion
    }
}
