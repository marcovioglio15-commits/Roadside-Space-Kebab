using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Retains reusable deposit geometry without a GameObject, renderer or per-mark update callback.</summary>
    internal sealed class SurfaceMark : IDisposable
    {
        #region State
        internal Mesh Mesh;
        internal Material Material;
        internal Renderer Renderer;
        internal MeshFilter Filter;
        internal Mesh VisualMesh;
        internal SpraySkin Skin;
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

        /// <summary>Coordinate frame the mark uses when the receiving object moves.</summary>
        internal Transform Frame => Renderer != null ? Renderer.transform : Receiver.transform;

        #endregion
        #region Methods
        #region Coverage

        /// <summary>Tests whether a new impact still falls inside this mark as the receiver moves or deforms.</summary>
        /// <param name="point">Current world contact.</param>
        /// <param name="normal">Normal of the new contact.</param>
        /// <param name="radius">Allowed separation in metres.</param>
        /// <returns>True when the patch covers a nearby contact on the same side.</returns>
        internal bool Covers(Vector3 point, Vector3 normal, float radius)
        {
            Vector3 center;
            Vector3 facing;
            if (Skin != null)
                SkinPatch.Center(this, out center, out facing);
            else
            {
                center = Frame.TransformPoint(LocalPoint);
                facing = Frame.TransformDirection(LocalNormal);
            }
            return Vector3.Dot(facing, normal) > 0.95f && (center - point).sqrMagnitude <= radius * radius;
        }

        #endregion
        #region Resources
        /// <summary>Creates native geometry only when this pool slot is used for the first time.</summary>
        internal void Prepare()
        {
            if (Mesh != null)
                return;
            Mesh = new Mesh { name = "Surface Deposit" };
            Mesh.MarkDynamic();
        }

        /// <summary>Releases the owned native mesh when the pool exits.</summary>
        public void Dispose()
        {
            if (Mesh != null)
                UnityEngine.Object.Destroy(Mesh);
        }
        #endregion
        #endregion
    }
}
