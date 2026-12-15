using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Groups mesh triangles by bounds so a drop ray can skip most of the mesh. The bounds can follow a skin pose.</summary>
    internal sealed class SprayTriangleTree
    {
        #region State
        /// <summary>Stores bounds for two child nodes or a small group of triangles.</summary>
        private struct Node
        {
            internal Bounds Bounds;
            internal int First;
            internal int Right;
            internal int Count;
        }

        /// <summary>Orders triangles by their centers along the axis used for the next split.</summary>
        private sealed class CentroidOrder : IComparer<int>
        {
            internal Vector3[] Points;
            internal int Axis;

            #region Methods
            /// <summary>Orders two triangles by the position of their centroids.</summary>
            /// <param name="first">First face index.</param>
            /// <param name="second">Second face index.</param>
            /// <returns>Negative if the first center is lower, positive if it is higher, or zero if they match.</returns>
            public int Compare(int first, int second) => Points[first][Axis].CompareTo(Points[second][Axis]);
            #endregion
        }

        private const int leafSize = 8;
        private readonly SprayMeshData mesh;
        private readonly int[] order;
        private readonly Node[] nodes;

        #endregion
        #region Methods
        #region Construction
        /// <summary>Builds the tree from a rigid mesh or the first baked skin pose.</summary>
        /// <param name="mesh">Vertex positions and triangle indices.</param>
        internal SprayTriangleTree(SprayMeshData mesh)
        {
            this.mesh = mesh;
            order = new int[mesh.Faces.Length];
            if (order.Length == 0)
            {
                nodes = Array.Empty<Node>();
                return;
            }
            // Calculate centers once for the sorts during this build.
            CentroidOrder centroids = new CentroidOrder { Points = new Vector3[order.Length] };
            for (int face = 0; face < order.Length; face++)
            {
                order[face] = face;
                SprayTriangle triangle = mesh.Faces[face];
                centroids.Points[face] = (mesh.Vertices[triangle.A] + mesh.Vertices[triangle.B] + mesh.Vertices[triangle.C]) / 3f;
            }
            List<Node> partition = new List<Node>();
            Build(partition, centroids, 0, order.Length);
            nodes = partition.ToArray();
        }

        /// <summary>Splits a group in half until each leaf has at most eight triangles.</summary>
        /// <param name="partition">Nodes built so far.</param>
        /// <param name="centroids">Triangle centers used to sort before a split.</param>
        /// <param name="first">First triangle in the ordered range.</param>
        /// <param name="count">Triangles in the range.</param>
        private void Build(List<Node> partition, CentroidOrder centroids, int first, int count)
        {
            int current = partition.Count;
            partition.Add(default);
            if (count <= leafSize)
            {
                partition[current] = new Node { First = first, Count = count, Bounds = TriangleBounds(first, count) };
                return;
            }

            // Split along the axis with the largest spread to keep nearby triangles together.
            Bounds bounds = new Bounds(centroids.Points[order[first]], Vector3.zero);
            for (int index = first + 1; index < first + count; index++)
                bounds.Encapsulate(centroids.Points[order[index]]);
            Vector3 size = bounds.size;
            centroids.Axis = size.x > size.y ? (size.x > size.z ? 0 : 2) : (size.y > size.z ? 1 : 2);
            Array.Sort(order, first, count, centroids);
            int half = count / 2;
            int left = partition.Count;
            Build(partition, centroids, first, half);
            int right = partition.Count;
            Build(partition, centroids, first + half, count - half);
            bounds = partition[left].Bounds;
            bounds.Encapsulate(partition[right].Bounds);
            partition[current] = new Node { First = left, Right = right, Bounds = bounds };
        }

        /// <summary>Fits the same groups to the new skin positions.</summary>
        internal void Refit()
        {
            // Start at the end so each parent can use its children's updated bounds.
            for (int index = nodes.Length - 1; index >= 0; index--)
            {
                ref Node node = ref nodes[index];
                if (node.Count > 0)
                    node.Bounds = TriangleBounds(node.First, node.Count);
                else
                {
                    node.Bounds = nodes[node.First].Bounds;
                    node.Bounds.Encapsulate(nodes[node.Right].Bounds);
                }
            }
        }

        /// <summary>Wraps the triangles in one leaf using their current vertex positions.</summary>
        /// <param name="first">Index of the first face in the leaf's sorted range.</param>
        /// <param name="count">Number of faces in the leaf.</param>
        /// <returns>Bounds including all triangle corners.</returns>
        private Bounds TriangleBounds(int first, int count)
        {
            List<Vector3> vertices = mesh.Vertices;
            Bounds bounds = new Bounds(vertices[mesh.Faces[order[first]].A], Vector3.zero);
            for (int index = first; index < first + count; index++)
            {
                SprayTriangle face = mesh.Faces[order[index]];
                bounds.Encapsulate(vertices[face.A]);
                bounds.Encapsulate(vertices[face.B]);
                bounds.Encapsulate(vertices[face.C]);
            }
            return bounds;
        }
        #endregion
        #region Queries
        /// <summary>Finds the closest visible triangle within the ray's travel limit.</summary>
        /// <param name="surface">Receiver whose materials decide which triangles can be hit.</param>
        /// <param name="ray">Ray in mesh space.</param>
        /// <param name="distance">Maximum travel in mesh units.</param>
        /// <param name="hit">Triangle contact, or an empty result.</param>
        /// <returns>True when a visible face intersects the segment.</returns>
        internal bool Raycast(SpraySurface surface, Ray ray, float distance, out SpraySurfaceHit hit)
        {
            hit = new SpraySurfaceHit { Distance = distance };
            if (nodes.Length > 0)
                Visit(0, surface, ray, ref hit);
            return hit.Surface != null;
        }

        /// <summary>Checks whether the ray starts inside or can reach the bounds within its travel limit.</summary>
        /// <param name="bounds">Bounds in the same space as the ray.</param>
        /// <param name="ray">Ray being tested.</param>
        /// <param name="distance">Maximum distance to the first possible contact.</param>
        /// <returns>True when the segment overlaps the bounds.</returns>
        internal static bool InRange(in Bounds bounds, Ray ray, float distance) =>
            bounds.IntersectRay(ray, out float near) && near <= distance || bounds.Contains(ray.origin);

        /// <summary>Skips branches farther away than the closest accepted hit.</summary>
        /// <param name="index">Current tree node.</param>
        /// <param name="surface">Receiver that supplies the face materials.</param>
        /// <param name="ray">Ray in mesh space.</param>
        /// <param name="hit">Closest visible hit so far. Replaced if a nearer face is hit.</param>
        private void Visit(int index, SpraySurface surface, Ray ray, ref SpraySurfaceHit hit)
        {
            ref readonly Node node = ref nodes[index];
            if (!InRange(node.Bounds, ray, hit.Distance))
                return;
            if (node.Count == 0)
            {
                Visit(node.First, surface, ray, ref hit);
                Visit(node.Right, surface, ray, ref hit);
                return;
            }
            for (int face = node.First; face < node.First + node.Count; face++)
                Intersect(order[face], surface, ray, ref hit);
        }

        /// <summary>Tests a triangle and skips hits on hidden sides or holes in the material.</summary>
        /// <param name="index">Face in the original mesh order.</param>
        /// <param name="surface">Receiver that supplies the face material.</param>
        /// <param name="ray">Ray in mesh space.</param>
        /// <param name="hit">Nearest accepted contact.</param>
        private void Intersect(int index, SpraySurface surface, Ray ray, ref SpraySurfaceHit hit)
        {
            SprayTriangle face = mesh.Faces[index];
            ref readonly SprayFaceMaterial material = ref surface.Material(face.Slot);
            if (!material.Visible)
                return;
            // Use the vertex order to find the side hit. Skip rays that run along the face.
            Vector3 origin = mesh.Vertices[face.A];
            Vector3 first = mesh.Vertices[face.B] - origin;
            Vector3 second = mesh.Vertices[face.C] - origin;
            Vector3 normal = Vector3.Cross(first, second);
            float determinant = -Vector3.Dot(ray.direction, normal);
            bool reverse = determinant < 0f;
            float normalSquared = normal.sqrMagnitude;
            if (determinant * determinant <= normalSquared * 0.000000000001f || !material.Faces(reverse))
                return;
            Vector3 delta = ray.origin - origin;
            float inverse = 1f / determinant;
            float u = Vector3.Dot(delta, Vector3.Cross(ray.direction, second)) * inverse;
            Vector3 cross = Vector3.Cross(delta, first);
            float v = Vector3.Dot(ray.direction, cross) * inverse;
            const float edge = 0.00001f;
            if (u < -edge || v < -edge || u + v > 1f + edge)
                return;
            float distance = Vector3.Dot(second, cross) * inverse;
            if (!float.IsFinite(distance) || distance < 0f || distance > hit.Distance)
                return;

            // Use the same triangle weights to sample the mask and attach the mark.
            Vector3 weights = new Vector3(1f - u - v, u, v);
            if (material.HasMask && mesh.UV.Length > 0 && !material.Includes(mesh.UV[face.A] * weights.x
                + mesh.UV[face.B] * weights.y + mesh.UV[face.C] * weights.z))
                return;
            float length = Mathf.Sqrt(normalSquared);
            hit = new SpraySurfaceHit { Surface = surface, Triangle = index, Barycentric = weights, Distance = distance,
                Point = ray.GetPoint(distance), Normal = normal / (reverse ? -length : length) };
        }
        #endregion
        #endregion
    }
}
