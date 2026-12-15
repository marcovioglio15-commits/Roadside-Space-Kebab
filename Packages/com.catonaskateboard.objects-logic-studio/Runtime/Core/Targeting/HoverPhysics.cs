using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Finds owned collider hits and checks whether a solid obstacle blocks sight.</summary>
    internal sealed class HoverPhysics
    {
        #region State

        private readonly RaycastHit[] hits = new RaycastHit[64];
        private readonly Collider[] overlaps = new Collider[16];
        private bool overflowReported;

        #endregion

        #region Methods

        #region Queries

        /// <summary>Finds the nearest cursor intersection on the cached collider hierarchy.</summary>
        /// <param name="ray">Ray from the current cursor pixel.</param>
        /// <param name="colliders">Object colliders captured when the interaction activated.</param>
        /// <param name="cameraMask">Layers actually rendered by the observing camera.</param>
        /// <param name="distance">Camera-to-player distance plus the permitted player range.</param>
        /// <param name="point">Receives the nearest hit position.</param>
        /// <param name="solidOnly">Ignore trigger colliders when an action requires a physical surface hit.</param>
        /// <returns>True when an enabled owned collider was hit.</returns>
        internal static bool TryCursorHit(Ray ray, IReadOnlyList<Collider> colliders, int cameraMask, float distance, out Vector3 point, bool solidOnly = false)
        {
            // Test the target's colliders directly so its triggers can be valid aim surfaces.
            point = default;
            bool found = false;
            for (int index = 0; index < colliders.Count; index++)
            {
                Collider collider = colliders[index];
                if (collider != null && collider.enabled && (!solidOnly || !collider.isTrigger) && collider.gameObject.activeInHierarchy
                    && (cameraMask & (1 << collider.gameObject.layer)) != 0
                    && collider.Raycast(ray, out RaycastHit hit, distance))
                {
                    distance = hit.distance;
                    point = hit.point;
                    found = true;
                }
            }
            return found;
        }

        /// <summary>Checks the entire sight segment while ignoring the player and the target's own colliders.</summary>
        /// <param name="observer">Camera, player and warning context.</param>
        /// <param name="target">Object whose hierarchy must not obstruct its own anchor.</param>
        /// <param name="point">Anchor or exact cursor-hit position.</param>
        /// <returns>True only when all relevant colliders are known and none blocks sight.</returns>
        internal bool HasSight(HoverObserver observer, ObjectHover target, Vector3 point)
        {
            return HasSight(observer, target.transform, point, target.Settings.ObstacleMask);
        }

        /// <summary>Checks visibility for any object interaction using its own obstacle mask.</summary>
        /// <param name="observer">Camera, player and physics-scene context.</param>
        /// <param name="target">Hierarchy excluded from obstruction tests.</param>
        /// <param name="point">World point that must remain visible.</param>
        /// <param name="mask">Solid obstacle layers.</param>
        /// <param name="extra">Additional shapes that belong to the target without sharing its hierarchy.</param>
        /// <returns>True when no external solid collider blocks the complete sight segment.</returns>
        internal bool HasSight(HoverObserver observer, Transform target, Vector3 point, int mask, ISet<Collider> extra = null)
        {
            // Sight uses the physics scene containing the view.
            PhysicsScene scene = observer.View.gameObject.scene.GetPhysicsScene();
            Vector3 origin = observer.View.transform.position;
            Vector3 segment = point - origin;
            int count = scene.OverlapSphere(origin, 0.001f, overlaps, mask, QueryTriggerInteraction.Ignore);
            if (IsFull(count, overlaps.Length, observer))
                return false;

            // A held object can sit outside the player hierarchy and still needs to be skipped.
            Transform carried = observer.HeldObject != null ? observer.HeldObject.transform : null;
            // The overlap check catches a blocker at the camera that the ray could miss.
            for (int index = 0; index < count; index++)
                if (Blocks(overlaps[index], observer.Player, target, carried, extra))
                    return false;
            if (segment.sqrMagnitude < 0.000001f)
                return true;
            count = scene.Raycast(origin, segment.normalized, hits, segment.magnitude, mask, QueryTriggerInteraction.Ignore);
            if (IsFull(count, hits.Length, observer))
                return false;

            // Ray hits can arrive in any order. Check every returned collider.
            for (int index = 0; index < count; index++)
                if (Blocks(hits[index].collider, observer.Player, target, carried, extra))
                    return false;
            return true;
        }

        #endregion

        #region Filtering

        /// <summary>Checks whether a hit belongs to an outside obstacle rather than the player or target.</summary>
        /// <param name="collider">Collider returned by the physics scene.</param>
        /// <param name="player">Flagged player root.</param>
        /// <param name="target">Hovered object root.</param>
        /// <param name="carried">Player's held object root, or null when empty-handed.</param>
        /// <param name="extra">Additional shapes owned by the target.</param>
        /// <returns>True for an external solid collider.</returns>
        private static bool Blocks(Collider collider, Transform player, Transform target, Transform carried, ISet<Collider> extra)
        {
            return collider != null && !collider.transform.IsChildOf(player) && !collider.transform.IsChildOf(target)
                && (carried == null || !collider.transform.IsChildOf(carried))
                && !(collider.attachedRigidbody is Rigidbody body && body.TryGetComponent(out ObjectGrab grab) && player != null && grab.Carrier == player)
                && (extra == null || !extra.Contains(collider));
        }

        /// <summary>Warns once and blocks the target when the result buffer may have missed an obstacle.</summary>
        /// <param name="count">Number of populated entries.</param>
        /// <param name="capacity">Maximum entries in the reusable array.</param>
        /// <param name="context">Observer receiving the one-time diagnostic.</param>
        /// <returns>True when the query may have omitted a blocker.</returns>
        private bool IsFull(int count, int capacity, Object context)
        {
            if (count < capacity)
                return false;
            if (!overflowReported)
            {
                Debug.LogWarning("Hover visibility query buffer is full. Narrow Obstacle Mask or reduce overlapping colliders; affected labels stay hidden.", context);
                overflowReported = true;
            }
            return true;
        }

        #endregion

        #endregion
    }
}
