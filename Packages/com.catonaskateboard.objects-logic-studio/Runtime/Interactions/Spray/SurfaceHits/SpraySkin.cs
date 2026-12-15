using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Shares the baked skin pose between drop rays and marks that move with the mesh.</summary>
    internal sealed class SpraySkin
    {
        #region State
        private readonly SkinnedMeshRenderer renderer;
        private readonly Dictionary<int, SauceClothMarks> cloth = new Dictionary<int, SauceClothMarks>();
        private Mesh baked;
        private Mesh topology;
        private int frame = -1;
        private double sampled = -1d;
        private bool boundsDirty;

        #endregion
        #region Properties
        internal Mesh Source => renderer != null ? renderer.sharedMesh : null;
        internal Mesh SampledMesh => topology;
        internal SprayMeshData Data { get; private set; }
        internal SprayTriangleTree Tree { get; private set; }

        #endregion
        #region Methods
        #region Sampling
        /// <summary>Keeps the renderer ready to bake when a ray or mark needs the pose.</summary>
        /// <param name="renderer">Renderer that can receive sauce.</param>
        internal SpraySkin(SkinnedMeshRenderer renderer) => this.renderer = renderer;

        /// <summary>Updates the pose and triangle bounds before testing a ray.</summary>
        internal void Prepare()
        {
            ReadPose();
            if (boundsDirty)
            {
                Tree.Refit();
                boundsDirty = false;
            }
        }

        /// <summary>Bakes only when a query or visible mark needs an updated pose.</summary>
        internal void ReadPose()
        {
            if (frame == Time.frameCount && sampled == Time.timeAsDouble && topology == Source)
                return;
            if (baked == null)
            {
                baked = new Mesh { name = "Spray Skin Pose" };
                baked.MarkDynamic();
            }
            // If the source mesh changed, rebuild the triangle tree and discard the old UV marks.
            renderer.BakeMesh(baked, useScale: true);
            if (topology != Source || Data == null)
            {
                topology = Source;
                ClearCloth();
                Data = new SprayMeshData(baked);
                Tree = new SprayTriangleTree(Data);
                boundsDirty = false;
            }
            else
            {
                Data.RefreshPositions(baked);
                boundsDirty = true;
            }
            frame = Time.frameCount;
            sampled = Time.timeAsDouble;
        }

        /// <summary>Places a mark in UV space on a material set up for sauce paint.</summary>
        /// <param name="hit">Triangle and weights from the drop hit.</param>
        /// <param name="settings">Brush size and opacity.</param>
        /// <param name="colors">Sauce colors mixed at impact.</param>
        /// <param name="timing">How long the mark stays and fades.</param>
        /// <returns>True if the mark was added to the material.</returns>
        internal bool Paint(in SpraySurfaceHit hit, SurfaceTrailSettings settings, in SprayColorBlend colors, SurfaceMarkTiming timing)
        {
            SprayTriangle face = Data.Faces[hit.Triangle];
            if (!hit.Surface.Material(face.Slot).PaintInUv || Data.UV.Length == 0)
                return false;

            // Use the triangle's current size to match the brush radius in world space.
            Vector2 a = Data.UV[face.A];
            Vector2 ab = Data.UV[face.B] - a;
            Vector2 ac = Data.UV[face.C] - a;
            float determinant = ab.x * ac.y - ab.y * ac.x;
            if (Mathf.Abs(determinant) < 0.00000001f)
                return false;
            Matrix4x4 world = hit.Surface.ToWorld;
            Vector3 firstEdge = world.MultiplyVector(Data.Vertices[face.B] - Data.Vertices[face.A]);
            Vector3 secondEdge = world.MultiplyVector(Data.Vertices[face.C] - Data.Vertices[face.A]);
            float signedRadius = determinant * Random.Range(settings.Radius.x, settings.Radius.y);
            Vector3 u = (firstEdge * ac.y - secondEdge * ab.y) / signedRadius;
            Vector3 v = (secondEdge * ab.x - firstEdge * ac.x) / signedRadius;
            Vector2 center = a + ab * hit.Barycentric.y + ac * hit.Barycentric.z;
            Color tint = colors.Mixed;
            tint.a *= settings.Opacity;
            // Send the mark on impact. The shader handles the fade as the mesh moves.
            if (!cloth.TryGetValue(face.Slot, out SauceClothMarks marks))
                cloth.Add(face.Slot, marks = new SauceClothMarks(renderer, face.Slot));
            return marks.Deposit(center, new Vector3(u.sqrMagnitude, 2f * Vector3.Dot(u, v), v.sqrMagnitude), tint, timing);
        }

        /// <summary>Removes the UV marks from every material slot.</summary>
        private void ClearCloth()
        {
            foreach (SauceClothMarks marks in cloth.Values)
                marks.Clear();
            cloth.Clear();
        }

        /// <summary>Removes the marks and frees the pose mesh when the receiver is released.</summary>
        internal void Dispose()
        {
            ClearCloth();
            if (baked != null)
                Object.Destroy(baked);
        }
        #endregion
        #endregion
    }
}
