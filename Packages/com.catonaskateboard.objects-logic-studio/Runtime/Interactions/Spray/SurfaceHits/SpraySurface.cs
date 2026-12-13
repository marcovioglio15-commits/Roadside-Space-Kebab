using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Gives the spray rays access to a renderer's mesh and materials.</summary>
    internal sealed class SpraySurface
    {
        #region State
        private static readonly SprayFaceMaterial hidden = default;
        private static readonly SprayFaceMaterial fallback = new SprayFaceMaterial(null);
        private readonly MeshFilter filter;
        private readonly List<Material> materialSlots = new List<Material>();
        private SprayFaceMaterial[] materials = Array.Empty<SprayFaceMaterial>();
        private int firstSlot;
        private bool batched;
        private bool materialsDirty = true;
        private Mesh materialMesh;
        private Matrix4x4 normalToWorld;
        internal readonly Renderer Renderer;
        internal readonly SpraySkin Skin;
        internal SprayRigidMesh Rigid;
        internal Bounds Bounds;
        internal int Layer;
        internal Matrix4x4 ToWorld;
        internal Matrix4x4 ToLocal;

        #endregion
        #region Properties
        internal Mesh Mesh => filter != null ? filter.sharedMesh : Skin?.Source;
        internal Mesh SampledMesh => Skin != null ? Skin.SampledMesh : Rigid?.Source;
        internal SprayMeshData Data => Skin != null ? Skin.Data : Rigid?.Data;
        internal bool IsActive => SpraySurfaceReceiver.IsVisible(Renderer) && Mesh != null;

        #endregion
        #region Methods
        /// <summary>Records the renderer. Mesh data is prepared when a ray needs it.</summary>
        /// <param name="renderer">Renderer that can receive sauce.</param>
        /// <param name="filter">Mesh filter for rigid geometry.</param>
        internal SpraySurface(Renderer renderer, MeshFilter filter)
        {
            Renderer = renderer;
            this.filter = filter;
            if (renderer is SkinnedMeshRenderer skinned)
                Skin = new SpraySkin(skinned);
        }

        /// <summary>Requests a material refresh for the next ray after an appearance change or a new burst.</summary>
        internal void RefreshMaterials() => materialsDirty = true;

        /// <summary>Prepares the transform, materials and skin pose for the ray test.</summary>
        /// <param name="mesh">Mesh currently drawn by this renderer.</param>
        internal void Prepare(Mesh mesh)
        {
            ToWorld = Renderer.localToWorldMatrix;
            ToLocal = Renderer.worldToLocalMatrix;
            normalToWorld = ToLocal.transpose;
            if (materialsDirty || materialMesh != mesh)
            {
                Renderer.GetSharedMaterials(materialSlots);
                firstSlot = Renderer is MeshRenderer rigid ? rigid.subMeshStartIndex : 0;
                batched = Renderer.isPartOfStaticBatch;
                if (materials.Length != materialSlots.Count)
                    materials = new SprayFaceMaterial[materialSlots.Count];
                for (int index = 0; index < materials.Length; index++)
                    materials[index] = new SprayFaceMaterial(materialSlots[index]);
                materialMesh = mesh;
                materialsDirty = false;
            }
            Skin?.Prepare();
        }

        /// <summary>Finds the material for the submesh and skips parts drawn by another renderer in the batch.</summary>
        /// <param name="slot">Submesh index from the hit triangle.</param>
        /// <returns>The face material settings, or a hidden entry if the slot belongs to another renderer.</returns>
        internal ref readonly SprayFaceMaterial Material(int slot)
        {
            int index = slot - firstSlot;
            if ((uint)index < (uint)materials.Length)
                return ref materials[index];
            if (batched || index < 0)
                return ref hidden;
            if (materials.Length > 0)
                return ref materials[materials.Length - 1];
            return ref fallback;
        }

        /// <summary>Finds the material for a triangle before drawing sauce on it.</summary>
        /// <param name="face">Triangle index from the ray test.</param>
        /// <returns>Material settings for the triangle.</returns>
        internal ref readonly SprayFaceMaterial FaceMaterial(int face) => ref Material(Data.Faces[face].Slot);

        /// <summary>Tests the ray in mesh space, then converts the hit back to world space.</summary>
        /// <param name="ray">World-space ray.</param>
        /// <param name="distance">Maximum travel in world units.</param>
        /// <param name="hit">Closest visible hit on this renderer.</param>
        /// <returns>True if the ray hits a visible face within range.</returns>
        internal bool Raycast(Ray ray, float distance, out SpraySurfaceHit hit)
        {
            SprayTriangleTree tree = Skin != null ? Skin.Tree : Rigid?.Tree;
            Vector3 direction = ToLocal.MultiplyVector(ray.direction);
            float scale = direction.magnitude;
            hit = default;
            if (tree == null || scale <= 0f || !tree.Raycast(this,
                new Ray(ToLocal.MultiplyPoint3x4(ray.origin), direction), distance * scale, out hit))
                return false;
            // An inverse transpose preserves the normal under non-uniform scale.
            hit.Distance /= scale;
            hit.Point = ray.GetPoint(hit.Distance);
            Vector3 normal = normalToWorld.MultiplyVector(hit.Normal);
            float length = normal.magnitude;
            hit.Normal = length > 0f ? normal / length : Vector3.zero;
            return true;
        }

        /// <summary>Finds where an existing mark sits on the triangle in its current pose.</summary>
        /// <param name="face">Triangle the mark is attached to.</param>
        /// <param name="weights">Blend weights for the three triangle vertices.</param>
        /// <param name="normal">Face normal in mesh space.</param>
        /// <returns>Mark position in mesh space.</returns>
        internal Vector3 Point(int face, Vector3 weights, out Vector3 normal)
        {
            SprayMeshData data = Data;
            SprayTriangle triangle = data.Faces[face];
            Vector3 a = data.Vertices[triangle.A];
            Vector3 b = data.Vertices[triangle.B];
            Vector3 c = data.Vertices[triangle.C];
            normal = Vector3.Cross(b - a, c - a);
            float length = normal.magnitude;
            if (length > 0f)
                normal /= length;
            return a * weights.x + b * weights.y + c * weights.z;
        }
        #endregion
    }
}
