using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Finds a nearby magnet pose with room for the item.</summary>
    internal sealed class ContactMagnetPlacement
    {
        #region State

        private const float Clearance = 0.005f;
        private const int SearchLimit = 128;
        private readonly List<Vector3> candidates = new List<Vector3>(SearchLimit);

        #endregion
        #region Methods
        #region Geometry

        /// <summary>Measures the active colliders owned by the item before it docks.</summary>
        /// <param name="item">Item about to be docked.</param>
        /// <returns>Bounds enclosing the colliders in item-local space.</returns>
        internal static Bounds Capture(ObjectItem item)
        {
            // Combine the bounds of all colliders that belong to this item.
            Bounds bounds = new Bounds();
            bool found = false;
            foreach (Collider collider in item.GetComponentsInChildren<Collider>())
                if (collider.enabled && item.Owns(collider.transform))
                {
                    Bounds local = TransformBounds(collider.bounds, item.transform.worldToLocalMatrix);
                    if (found)
                        bounds.Encapsulate(local);
                    else
                    {
                        bounds = local;
                        found = true;
                    }
                }
            return found ? bounds : new Bounds(Vector3.zero, Vector3.one * 0.01f);
        }

        /// <summary>Transforms all eight corners to find the bounds in another space.</summary>
        /// <param name="bounds">Original enclosing volume.</param>
        /// <param name="matrix">Transformation into the destination space.</param>
        /// <returns>Axis-aligned destination volume enclosing every transformed corner.</returns>
        internal static Bounds TransformBounds(Bounds bounds, Matrix4x4 matrix)
        {
            Bounds result = new Bounds(matrix.MultiplyPoint3x4(bounds.center), Vector3.zero);
            for (int corner = 0; corner < 8; corner++)
                result.Encapsulate(matrix.MultiplyPoint3x4(bounds.center + Vector3.Scale(bounds.extents,
                    new Vector3((corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f))));
            return result;
        }

        /// <summary>Looks for the closest tested pivot that clears the other magnet items and their targets.</summary>
        /// <param name="shape">Item-local volume.</param>
        /// <param name="position">Preferred world pivot.</param>
        /// <param name="rotation">Proposed world orientation.</param>
        /// <param name="scale">Unchanged world scale.</param>
        /// <param name="held">Existing docking operations.</param>
        /// <param name="self">Lease excluded while correcting its own motion.</param>
        /// <param name="placed">Receives the closest tested disjoint world pivot.</param>
        /// <returns>True when the search finds a pose with no overlapping magnet bounds.</returns>
        internal bool TryPlace(Bounds shape, Vector3 position, Quaternion rotation, Vector3 scale,
            List<ContactMagnetLease> held, ContactMagnetLease self, out Vector3 placed)
        {
            // Reuse the search list and test positions by distance from the preferred pivot.
            candidates.Clear();
            candidates.Add(position);
            for (int head = 0; head < candidates.Count && head < SearchLimit; head++)
            {
                int nearest = head;
                for (int index = head + 1; index < candidates.Count; index++)
                    if ((candidates[index] - position).sqrMagnitude < (candidates[nearest] - position).sqrMagnitude)
                        nearest = index;
                (candidates[head], candidates[nearest]) = (candidates[nearest], candidates[head]);
                Vector3 candidate = candidates[head];
                Bounds bounds = TransformBounds(shape, Matrix4x4.TRS(candidate, rotation, scale));
                bool clear = true;
                // Try positions around any occupied bounds this candidate hits.
                foreach (ContactMagnetLease lease in held)
                {
                    if (lease == self || !lease.Alive)
                        continue;
                    Bounds obstacle = lease.TargetBounds;
                    if (!bounds.Intersects(obstacle))
                        obstacle = lease.CurrentBounds;
                    if (!bounds.Intersects(obstacle))
                        continue;
                    clear = false;
                    Expand(candidate, bounds, obstacle);
                }
                if (!clear)
                    continue;
                placed = candidate;
                return true;
            }
            placed = position;
            return false;
        }

        /// <summary>Adds candidate pivots that would clear one side of the occupied bounds.</summary>
        /// <param name="position">Current candidate pivot.</param>
        /// <param name="bounds">Candidate collision volume.</param>
        /// <param name="obstacle">Intersecting occupied volume.</param>
        private void Expand(Vector3 position, Bounds bounds, Bounds obstacle)
        {
            // Try both sides of each axis, while keeping the candidate list bounded.
            for (int axis = 0; axis < 3; axis++)
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 candidate = position;
                    candidate[axis] += side < 0 ? obstacle.min[axis] - bounds.max[axis] - Clearance
                        : obstacle.max[axis] - bounds.min[axis] + Clearance;
                    if (candidates.Count < SearchLimit && !candidates.Contains(candidate))
                        candidates.Add(candidate);
                }
        }

        #endregion
        #endregion
    }
}
