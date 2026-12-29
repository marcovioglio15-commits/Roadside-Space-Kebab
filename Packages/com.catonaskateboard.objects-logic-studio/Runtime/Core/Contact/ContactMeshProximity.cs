using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Tests a convex shape against a concave surface, such as a furnace opening.</summary>
    internal static class ContactMeshProximity
    {
        #region State

        private static readonly Vector3[] directions = CreateDirections();

        #endregion
        #region Methods
        #region Geometry

        /// <summary>Tests overlap at the current pose and at sample positions inside the tolerance.</summary>
        /// <param name="first">First contact surface.</param>
        /// <param name="second">Second contact surface.</param>
        /// <param name="tolerance">Maximum virtual translation allowed to establish contact.</param>
        /// <returns>True when a supported convex participant overlaps the surface within tolerance.</returns>
        internal static bool Touches(Collider first, Collider second, float tolerance)
        {
            // Put the convex shape first. Two concave meshes cannot use this penetration test.
            if (first is MeshCollider { convex: false })
                (first, second) = (second, first);
            if (first is MeshCollider { convex: false })
                return false;
            if (Overlaps(first, second, Vector3.zero))
                return true;
            if (tolerance <= 0f)
                return false;
            // Test temporary poses at the tolerance distance without moving either collider.
            foreach (Vector3 direction in directions)
                if (Overlaps(first, second, direction * tolerance))
                    return true;
            return false;
        }

        /// <summary>Finds the first touching pose along a short approach to a visible mesh.</summary>
        /// <param name="piece">Convex collider approaching the mesh.</param>
        /// <param name="mesh">Query collider built from the visible renderer.</param>
        /// <param name="direction">World direction toward the surface, normalized.</param>
        /// <param name="reach">Maximum distance to search in metres.</param>
        /// <param name="offset">Translation that puts the piece just outside the first overlap.</param>
        /// <returns>True when the approach reaches the actual mesh.</returns>
        internal static bool TryApproach(Collider piece, MeshCollider mesh, Vector3 direction, float reach, out Vector3 offset)
        {
            offset = Vector3.zero;
            if (Overlaps(piece, mesh, offset))
                return true;
            int samples = Mathf.Max(1, Mathf.CeilToInt(reach / 0.004f));
            float outside = 0f;
            for (int index = 1; index <= samples; index++)
            {
                float inside = reach * index / samples;
                if (!Overlaps(piece, mesh, direction * inside))
                {
                    outside = inside;
                    continue;
                }
                // Refine from the first crossing without moving either collider in the physics scene.
                for (int refinement = 0; refinement < 6; refinement++)
                {
                    float middle = (outside + inside) * 0.5f;
                    if (Overlaps(piece, mesh, direction * middle))
                        inside = middle;
                    else
                        outside = middle;
                }
                offset = direction * outside;
                return true;
            }
            return false;
        }

        /// <summary>Tests overlap as if the convex shape moved by this offset.</summary>
        /// <param name="first">Convex participant.</param>
        /// <param name="second">Static or kinematic concave surface.</param>
        /// <param name="offset">Virtual world translation.</param>
        /// <returns>True when the two exact shapes overlap.</returns>
        private static bool Overlaps(Collider first, Collider second, Vector3 offset)
        {
            return Physics.ComputePenetration(first, first.transform.position + offset, first.transform.rotation,
                second, second.transform.position, second.transform.rotation, out _, out _);
        }

        /// <summary>Builds the 26 directions used to search around the contact.</summary>
        /// <returns>Unit directions covering the surrounding cube.</returns>
        private static Vector3[] CreateDirections()
        {
            Vector3[] result = new Vector3[26];
            int index = 0;
            for (int x = -1; x <= 1; x++)
                for (int y = -1; y <= 1; y++)
                    for (int z = -1; z <= 1; z++)
                        if (x != 0 || y != 0 || z != 0)
                            result[index++] = new Vector3(x, y, z).normalized;
            return result;
        }

        #endregion
        #endregion
    }
}
