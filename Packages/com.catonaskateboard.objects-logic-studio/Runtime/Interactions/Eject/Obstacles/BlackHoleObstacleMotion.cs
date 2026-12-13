using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Steers a pulled body around obstacles and clears stalled contacts.</summary>
    internal sealed class BlackHoleObstacleMotion
    {
        #region State

        private readonly Rigidbody body;
        private readonly CarryShape[] shapes;
        private readonly BlackHoleObstacleSettings settings;
        private readonly BlackHolePath route;
        private readonly BlackHoleRun run;
        private RaycastHit[] hits = new RaycastHit[32];
        private Collider[] overlaps = new Collider[32];
        private Vector3 previous;
        private Vector3 goal;
        private float stalled;
        private float retry;
        private int failures;
        private float refresh;
        private bool direct;

        #endregion
        #region Methods
        #region Setup

        /// <summary>Saves the body's collider shapes and prepares a reusable route search.</summary>
        /// <param name="body">Attracted physical root.</param>
        /// <param name="colliders">Colliders collected by its attraction owner.</param>
        /// <param name="settings">Validated obstacle response.</param>
        /// <param name="run">Pull used to recognise other bodies in the stream.</param>
        internal BlackHoleObstacleMotion(Rigidbody body, Collider[] colliders, BlackHoleObstacleSettings settings, BlackHoleRun run)
        {
            this.body = body;
            this.settings = settings;
            this.run = run;
            route = new BlackHolePath(this);
            shapes = new CarryShape[colliders.Length];
            // Use only shapes attached to the body being steered.
            for (int index = 0; index < colliders.Length; index++)
                if (colliders[index].attachedRigidbody == body)
                    shapes[index] = new CarryShape(colliders[index], body);
            previous = body.position;
        }

        #endregion
        #region Steering

        /// <summary>Guides the body along a clear path and adjusts velocity at nearby obstacles.</summary>
        /// <param name="destination">Desired center-of-mass destination.</param>
        /// <param name="velocity">Free-space attraction velocity.</param>
        /// <param name="attraction">Pull settings with speed, acceleration and search timing.</param>
        /// <param name="deltaTime">Physics step duration.</param>
        /// <param name="searches">Shared remaining route searches for this physics tick.</param>
        /// <returns>Collision-aware velocity for the next physics step.</returns>
        internal Vector3 Steer(Vector3 destination, Vector3 velocity, BlackHoleSettings attraction, float deltaTime, ref int searches)
        {
            // Convert the desired centre-of-mass point to a target for the body pivot.
            Pose pose = new Pose(body.position, body.rotation);
            Vector3 target = destination + body.position - body.worldCenterOfMass;
            retry -= deltaTime;
            refresh -= deltaTime;
            stalled = (body.position - previous).sqrMagnitude < 0.000004f ? stalled + deltaTime : 0f;
            previous = body.position;
            if ((goal - target).sqrMagnitude > 0.01f)
            {
                route.Clear();
                retry = 0f;
                failures = 0;
                goal = target;
                refresh = 0f;
            }
            bool inspect = refresh <= 0f;
            if (inspect)
            {
                // Check the whole route at intervals. Check the next physical step every time.
                direct = Clear(pose, target - pose.position);
                refresh = attraction.Performance.RouteRefreshInterval;
            }
            if (direct)
                route.Clear();
            else
            {
                Vector3 next = route.Target(pose, target, inspect);
                if ((!route.Pending || inspect && !Clear(pose, next - pose.position) || stalled >= settings.RecoveryDelay)
                    && retry <= 0f && searches > 0)
                {
                    // Share the search budget across bodies and wait longer after failed routes.
                    searches--;
                    failures = route.Build(pose, target, settings.PathSpacing) ? 0 : Mathf.Min(failures + 1, 3);
                    retry = settings.RecoveryDelay * (1 << failures);
                }
                if (route.Pending)
                {
                    Vector3 difference = route.Target(pose, target, false) - pose.position;
                    float distance = difference.magnitude;
                    float speed = Mathf.Min(attraction.MaximumSpeed * settings.SlideSpeed,
                        Mathf.Min(Mathf.Sqrt(2f * attraction.Acceleration * distance), distance / deltaTime));
                    velocity = Vector3.MoveTowards(body.linearVelocity, difference.normalized * speed,
                        attraction.Acceleration * deltaTime);
                }
                else
                    velocity = Vector3.MoveTowards(body.linearVelocity, Vector3.zero, attraction.Acceleration * deltaTime);
            }
            // Limit the velocity into the nearest obstacle for this step so the body can still slide along it.
            float travel = velocity.magnitude * deltaTime;
            if (Sweep(pose, velocity.normalized, travel, out RaycastHit contact))
            {
                refresh = 0f;
                float into = Mathf.Max(0f, -Vector3.Dot(velocity, contact.normal));
                float allowed = Mathf.Max(0f, contact.distance - settings.Padding) / deltaTime
                    * Mathf.Max(0f, -Vector3.Dot(velocity.normalized, contact.normal));
                if (into > allowed)
                    velocity += contact.normal * (into - allowed);
                if (stalled >= settings.RecoveryDelay)
                    velocity += contact.normal * (settings.Bounce * settings.EscapeSpeed);
            }
            // Push out of overlaps after too long without progress.
            if (stalled >= settings.RecoveryDelay)
            {
                velocity += Separation(pose) * settings.EscapeSpeed;
                stalled = 0f;
            }
            return Vector3.ClampMagnitude(velocity, attraction.MaximumSpeed);
        }

        /// <summary>Checks whether the body fits along one straight move from the supplied pose.</summary>
        /// <param name="pose">Virtual start pose without moving the real body.</param>
        /// <param name="difference">Requested world translation.</param>
        /// <returns>True when all active compound shapes can follow this segment.</returns>
        internal bool Clear(Pose pose, Vector3 difference)
        {
            return !Sweep(pose, difference.normalized, difference.magnitude, out _);
        }

        #endregion
        #region Collision Queries

        /// <summary>Sweeps the body's shapes and returns the closest contact that blocks the move.</summary>
        /// <param name="pose">Current body pose.</param>
        /// <param name="direction">Normalized requested motion.</param>
        /// <param name="distance">Distance to inspect.</param>
        /// <param name="nearest">Receives the earliest blocking contact.</param>
        /// <returns>True when a solid collider blocks this direction.</returns>
        private bool Sweep(Pose pose, Vector3 direction, float distance, out RaycastHit nearest)
        {
            nearest = default;
            float closest = float.PositiveInfinity;
            if (direction.sqrMagnitude < 0.5f || distance <= 0f)
                return false;
            foreach (CarryShape shape in shapes)
            {
                if (!shape.Active)
                    continue;
                int count;
                // Grow the reusable hit buffer when full so the sweep can check every result.
                while ((count = shape.Cast(pose, direction, distance + settings.Padding, hits)) == hits.Length)
                    Array.Resize(ref hits, checked(hits.Length * 2));
                for (int index = 0; index < count; index++)
                    if (hits[index].distance < closest && Vector3.Dot(direction, hits[index].normal) < -0.001f
                        && Blocks(shape.Collider, hits[index].collider))
                    {
                        nearest = hits[index];
                        closest = nearest.distance;
                    }
            }
            return closest < float.PositiveInfinity;
        }

        /// <summary>Combines the directions needed to push the body out of overlaps.</summary>
        /// <param name="pose">Current body pose.</param>
        /// <returns>Combined finite separation direction, or zero when the body is not embedded.</returns>
        private Vector3 Separation(Pose pose)
        {
            Vector3 direction = Vector3.zero;
            // Weight each separation direction by penetration depth.
            foreach (CarryShape shape in shapes)
            {
                if (!shape.Active)
                    continue;
                int count;
                while ((count = shape.Overlap(pose, overlaps)) == overlaps.Length)
                    Array.Resize(ref overlaps, checked(overlaps.Length * 2));
                for (int index = 0; index < count; index++)
                    if (Blocks(shape.Collider, overlaps[index]) && shape.Penetrates(pose, overlaps[index], out Vector3 normal, out float depth))
                        direction += normal * (depth + settings.Padding);
            }
            return direction.normalized;
        }

        /// <summary>Checks whether a hit can block the body given the stream and collision filters.</summary>
        /// <param name="shape">Attracted body's collider.</param>
        /// <param name="other">Potential obstacle.</param>
        /// <returns>True when the obstacle can physically block this shape.</returns>
        private bool Blocks(Collider shape, Collider other)
        {
            return other != null && other.attachedRigidbody != body
                && !run.IsStreamBody(other.attachedRigidbody)
                && ((body.excludeLayers.value | shape.excludeLayers.value) & 1 << other.gameObject.layer) == 0
                && (other.excludeLayers.value & 1 << shape.gameObject.layer) == 0
                && !Physics.GetIgnoreLayerCollision(shape.gameObject.layer, other.gameObject.layer)
                && !Physics.GetIgnoreCollision(shape, other);
        }

        #endregion
        #endregion
    }
}
