using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Follows the carry pose and stops or slides the held object at solid obstacles.</summary>
    internal sealed class CarryMotion
    {
        #region State

        private readonly RaycastHit[] hits = new RaycastHit[64];
        private readonly Collider[] overlaps = new Collider[64];
        private CarryShape[] shapes;
        private Rigidbody body;
        private Transform player;
        private Vector3 contactRotation;
        private Vector3 contactTarget;
        private Vector3 contactNormal;
        private float contactClearTime;
        private float reach;
        private Vector3 previousTarget;
        private Vector3 recoveryVelocity;
        private bool tracking;
        private bool blocked;
        private Vector3 blockedNormal;
        private Vector3 blockedPosition;
        private const float separationMargin = 0.001f;

        #endregion

        #region Properties

        /// <summary>Estimated impulse when carry motion first hits an obstacle.</summary>
        internal float ImpactImpulse { get; private set; }
        /// <summary>Obstacle that received that impulse, used by collision audio.</summary>
        internal Collider ImpactCollider { get; private set; }

        #endregion

        #region Methods

        #region Binding

        /// <summary>Builds the shape cache at pickup or when an appearance change replaces colliders.</summary>
        /// <param name="owner">Body that will follow the carry pose.</param>
        /// <param name="colliders">Current colliders owned by the body.</param>
        /// <param name="observer">Player root, whose colliders cannot block the item.</param>
        /// <param name="resetImpact">True for a new pickup. False keeps contact history after a geometry change.</param>
        internal void Bind(Rigidbody owner, Collider[] colliders, Transform observer, bool resetImpact = true)
        {
            body = owner;
            player = observer;
            contactRotation = Vector3.zero;
            contactTarget = contactNormal = Vector3.zero;
            contactClearTime = 0f;
            reach = 0f;
            tracking = false;
            if (resetImpact)
                blocked = false;
            ImpactImpulse = 0f;
            ImpactCollider = null;
            recoveryVelocity = Vector3.zero;
            // Cache the shapes and the farthest point used to limit rotation corrections.
            shapes = new CarryShape[colliders.Length];
            for (int index = 0; index < colliders.Length; index++)
            {
                shapes[index] = new CarryShape(colliders[index], body);
                reach = Mathf.Max(reach, shapes[index].Reach);
            }
        }

        #endregion

        #region Motion

        /// <summary>Checks how far one weapon slot can move forward before the rack must pull back.</summary>
        /// <param name="start">Slot pose at the back of the travel range.</param>
        /// <param name="forward">Unit direction the slot extends along.</param>
        /// <param name="distance">Maximum extension in metres.</param>
        /// <param name="padding">Gap to leave before an obstacle.</param>
        /// <returns>Allowed travel in metres, or a negative value if the starting pose overlaps.</returns>
        internal float RackTravel(Pose start, Vector3 forward, float distance, float padding)
        {
            if (!Clear(start))
                return -1f;
            return distance > 0f ? Sweep(start, forward, distance, padding, out _, out _, out _) : 0f;
        }

        /// <summary>Finds a clear hold pose by sliding along walls and checking the turn in steps.</summary>
        /// <param name="target">Requested position and rotation after pickup easing.</param>
        /// <param name="settings">Carry speed, clearance and contact tilt.</param>
        /// <param name="deltaTime">Seconds since the last frame.</param>
        /// <param name="instant">True to try placing directly at the carry pose first.</param>
        /// <param name="followAnchor">True to let an equipped weapon follow the arm's full motion.</param>
        /// <returns>Allowed position and rotation in world space.</returns>
        internal Pose Resolve(Pose target, GrabSettings settings, float deltaTime, bool instant, bool followAnchor)
        {
            // Update the obstacle colliders before testing where the held item can move.
            Physics.SyncTransforms();
            ImpactImpulse = 0f;
            ImpactCollider = null;
            if (instant)
            {
                // Try the destination first. The object can start in a pile.
                Pose placement = target;
                float clearanceBudget = Mathf.Max(reach, settings.CollisionPadding);
                if (Separate(ref placement, ref clearanceBudget))
                {
                    previousTarget = target.position;
                    tracking = true;
                    recoveryVelocity = Vector3.zero;
                    blocked = false;
                    return placement;
                }
            }
            if (blocked && Vector3.Dot(body.position - blockedPosition, blockedNormal) > settings.CollisionPadding + separationMargin)
                blocked = false;
            Pose pose = new Pose(body.position, body.rotation);
            // Follow this frame's anchor movement. Ease only the gap left by earlier contact.
            Vector3 anchorStep = tracking && !instant ? target.position - previousTarget : Vector3.zero;
            Vector3 remaining = tracking && !instant ? anchorStep + Vector3.SmoothDamp(pose.position, previousTarget, ref recoveryVelocity,
                2f / settings.RecoveryResponse, settings.FollowSpeed, deltaTime) - pose.position : target.position - pose.position;
            previousTarget = target.position;
            tracking = true;
            float budget = instant ? float.PositiveInfinity : settings.FollowSpeed * deltaTime;
            if (followAnchor)
                budget = Mathf.Max(budget, anchorStep.magnitude);
            Vector3 origin = pose.position;
            if (!Separate(ref pose, ref budget))
                return pose;
            remaining = Vector3.ClampMagnitude(remaining - (pose.position - origin), budget);
            contactClearTime -= deltaTime;
            // Try up to three slides so the object can move along floors, walls and corners.
            for (int pass = 0; pass < 3 && remaining.sqrMagnitude > 0.00000001f; pass++)
            {
                float distance = remaining.magnitude;
                float travel = Sweep(pose, remaining / distance, distance, settings.CollisionPadding,
                    out Vector3 normal, out Vector3 point, out Collider obstacle);
                pose.position += remaining * (travel / distance);
                budget = Mathf.Max(0f, budget - travel);
                if (travel >= distance)
                    break;
                // Estimate an impact for audio when the first contact is new.
                if (pass == 0)
                {
                    if (!instant && deltaTime > 0f && (!blocked || Vector3.Dot(normal, blockedNormal) < 0.95f))
                    {
                        ImpactImpulse = body.mass * Mathf.Max(0f, -Vector3.Dot(remaining, normal)) / deltaTime;
                        ImpactCollider = obstacle;
                    }
                    blocked = true;
                    blockedNormal = normal;
                    blockedPosition = pose.position;
                }
                // Remove speed into the wall so it cannot build up and jump at an edge.
                recoveryVelocity = Vector3.ProjectOnPlane(recoveryVelocity, normal);
                if (settings.ContactRotation && pass == 0)
                {
                    // Set tilt once for this surface, even if the contact point moves.
                    if (contactClearTime <= 0f || Vector3.Dot(normal, contactNormal) < 0.95f)
                        contactTarget = Vector3.ClampMagnitude(Vector3.Cross(point - pose.position, normal) / Mathf.Max(reach, 0.001f)
                            * settings.ContactAngle * Mathf.Clamp01((distance - travel) / Mathf.Max(deltaTime * settings.FollowSpeed, 0.001f)),
                            settings.ContactAngle);
                    contactNormal = normal;
                    contactClearTime = Mathf.Max(0.05f, 1f / settings.ContactResponse);
                }
                remaining = Vector3.ProjectOnPlane(remaining * (1f - travel / distance), normal);
            }
            if (!Separate(ref pose, ref budget))
                return pose;
            // Check intermediate turns so long objects cannot rotate through thin walls.
            if (contactClearTime <= 0f)
                contactTarget = Vector3.zero;
            contactRotation = settings.ContactRotation
                ? Vector3.Lerp(contactRotation, contactTarget, 1f - Mathf.Exp(-settings.ContactResponse * deltaTime)) : Vector3.zero;
            Quaternion requestedRotation = Quaternion.Euler(contactRotation) * target.rotation;
            Quaternion rotation = instant ? target.rotation : followAnchor ? requestedRotation
                : Quaternion.RotateTowards(pose.rotation, requestedRotation, settings.RotationSpeed * deltaTime);
            float angle = Quaternion.Angle(pose.rotation, rotation);
            if (angle <= 0.001f)
                return pose;
            int steps = Mathf.Max(1, Mathf.CeilToInt(angle / 2f));
            if (followAnchor)
                steps = Mathf.Min(steps, 24);
            Quaternion start = pose.rotation;
            // Share one correction budget across the turn, based on how far the shape's edge moves.
            budget = Mathf.Min(budget, reach * angle * Mathf.Deg2Rad + separationMargin * steps);
            for (int step = 1; step <= steps; step++)
            {
                Pose candidate = new Pose(pose.position, Quaternion.Slerp(start, rotation, (float)step / steps));
                // Separate by the overlap amount so small turns do not add visible steps.
                if (!Separate(ref candidate, ref budget))
                    break;
                pose = candidate;
            }
            return pose;
        }

        /// <summary>Finds the first obstacle on the path of any owned collider.</summary>
        /// <param name="pose">Body pose where the sweep starts.</param>
        /// <param name="direction">Unit direction of travel.</param>
        /// <param name="distance">Requested travel in metres.</param>
        /// <param name="padding">Gap to leave before an obstacle.</param>
        /// <param name="normal">Surface normal of the closest blocker.</param>
        /// <param name="point">World contact point used to set tilt.</param>
        /// <param name="obstacle">Closest blocking collider, used by impact audio.</param>
        /// <returns>Allowed travel in metres.</returns>
        private float Sweep(Pose pose, Vector3 direction, float distance, float padding, out Vector3 normal, out Vector3 point, out Collider obstacle)
        {
            // Stop the move if a full hit array may have missed a closer blocker.
            normal = -direction;
            point = pose.position;
            obstacle = null;
            float allowed = distance;
            foreach (CarryShape shape in shapes)
            {
                if (!shape.Active)
                    continue;
                int count = shape.Cast(pose, direction, distance + padding, hits);
                if (count == hits.Length)
                    return 0f;
                for (int index = 0; index < count; index++)
                {
                    // Keep the closest hit that faces into the move.
                    RaycastHit hit = hits[index];
                    float approach = -Vector3.Dot(direction, hit.normal);
                    if (!(approach > 0.0001f) || !Blocks(shape.Collider, hit.collider))
                        continue;
                    float travel = Mathf.Max(0f, hit.distance - (padding + shape.Inset(pose, hit.normal)) / approach);
                    if (travel >= allowed)
                        continue;
                    allowed = travel;
                    normal = hit.normal;
                    point = hit.distance > 0f ? hit.point : pose.position;
                    obstacle = hit.collider;
                }
            }
            return allowed;
        }

        /// <summary>Moves the test pose out of solid overlaps until it is clear or runs out of travel.</summary>
        /// <param name="pose">Body pose that receives overlap corrections.</param>
        /// <param name="budget">Metres left for all corrections this frame.</param>
        /// <returns>True if the corrected pose is clear.</returns>
        private bool Separate(ref Pose pose, ref float budget)
        {
            // A correction for one collider can move another into a wall. Check up to three times.
            for (int pass = 0; pass < 3; pass++)
            {
                bool moved = false;
                foreach (CarryShape shape in shapes)
                {
                    if (!shape.Active)
                        continue;
                    int count = shape.Overlap(pose, overlaps);
                    if (count == overlaps.Length)
                        return false;
                    for (int index = 0; index < count; index++)
                        if (Blocks(shape.Collider, overlaps[index])
                            && shape.Penetrates(pose, overlaps[index], out Vector3 direction, out float distance))
                        {
                            float correction = Mathf.Min(distance + separationMargin, budget);
                            pose.position += direction * correction;
                            budget -= correction;
                            if (budget <= 0f)
                                return Clear(pose);
                            moved = true;
                        }
                }
                if (!moved)
                    return true;
            }
            return Clear(pose);
        }

        /// <summary>Tests the proposed pose against solid colliders in the scene.</summary>
        /// <param name="pose">Candidate position and rotation.</param>
        /// <returns>True if every active shape is clear.</returns>
        private bool Clear(Pose pose)
        {
            // Test the actual convex mesh here. The earlier sweep uses its bounding box.
            foreach (CarryShape shape in shapes)
            {
                if (!shape.Active)
                    continue;
                int count = shape.Overlap(pose, overlaps);
                if (count == overlaps.Length)
                    return false;
                for (int index = 0; index < count; index++)
                    if (Blocks(shape.Collider, overlaps[index]) && shape.Penetrates(pose, overlaps[index], out _, out _))
                        return false;
            }
            return true;
        }

        /// <summary>Checks whether the collision rules let an obstacle block this held object.</summary>
        /// <param name="owned">Collider on the held body.</param>
        /// <param name="other">World collider returned by a query.</param>
        /// <returns>True when this pair can block the held object.</returns>
        private bool Blocks(Collider owned, Collider other)
        {
            // Skip the player, other objects carried by them and ignored pairs or layers.
            return other != null && other.attachedRigidbody != body && !other.transform.IsChildOf(player)
                && !(other.attachedRigidbody is Rigidbody target && target.TryGetComponent(out ObjectGrab carried) && carried.Carrier == player && player != null)
                && !Physics.GetIgnoreLayerCollision(owned.gameObject.layer, other.gameObject.layer)
                && !Physics.GetIgnoreCollision(owned, other);
        }

        #endregion

        #endregion
    }
}
