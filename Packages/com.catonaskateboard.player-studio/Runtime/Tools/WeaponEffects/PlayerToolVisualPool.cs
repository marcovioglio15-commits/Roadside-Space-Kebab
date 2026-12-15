using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Reuses tool visuals and resets their particles and trails between shots.</summary>
    internal sealed class PlayerToolVisualPool : IDisposable
    {
        #region State

        private readonly GameObject root;
        private readonly Transform[] instances;
        private readonly ParticleSystem[][] particles;
        private readonly TrailRenderer[][] trails;
        private readonly int[] free;
        private readonly bool[] rented;
        private readonly Vector3[] scales;
        private readonly float[][] speeds;
        private readonly float[][] trailWidths;
        private readonly float[] scaleMultipliers;
        private int available;

        #endregion

        #region Properties

        /// <summary>Whether the pool has a free visual.</summary>
        internal bool HasSpace => available > 0;
        /// <summary>Measured effect bounds used by automatic placement.</summary>
        internal Bounds Envelope { get; }

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Creates the visual slots and measures one instance when automatic placement needs its bounds.</summary>
        /// <param name="prefab">Validated bullet or impact prefab.</param>
        /// <param name="capacity">Fixed number of reusable instances.</param>
        /// <param name="scene">Scene owning the firing player.</param>
        /// <param name="scale">Multiplier for effect size and particle travel.</param>
        /// <param name="alignBillboards">Whether billboards should follow the impact surface.</param>
        /// <param name="measureLifetime">Seconds of playback to measure. Zero skips measuring.</param>
        /// <param name="faceCamera">Whether billboards face the camera during automatic placement.</param>
        /// <param name="playbackSpeed">Particle and trail speed multiplier, or zero to keep prefab timing.</param>
        internal PlayerToolVisualPool(GameObject prefab, int capacity, Scene scene, float scale = 1f, bool alignBillboards = false,
            float measureLifetime = 0f, bool faceCamera = false, float playbackSpeed = 0f)
        {
            // Build under an inactive parent so the prefabs stay off during setup.
            root = new GameObject(prefab.name + " Pool");
            root.SetActive(false);
            SceneManager.MoveGameObjectToScene(root, scene);
            instances = new Transform[capacity];
            particles = new ParticleSystem[capacity][];
            trails = new TrailRenderer[capacity][];
            free = new int[capacity];
            rented = new bool[capacity];
            scales = new Vector3[capacity];
            speeds = measureLifetime > 0f ? new float[capacity][] : Array.Empty<float[]>();
            trailWidths = measureLifetime > 0f ? new float[capacity][] : Array.Empty<float[]>();
            scaleMultipliers = measureLifetime > 0f ? new float[capacity] : Array.Empty<float>();
            available = capacity;
            for (int index = 0; index < capacity; index++)
            {
                GameObject instance = UnityEngine.Object.Instantiate(prefab, root.transform);
                instance.SetActive(false);
                instance.transform.localScale *= scale;
                scales[index] = instance.transform.localScale;
                instances[index] = instance.transform;
                particles[index] = instance.GetComponentsInChildren<ParticleSystem>(true);
                trails[index] = instance.GetComponentsInChildren<TrailRenderer>(true);
                // Disable physics on the visuals. The projectile system checks hits with sweeps.
                foreach (Collider collider in instance.GetComponentsInChildren<Collider>(true))
                    collider.enabled = false;
                foreach (Rigidbody body in instance.GetComponentsInChildren<Rigidbody>(true))
                {
                    body.isKinematic = true;
                    body.useGravity = false;
                }
                foreach (ParticleSystem particle in particles[index])
                {
                    ParticleSystem.MainModule main = particle.main;
                    main.stopAction = ParticleSystemStopAction.None;
                    // Matched playback uses scaled time, like the pool's expiry clock.
                    if (playbackSpeed > 0f)
                    {
                        main.simulationSpeed *= playbackSpeed;
                        main.useUnscaledTime = false;
                    }
                    // Scale particle travel as well as the hierarchy.
                    if (scale != 1f || measureLifetime > 0f)
                    {
                        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                        main.startSpeedMultiplier *= scale;
                    }
                    if (alignBillboards && particle.TryGetComponent(out ParticleSystemRenderer renderer)
                        && renderer.renderMode == ParticleSystemRenderMode.Billboard)
                    {
                        renderer.alignment = ParticleSystemRenderSpace.Local;
                        // Turn the billboard front toward the impact's positive Z axis.
                        main.startRotation3D = true;
                        main.startRotationX = new ParticleSystem.MinMaxCurve(0f);
                        main.startRotationY = new ParticleSystem.MinMaxCurve(Mathf.PI);
                    }
                }
                // Apply the same size and timing changes to the trail renderers.
                if (measureLifetime > 0f)
                    trailWidths[index] = new float[trails[index].Length];
                for (int trail = 0; trail < trails[index].Length; trail++)
                {
                    TrailRenderer renderer = trails[index][trail];
                    renderer.autodestruct = false;
                    if (scale != 1f)
                        renderer.widthMultiplier *= scale;
                    if (playbackSpeed > 0f)
                        renderer.time /= playbackSpeed;
                    if (measureLifetime > 0f)
                        trailWidths[index][trail] = renderer.widthMultiplier;
                }
                free[index] = capacity - index - 1;
                if (measureLifetime > 0f)
                {
                    scaleMultipliers[index] = 1f;
                    speeds[index] = new float[particles[index].Length];
                    for (int particle = 0; particle < particles[index].Length; particle++)
                    {
                        speeds[index][particle] = particles[index][particle].main.startSpeedMultiplier;
                        if (faceCamera && particles[index][particle].TryGetComponent(out ParticleSystemRenderer renderer)
                            && renderer.renderMode == ParticleSystemRenderMode.Billboard)
                            renderer.alignment = ParticleSystemRenderSpace.Facing;
                    }
                }
            }
            root.SetActive(true);
            if (measureLifetime > 0f)
            {
                // Measure one active instance and put it back before the frame renders.
                instances[0].gameObject.SetActive(true);
                Envelope = PlayerToolEffectBounds.Measure(instances[0], particles[0], measureLifetime);
                instances[0].gameObject.SetActive(false);
            }
        }

        /// <summary>Returns attached effects and destroys the pool when the tool runtime stops.</summary>
        public void Dispose()
        {
            if (root != null)
            {
                // Attached effects can be outside the pool hierarchy while playing.
                for (int index = 0; index < rented.Length; index++)
                    if (rented[index])
                        Return(index);
                root.SetActive(false);
                UnityEngine.Object.Destroy(root);
            }
        }

        #endregion

        #region Slots

        /// <summary>Starts one pooled effect or projectile at the requested world pose.</summary>
        /// <param name="position">Spawn position.</param>
        /// <param name="rotation">Spawn orientation.</param>
        /// <param name="scale">Extra size multiplier from automatic placement, if used.</param>
        /// <param name="parent">Optional existing transform followed by an attached burst.</param>
        /// <returns>Rented slot index, or minus one when the pool is full.</returns>
        internal int Rent(Vector3 position, Quaternion rotation, float scale = 1f, Transform parent = null)
        {
            if (!HasSpace)
                return -1;
            int index = free[--available];
            rented[index] = true;
            if (parent != null)
                instances[index].SetParent(parent, false);
            instances[index].localScale = scales[index] * scale;
            if (scaleMultipliers.Length > 0 && scaleMultipliers[index] != scale)
            {
                scaleMultipliers[index] = scale;
                // Scale particle travel and trail width with the instance to match its measured bounds.
                for (int particle = 0; particle < particles[index].Length; particle++)
                {
                    ParticleSystem.MainModule main = particles[index][particle].main;
                    main.startSpeedMultiplier = speeds[index][particle] * scale;
                }
                for (int trail = 0; trail < trails[index].Length; trail++)
                    if (trails[index][trail] != null)
                        trails[index][trail].widthMultiplier = trailWidths[index][trail] * scale;
            }
            instances[index].SetPositionAndRotation(position, rotation);
            instances[index].gameObject.SetActive(true);
            // Clear stale trails and particles before replaying the instance.
            foreach (TrailRenderer trail in trails[index])
                if (trail != null)
                    trail.Clear();
            foreach (ParticleSystem particle in particles[index])
                if (particle != null && particle.gameObject.activeInHierarchy)
                {
                    particle.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                    particle.Play(false);
                }
            return index;
        }

        /// <summary>Stops one rented visual and returns it to the pool root.</summary>
        /// <param name="index">Previously rented slot.</param>
        internal void Return(int index)
        {
            // Count the slot as free only once if several callers finish it.
            if (!rented[index])
                return;
            foreach (ParticleSystem particle in particles[index])
                if (particle != null)
                    particle.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (instances[index] != null)
            {
                instances[index].gameObject.SetActive(false);
                instances[index].SetParent(root.transform, false);
            }
            rented[index] = false;
            free[available++] = index;
        }

        /// <summary>Updates only the position of a live straight-moving projectile.</summary>
        /// <param name="index">Rented bullet slot.</param>
        /// <param name="position">Next world position.</param>
        internal void Move(int index, Vector3 position)
        {
            if (instances[index] != null)
                instances[index].position = position;
        }

        #endregion

        #endregion
    }
}
