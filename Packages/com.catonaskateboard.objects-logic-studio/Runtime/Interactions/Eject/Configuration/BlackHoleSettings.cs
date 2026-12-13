using System;
using CatOnASkateboard.PlayerStudio;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Sets which bodies are pulled to the collector and how they leave it.</summary>
    [Serializable]
    public sealed class BlackHoleSettings
    {
        #region Fields

        [Header("Destination")]
        [Tooltip("Path to the collector collider. Leave empty to use this Eject object.")]
        public string ColliderPath = string.Empty;
        [Tooltip("Collider component on the selected branch, counted from zero.")]
        [Range(0, 15)]
        public int ColliderIndex;
        [Tooltip("Local offset from the collector collider's center.")]
        public Vector3 Offset;
        [Tooltip("Distance in metres from the collector at which a body's centre of mass counts as arrived.")]
        [Range(0.01f, 2f)]
        public float ArrivalRadius = 0.15f;
        [Tooltip("Guide blocked bodies through a point at the duct entrance. Bodies with a clear path can go straight in.")]
        public bool GuideEntrance;
        [Tooltip("Local offset of the approach point from the destination. Place the point outside the duct entrance.")]
        public Vector3 EntranceOffset = new Vector3(0f, 0f, -2f);
        [Header("Attraction")]
        [Tooltip("Radius in metres used to find bodies when no custom area is set.")]
        [Range(0.5f, 100f)]
        public float Radius = 15f;
        [Tooltip("Seconds the pull admits and attracts bodies. Pausing stops the timer.")]
        [Range(0.1f, 120f)]
        public float Duration = 8f;
        [Tooltip("Inward acceleration. Object mass does not change it.")]
        [Range(1f, 500f)]
        public float Acceleration = 100f;
        [Tooltip("Top pull speed in metres per second. Bodies slow near the destination.")]
        [Range(0.1f, 100f)]
        public float MaximumSpeed = 18f;
        [Tooltip("Seconds between checks for new bodies in the radius.")]
        [Range(0.02f, 1f)]
        public float QueryInterval = 0.1f;
        [Header("Selection")]
        [Tooltip("Choose a sphere or box to find bodies. Restore Outside releases bodies that leave it.")]
        public GravityArea Area = new GravityArea { RestoreOutside = false };
        [Tooltip("Limits for bodies, candidates and route searches.")]
        public BlackHolePerformanceSettings Performance = new BlackHolePerformanceSettings();
        [Tooltip("Layers, flags and interactions a body must match to be pulled.")]
        public GravityFilter Filter = new GravityFilter();
        [Tooltip("Allow the pull to take held and kinematic items that pass the filters.")]
        public bool ReleaseKinematic = true;
        [Header("Collision Recovery")]
        [Tooltip("Ignore selected layers while a body is being pulled.")]
        public bool PassThrough;
        [Tooltip("Layers to ignore during the pull. The collector collider itself is always ignored until arrival.")]
        public LayerMask PassageLayers = ~0;
        [Tooltip("Route, clearance and recovery settings for solid obstacles.")]
        public BlackHoleObstacleSettings Obstacles = new BlackHoleObstacleSettings();
        [Tooltip("Let pulled bodies pass each other. Their collisions return after they separate.")]
        public bool IgnoreParticipantCollisions = true;
        [Header("Spiral")]
        [Tooltip("Add motion around the collector during the pull.")]
        public bool Spiral;
        [Tooltip("Local axis of the destination collider around which objects spiral.")]
        public Vector3 SpiralAxis = Vector3.up;
        [Tooltip("Speed around the collector in metres per second. It fades near arrival.")]
        [Range(0f, 50f)]
        public float SpiralSpeed = 6f;
        [Header("Arrival Impulse")]
        [Tooltip("Impulse applied once when the body arrives at the collector.")]
        public Vector3 Impulse = new Vector3(0f, 5f, 0f);
        [Tooltip("Self uses the ejector's axes. World uses world axes.")]
        public Space ImpulseSpace = Space.Self;
        [Tooltip("Clear the pull velocity before applying the final impulse.")]
        public bool ReplaceVelocity = true;
        [Header("Camera")]
        [Tooltip("Camera shake during the pull for players in range.")]
        public PlayerCameraRumbleSettings Rumble = new PlayerCameraRumbleSettings();
        [Header("Air Suction")]
        [Tooltip("Guide an existing particle effect toward the collector.")]
        public bool Air;
        [Tooltip("Path to the Particle System that shows the air pull.")]
        public string AirPath = string.Empty;
        [Tooltip("Speed of air particles towards the destination in metres per second.")]
        [Range(0.1f, 100f)]
        public float AirSpeed = 12f;

        #endregion
        #region Methods
        #region Geometry

        /// <summary>Finds the selected collector collider for validation or a new pull.</summary>
        /// <param name="root">Ejector transform owning the saved route.</param>
        /// <returns>Selected collider, or null if its route or component index is missing.</returns>
        public Collider Resolve(Transform root)
        {
            Transform target = PlayerHierarchy.Resolve(root, ColliderPath);
            if (target == null)
                return null;
            Collider[] colliders = target.GetComponents<Collider>();
            return ColliderIndex >= 0 && ColliderIndex < colliders.Length ? colliders[ColliderIndex] : null;
        }

        /// <summary>Converts the collider center and local offset to the world destination.</summary>
        /// <param name="collider">Resolved destination geometry.</param>
        /// <returns>Current world-space destination, including collider rotation and scale.</returns>
        public Vector3 Destination(Collider collider)
        {
            // Read the shape center when it is available directly.
            Vector3 center = collider switch
            {
                BoxCollider box => box.center,
                SphereCollider sphere => sphere.center,
                CapsuleCollider capsule => capsule.center,
                MeshCollider mesh when mesh.sharedMesh != null => mesh.sharedMesh.bounds.center,
                _ => collider.transform.InverseTransformPoint(collider.bounds.center)
            };
            return collider.transform.TransformPoint(center + Offset);
        }

        #endregion
        #region Validation

        /// <summary>Checks the active pull, filters, route and feedback settings.</summary>
        /// <param name="warning">Receives an unsupported setting or missing selection filter.</param>
        /// <returns>True when the reusable black hole configuration is valid.</returns>
        public bool TryValidate(out string warning)
        {
            warning = "Configure Black Hole area, work budgets, filters, obstacles and camera feedback.";
            if (Filter == null || Rumble == null || Obstacles == null || Area == null || Performance == null)
                return false;
            // Use the area settings for queries when the custom area is on.
            warning = "Check the collider slot, arrival radius and pull settings. Choose a nonzero impulse and its space.";
            if (!InteractionValues.Finite(Offset) || ColliderIndex < 0
                || !InteractionValues.Positive(Duration) || !InteractionValues.Positive(Acceleration)
                || !InteractionValues.Positive(MaximumSpeed) || !InteractionValues.Positive(ArrivalRadius)
                || !Area.Enabled && (!InteractionValues.Positive(Radius) || ArrivalRadius > Radius || !InteractionValues.Positive(QueryInterval))
                || !InteractionValues.Finite(Impulse) || Impulse.sqrMagnitude <= 0f
                || ImpulseSpace is not (Space.Self or Space.World))
                return false;
            warning = "Set a valid nonzero entrance offset outside the collector.";
            if (GuideEntrance && (!InteractionValues.Finite(EntranceOffset) || EntranceOffset.sqrMagnitude <= 0f))
                return false;
            warning = "Spiral needs a valid axis and a speed of zero or more. Air Suction needs a positive speed.";
            if (Spiral && (!InteractionValues.Finite(SpiralAxis) || SpiralAxis.sqrMagnitude <= 0f || !SpawnFlowPlan.Duration(SpiralSpeed))
                || Air && !InteractionValues.Positive(AirSpeed))
                return false;
            return Filter.TryValidate(out warning) && Rumble.TryValidate(out warning) && Obstacles.TryValidate(out warning)
                && Area.TryValidate(out warning) && Performance.TryValidate(out warning);
        }

        #endregion
        #endregion
    }
}
