using System.Collections.Generic;
using CatOnASkateboard.PlayerStudio;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Squashes the visual mesh on impact or while Spray Sauce applies pressure.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Objects Logic Studio/Elastic Deformation")]
    public sealed class ObjectElasticDeformation : ObjectExtendedInteraction
    {
        #region Fields

        [Header("Elastic Deformation")]
        [Tooltip("Choose what squashes the mesh, how it rebounds and which branch it affects.")]
        [SerializeField]
        private ElasticSettings settings = new ElasticSettings();
        private readonly List<ElasticMesh> meshes = new List<ElasticMesh>();
        private Rigidbody body;
        private Vector3 impactAxis = Vector3.up;
        private Vector3 squeezeAxis = Vector3.right;
        private float amplitude;
        private float started;
        private float nextImpact;
        private float squeeze;
        private float squeezeTarget;
        private float squeezeSpeed = 1f;
        private bool ready;
        private bool bound;
        private bool posed;
        private ElasticPose pose;

        #endregion
        #region Properties

        /// <summary>Saved settings for the mesh and its rebound.</summary>
        public ElasticSettings Settings => settings;
        /// <summary>Identifies the Elastic Deformation card in the interaction stack.</summary>
        public override ExtendedInteractionKind Kind => ExtendedInteractionKind.ElasticDeformation;

        #endregion
        #region Methods
        #region Lifecycle
        /// <summary>Clears the previous squash when Play starts with the scene still loaded.</summary>
        internal void BeginSession()
        {
            OnDisable();
            RefreshGeometry();
            started = nextImpact = 0f;
            OnEnable();
        }


        /// <summary>Checks the settings and caches the body's mass source when enabled.</summary>
        private void OnEnable()
        {
            if (InteractionRuntimeState.IsStaging)
                return;
            if (!Application.isPlaying)
                return;
            ready = TryValidate(out string warning);
            if (!ready)
                Debug.LogWarning(warning, this);
            body = GetComponent<Rigidbody>();
        }

        /// <summary>Restores the original mesh when the item stops using this interaction.</summary>
        private void OnDisable()
        {
            if (InteractionRuntimeState.IsStaging)
                return;
            RestoreGeometry();
            amplitude = squeeze = squeezeTarget = 0f;
            ready = false;
        }

        /// <summary>Frees the mesh copies when the object is destroyed.</summary>
        private void OnDestroy()
        {
            RefreshGeometry();
        }

        /// <summary>Starts a squash from the impulse of a new contact.</summary>
        /// <param name="collision">Contact with a body or static surface.</param>
        private void OnCollisionEnter(Collision collision)
        {
            if (!ready || !settings.Collisions || collision.contactCount == 0 || Time.time < nextImpact
                || (settings.Layers.value & 1 << collision.gameObject.layer) == 0 || !Available(InteractionChannels.Passive))
                return;
            // Divide by mass so the same impulse squashes a lighter item more.
            float intensity = collision.impulse.magnitude / (body != null ? body.mass : 1f);
            Impact(collision.GetContact(0).normal, intensity);
        }

        /// <summary>Updates the mesh while a squash is moving or still held.</summary>
        private void LateUpdate()
        {
            if (!ready || Time.timeScale <= 0f || !posed && amplitude == 0f && squeeze == 0f && squeezeTarget == 0f)
                return;
            // Fade the impact rebound while pressure moves toward its own target.
            float time = (Time.time - started) / settings.Duration;
            float compression = time < 1f ? amplitude * Mathf.Exp(-settings.Damping * time)
                * Mathf.Cos(time * settings.Oscillations * Mathf.PI * 2f) * (1f - time) : 0f;
            if (time >= 1f)
                amplitude = 0f;
            squeeze = Mathf.MoveTowards(squeeze, squeezeTarget, squeezeSpeed * Time.deltaTime);
            if (amplitude == 0f && squeeze == 0f)
            {
                if (posed)
                    Signal(InteractionMoment.Completed);
                RestoreGeometry();
                return;
            }
            // Use one pose for all owned meshes and the spray outlet.
            BindGeometry();
            pose = new ElasticPose(settings.Pivot, impactAxis, compression, settings.Volume, squeezeAxis, squeeze);
            foreach (ElasticMesh mesh in meshes)
                mesh.Apply(transform, pose);
            posed = true;
        }

        #endregion
        #region Response

        /// <summary>Starts a rebound when an impact passes the minimum strength.</summary>
        /// <param name="worldAxis">World-space collision normal or force direction.</param>
        /// <param name="intensity">Impulse divided by object mass in metres per second.</param>
        internal void Impact(Vector3 worldAxis, float intensity)
        {
            if (!ready || !float.IsFinite(intensity) || intensity <= settings.MinimumImpact
                || !InteractionValues.Finite(worldAxis) || worldAxis.sqrMagnitude < 0.000001f)
                return;
            float requested = settings.Compression * Mathf.InverseLerp(settings.MinimumImpact, settings.FullImpact, intensity);
            if (requested <= 0f)
                return;
            // Weak hits leave the current rebound in place if Strongest Wins is enabled.
            if (settings.StrongestWins && Time.time - started < settings.Duration
                && requested < amplitude * Mathf.Exp(-settings.Damping * (Time.time - started) / settings.Duration))
                return;
            amplitude = requested;
            impactAxis = transform.InverseTransformDirection(worldAxis).normalized;
            started = Time.time;
            nextImpact = Time.time + settings.Cooldown;
            Signal(InteractionMoment.Started);
        }

        /// <summary>Sets the squeeze target when the spray starts or stops.</summary>
        /// <param name="amount">Compression fraction. Zero releases the squeeze.</param>
        /// <param name="axis">Squeeze direction in the item's local space.</param>
        /// <param name="seconds">Seconds to move between rest and the full squeeze.</param>
        internal void SetPressure(float amount, Vector3 axis, float seconds)
        {
            squeezeTarget = amount;
            squeezeAxis = axis.normalized;
            squeezeSpeed = Mathf.Max(amount, squeeze) / seconds;
        }

        #endregion
        #region Geometry

        /// <summary>Follows the deformed mesh when placing the spray outlet.</summary>
        /// <param name="point">Rest position in the item's local space.</param>
        /// <returns>Position in the applied pose, or the input position at rest.</returns>
        internal Vector3 DeformPoint(Vector3 point)
        {
            return posed ? pose.Point(point) : point;
        }

        /// <summary>Follows the deformed mesh when aiming the spray outlet.</summary>
        /// <param name="direction">Rest direction in the item's local space.</param>
        /// <returns>Deformed direction before normalization, or the input direction at rest.</returns>
        internal Vector3 DeformDirection(Vector3 direction)
        {
            return posed ? pose.Vector(direction) : direction;
        }

        /// <summary>Finds owned mesh renderers once until the hierarchy changes.</summary>
        private void BindGeometry()
        {
            if (bound)
                return;
            bound = true;
            Transform root = PlayerHierarchy.Resolve(transform, settings.Path);
            if (root == null)
                return;
            // An assembly can contain child items with their own deformation.
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
                if (Item.Owns(renderer.transform) && (renderer is SkinnedMeshRenderer || renderer is MeshRenderer && renderer.GetComponent<MeshFilter>() != null))
                    meshes.Add(new ElasticMesh(renderer));
        }

        /// <summary>Restores the source meshes before another appearance change reads them.</summary>
        internal void RestoreGeometry()
        {
            foreach (ElasticMesh mesh in meshes)
                mesh.Restore();
            posed = false;
        }

        /// <summary>Drops the mesh bindings so an assembly change can be scanned again.</summary>
        internal void RefreshGeometry()
        {
            foreach (ElasticMesh mesh in meshes)
                mesh.Dispose();
            meshes.Clear();
            bound = false;
        }

        /// <summary>Checks the saved settings and the branch they point to.</summary>
        /// <param name="warning">First invalid setting or missing branch.</param>
        /// <returns>True if the saved settings can be used.</returns>
        public override bool TryValidate(out string warning)
        {
            return TryValidate(settings, out warning);
        }

        /// <summary>Checks draft settings against the object's current hierarchy.</summary>
        /// <param name="proposal">Settings to check before Apply.</param>
        /// <param name="warning">First invalid setting or missing branch.</param>
        /// <returns>True if the draft can be applied.</returns>
        public bool TryValidate(ElasticSettings proposal, out string warning)
        {
            warning = "Configure Elastic Deformation.";
            if (proposal == null || !proposal.TryValidate(out warning))
                return false;
            warning = "Choose an existing visual branch for Elastic Deformation.";
            if (PlayerHierarchy.Resolve(transform, proposal.Path) == null)
                return false;
            warning = string.Empty;
            return true;
        }

        #endregion
        #endregion
    }
}
