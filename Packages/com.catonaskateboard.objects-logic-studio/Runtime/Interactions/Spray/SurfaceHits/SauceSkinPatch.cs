using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Anchors each patch vertex to the triangle where the liquid landed.</summary>
    internal sealed class SauceSkinPatch
    {
        #region State
        private readonly List<(int Face, Vector3 Weights, bool Reverse)> anchors = new List<(int, Vector3, bool)>();
        private readonly List<Vector3> positions = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private int center;
        private float centerDistance;

        #endregion
        #region Methods
        #region Deformation
        /// <summary>Drops the old triangle bindings before the mark slot is reused.</summary>
        internal void Clear()
        {
            anchors.Clear();
            center = 0;
            centerDistance = float.PositiveInfinity;
        }

        /// <summary>Attaches a mark vertex to the hit triangle and tracks the vertex nearest the brush center.</summary>
        /// <param name="hit">Hit that supports this mark vertex.</param>
        /// <param name="normal">Mark normal in mesh space.</param>
        /// <param name="uv">Vertex position in the brush, used to find the center.</param>
        internal void Add(in SpraySurfaceHit hit, Vector3 normal, Vector2 uv)
        {
            float distance = uv.sqrMagnitude;
            if (distance < centerDistance)
            {
                center = anchors.Count;
                centerDistance = distance;
            }
            AddBinding(hit.Surface, hit.Triangle, hit.Barycentric, normal);
        }

        /// <summary>Stores where a mark vertex sits and which side of the triangle it faces.</summary>
        /// <param name="surface">Renderer surface that owns the triangle.</param>
        /// <param name="face">Triangle the vertex follows.</param>
        /// <param name="weights">Blend weights for the three triangle vertices.</param>
        /// <param name="normal">Mark normal in mesh space.</param>
        internal void AddBinding(SpraySurface surface, int face, Vector3 weights, Vector3 normal)
        {
            surface.Point(face, weights, out Vector3 front);
            anchors.Add((face, weights, Vector3.Dot(front, normal) < 0f));
        }

        /// <summary>Finds the moved mark so a new drop can refresh its lifetime.</summary>
        /// <param name="mark">Mark attached to this skin.</param>
        /// <param name="point">Current world center of the deposit.</param>
        /// <param name="normal">Current world normal on the painted side.</param>
        internal void Center(SurfaceMark mark, out Vector3 point, out Vector3 normal)
        {
            SpraySurface surface = mark.Surface;
            surface.Skin.ReadPose();
            (int face, Vector3 weights, bool reverse) = anchors[center];
            point = surface.Renderer.localToWorldMatrix.MultiplyPoint3x4(surface.Point(face, weights, out Vector3 localNormal));
            normal = surface.Renderer.worldToLocalMatrix.transpose.MultiplyVector(reverse ? -localNormal : localNormal).normalized;
        }

        /// <summary>Moves the mark with the current skin pose.</summary>
        /// <param name="mark">Mark mesh and its offset from the skin.</param>
        internal void Present(SurfaceMark mark)
        {
            SpraySurface surface = mark.Surface;
            surface.Skin.ReadPose();
            positions.Clear();
            normals.Clear();
            Matrix4x4 toLocal = surface.Renderer.worldToLocalMatrix;
            // Rebuild each point from the same weights and keep it offset above the painted side.
            foreach ((int face, Vector3 weights, bool reverse) in anchors)
            {
                Vector3 point = surface.Point(face, weights, out Vector3 normal);
                if (reverse)
                    normal = -normal;
                Vector3 worldNormal = toLocal.transpose.MultiplyVector(normal).normalized;
                positions.Add(point + toLocal.MultiplyVector(worldNormal) * mark.Settings.SurfaceOffset);
                normals.Add(normal);
            }
            mark.Mesh.SetVertices(positions);
            mark.Mesh.SetNormals(normals);
            mark.Mesh.RecalculateBounds();
        }
        #endregion
        #endregion
    }
}
