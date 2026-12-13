using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Stores one pooled dirt or sauce mark for direct mesh drawing.</summary>
    internal sealed class SurfaceMark : IDisposable
    {
        #region State
        internal Mesh Mesh;
        internal Material Material;
        internal SpraySurface Surface;
        internal Mesh VisualMesh;
        internal SauceSkinPatch SkinPatch;
        internal Collider Receiver;
        internal SurfaceTrailSettings Settings;
        internal SurfacePalette Palette;
        internal SprayColorBlend SprayColors;
        internal SurfaceMarkTiming Timing;
        internal Vector3 LocalPoint;
        internal Vector3 LocalNormal;
        internal float WetTime;
        internal float Expires;
        internal bool Retiring;
        internal readonly MaterialPropertyBlock Properties = new MaterialPropertyBlock();
        #endregion
        #region Properties

        /// <summary>Converts mark vertices to world space as the receiver moves.</summary>
        internal Matrix4x4 ToWorld => Surface != null ? Surface.Renderer.localToWorldMatrix : Receiver.transform.localToWorldMatrix;
        /// <summary>Converts contact points to the renderer or collider space used by the mark.</summary>
        internal Matrix4x4 ToLocal => Surface != null ? Surface.Renderer.worldToLocalMatrix : Receiver.transform.worldToLocalMatrix;
        /// <summary>Receiver layer used when drawing the mark.</summary>
        internal int Layer => Surface != null ? Surface.Renderer.gameObject.layer : Receiver.gameObject.layer;

        #endregion
        #region Methods
        #region Coverage

        /// <summary>Checks whether a new hit is close enough and faces the same way to refresh the mark.</summary>
        /// <param name="point">Current world contact.</param>
        /// <param name="normal">Normal of the new contact.</param>
        /// <param name="radius">Allowed separation in metres.</param>
        /// <returns>True when the hit is within the given radius and the normals are nearly parallel.</returns>
        internal bool Covers(Vector3 point, Vector3 normal, float radius)
        {
            // Read the current skin pose or transform the saved point from receiver space.
            Vector3 center;
            Vector3 facing;
            if (Surface?.Skin != null)
                SkinPatch.Center(this, out center, out facing);
            else
            {
                center = ToWorld.MultiplyPoint3x4(LocalPoint);
                facing = ToLocal.transpose.MultiplyVector(LocalNormal).normalized;
            }
            return Vector3.Dot(facing, normal) > 0.95f && (center - point).sqrMagnitude <= radius * radius;
        }

        #endregion
        #region Resources
        /// <summary>Creates the reusable mesh the first time the pool uses this slot.</summary>
        internal void Prepare()
        {
            if (Mesh != null)
                return;
            Mesh = new Mesh { name = "Surface Deposit" };
            Mesh.MarkDynamic();
        }

        /// <summary>Frees this slot's mesh when the pool resets.</summary>
        public void Dispose()
        {
            if (Mesh != null)
                UnityEngine.Object.Destroy(Mesh);
        }
        #endregion
        #endregion
    }
}
