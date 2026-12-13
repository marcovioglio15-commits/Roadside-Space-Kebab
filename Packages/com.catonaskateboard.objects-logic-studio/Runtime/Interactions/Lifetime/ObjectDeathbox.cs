using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Removes objects on contact with a deathbox and returns players to their starting pose.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Objects Logic Studio/Deathbox")]
    public sealed class ObjectDeathbox : ObjectExtendedInteraction
    {
        #region Fields

        [Header("Deathbox")]
        [Tooltip("Affected layers, respawn option, and time between overlap checks.")]
        [SerializeField]
        private DeathboxSettings settings = new DeathboxSettings();
        private Collider[] shapes;
        private Collider[] contacts = new Collider[64];
        private readonly HashSet<GameObject> visited = new HashSet<GameObject>();
        private float nextQuery;
        private bool ready;

        #endregion
        #region Properties

        /// <summary>Applied contact settings for this deathbox.</summary>
        public DeathboxSettings Settings => settings;
        /// <summary>Interaction type used by presets and filters.</summary>
        public override ExtendedInteractionKind Kind => ExtendedInteractionKind.Deathbox;

        #endregion
        #region Methods
        #region Lifecycle

        /// <summary>Finds the deathbox colliders and validates the setup when enabled.</summary>
        private void OnEnable()
        {
            if (InteractionRuntimeState.IsStaging)
                return;
            shapes = GetComponentsInChildren<Collider>(true);
            ready = TryValidate(out string warning);
            nextQuery = 0f;
            if (!ready)
                Debug.LogWarning(warning, this);
        }

        /// <summary>Checks nearby colliders on a timer and handles each contacted root once per scan.</summary>
        private void FixedUpdate()
        {
            if (!ready || Time.time < nextQuery || !Available(InteractionChannels.Passive))
                return;
            nextQuery = Time.time + settings.QueryInterval;
            visited.Clear();
            Physics.SyncTransforms();
            // Query each owned shape's padded bounds, then verify the exact contact.
            foreach (Collider shape in shapes)
            {
                if (!ContactDetection.Usable(shape, true) || !Item.Owns(shape.transform))
                    continue;
                Bounds bounds = shape.bounds;
                float tolerance = shape.contactOffset + Physics.defaultContactOffset;
                bounds.Expand(tolerance * 2f);
                int count;
                // Grow and retry only if the overlap fills the buffer.
                while ((count = gameObject.scene.GetPhysicsScene().OverlapBox(bounds.center, bounds.extents, contacts,
                    Quaternion.identity, settings.Layers, QueryTriggerInteraction.Collide)) == contacts.Length)
                    contacts = new Collider[contacts.Length * 2];
                for (int index = 0; index < count; index++)
                {
                    Collider other = contacts[index];
                    if (other == null || other.transform.IsChildOf(transform) || transform.IsChildOf(other.transform)
                        || !Touches(shape, other, tolerance))
                        continue;
                    Affect(other);
                }
            }
        }

        /// <summary>Handles a solid hit before a bouncing object can leave the volume.</summary>
        /// <param name="collision">New physical contact on this root or its compound body.</param>
        private void OnCollisionEnter(Collision collision) => Affect(collision.collider);

        /// <summary>Handles ongoing solid contact after a rule makes the deathbox available.</summary>
        /// <param name="collision">Solid contact reported by the physics step.</param>
        private void OnCollisionStay(Collision collision) => Affect(collision.collider);

        /// <summary>Handles trigger entry before the next overlap scan.</summary>
        /// <param name="other">Collider entering a configured trigger.</param>
        private void OnTriggerEnter(Collider other) => Affect(other);

        /// <summary>Handles an object still inside the trigger after the deathbox becomes available.</summary>
        /// <param name="other">Collider remaining inside the trigger.</param>
        private void OnTriggerStay(Collider other) => Affect(other);

        /// <summary>Checks exact contact after a collider passed the bounds query.</summary>
        /// <param name="shape">Owned primitive or convex volume.</param>
        /// <param name="other">Candidate contact shape.</param>
        /// <param name="tolerance">Clearance already included in the bounds query.</param>
        /// <returns>True when the shapes overlap or supported surfaces touch within their contact offsets.</returns>
        private static bool Touches(Collider shape, Collider other, float tolerance)
        {
            // Test supported surfaces within their contact offsets. Fall back to overlap for other shapes.
            return ContactDetection.Usable(other, true)
                ? ContactDetection.Touches(shape, other, Mathf.Max(tolerance, shape.contactOffset + other.contactOffset))
                : Physics.ComputePenetration(shape, shape.transform.position, shape.transform.rotation,
                    other, other.transform.position, other.transform.rotation, out _, out _);
        }

        /// <summary>Checks the hit and chooses between player respawn and object removal.</summary>
        /// <param name="shape">Collider actually intersecting the death volume.</param>
        private void Affect(Collider shape)
        {
            // Use the same availability and layer checks for callbacks and overlap scans.
            if (!ready || !Available(InteractionChannels.Passive) || shape == null || !shape.gameObject.activeInHierarchy
                || (settings.Layers.value & (1 << shape.gameObject.layer)) == 0
                || shape.transform.IsChildOf(transform) || transform.IsChildOf(shape.transform))
                return;
            if (PlayerSceneReturn.TryPlayer(shape, out Transform player))
            {
                // A player contact always takes the player path, even if respawn is off.
                if (settings.AffectPlayer && visited.Add(player.gameObject))
                    PlayerSceneReturn.Return(player);
                return;
            }
            GameObject target = ObjectDespawn.Root(shape);
            if (target == gameObject || transform.IsChildOf(target.transform) || !settings.AffectStatic && target.isStatic
                || !visited.Add(target))
                return;
            ObjectDespawn.Remove(target);
        }

        #endregion
        #region Validation

        /// <summary>Checks the saved settings and the collider shape before Play.</summary>
        /// <param name="warning">Receives invalid timing or missing supported geometry.</param>
        /// <returns>True when this deathbox can run.</returns>
        public override bool TryValidate(out string warning) => TryValidate(settings, out warning);

        /// <summary>Checks draft settings against the existing deathbox colliders before Apply.</summary>
        /// <param name="configuration">Contact settings in the draft.</param>
        /// <param name="warning">Explains an invalid setting or missing shape.</param>
        /// <returns>True when owned primitive or convex geometry exists.</returns>
        public bool TryValidate(DeathboxSettings configuration, out string warning)
        {
            warning = "Configure Deathbox settings.";
            if (configuration == null || !configuration.TryValidate(out warning))
                return false;
            // At least one owned primitive or convex collider must already be enabled.
            foreach (Collider shape in GetComponentsInChildren<Collider>(true))
                if (shape.enabled && Item.Owns(shape.transform)
                    && shape is BoxCollider or SphereCollider or CapsuleCollider or MeshCollider { convex: true, sharedMesh: not null })
                    return true;
            warning = "Deathbox needs an existing enabled primitive or convex collider on this object.";
            return false;
        }

        #endregion
        #endregion
    }
}
