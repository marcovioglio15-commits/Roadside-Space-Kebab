using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Shares a baked pose between collision queries and live patches on a skinned mesh.</summary>
    internal sealed class SpraySkin
    {
        #region Types

        /// <summary>Retains the render-side policy and optional readable opacity mask for a material slot.</summary>
        private readonly struct FaceMaterial
        {
            internal readonly int End;
            internal readonly bool PaintInUv;
            internal readonly bool TwoSided;
            internal readonly Texture2D Mask;
            private readonly Vector2 scale;
            private readonly Vector2 offset;
            private readonly float cutoff;
            private readonly bool linearize;

            #region Methods

            /// <summary>Reads sidedness and the optional spray mask binding once per mesh topology.</summary>
            /// <param name="end">Exclusive triangle index of the material slot.</param>
            /// <param name="material">Material drawing the triangles in this slot.</param>
            internal FaceMaterial(int end, Material material)
            {
                End = end;
                PaintInUv = material != null && material.GetTag("SprayUvPaint", false) == "true";
                TwoSided = material != null && (string.Equals(material.GetTag("SprayTwoSided", false), "true", System.StringComparison.OrdinalIgnoreCase)
                    || material.HasProperty(cullId) && material.GetFloat(cullId) == 0f);
                string binding = material != null ? material.GetTag("SprayMask", false) : string.Empty;
                Mask = binding.Length > 0 && material.HasProperty(binding) ? material.GetTexture(binding) as Texture2D : null;
                if (Mask != null && !Mask.isReadable)
                    Mask = null;
                scale = Mask != null ? material.GetTextureScale(binding) : Vector2.one;
                offset = Mask != null ? material.GetTextureOffset(binding) : Vector2.zero;
                cutoff = Mask != null && float.TryParse(material.GetTag("SprayMaskCutoff", false), NumberStyles.Float,
                    CultureInfo.InvariantCulture, out float value) && float.IsFinite(value) ? value : 0.5f;
                linearize = Mask != null && Mask.isDataSRGB && QualitySettings.activeColorSpace == ColorSpace.Linear;
            }

            /// <summary>Applies material culling and rejects samples in the masked-out fabric.</summary>
            /// <param name="hit">Triangle contact on the baked mesh.</param>
            /// <param name="back">Whether this ray approaches the reverse side.</param>
            /// <returns>True when the material draws the sample.</returns>
            internal bool Includes(RaycastHit hit, bool back)
            {
                if (back && !TwoSided)
                    return false;
                if (Mask == null)
                    return true;
                Vector2 uv = Vector2.Scale(hit.textureCoord, scale) + offset;
                float red = Mask.GetPixelBilinear(uv.x, uv.y).r;
                return (linearize ? Mathf.GammaToLinearSpace(red) : red) >= cutoff;
            }

            #endregion
        }

        #endregion
        #region State

        private static readonly int cullId = Shader.PropertyToID("_Cull");
        private readonly SkinnedMeshRenderer renderer;
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector2> uv = new List<Vector2>();
        private readonly Dictionary<int, SauceClothMarks> cloth = new Dictionary<int, SauceClothMarks>();
        private Mesh baked;
        private Mesh topology;
        private MeshCollider collider;
        private int[] indices;
        private FaceMaterial[] materials;
        private bool includesBackfaces;
        private bool samplesMaterials;
        private int frame = -1;
        private double sampled = -1d;
        private bool pointsDirty;
        private bool collisionDirty;

        #endregion
        #region Properties

        internal Mesh Source => renderer != null ? renderer.sharedMesh : null;

        #endregion
        #region Methods
        #region Sampling

        /// <summary>Retains the renderer until a shot first reaches its bounds.</summary>
        /// <param name="renderer">Skinned receiver.</param>
        internal SpraySkin(SkinnedMeshRenderer renderer) => this.renderer = renderer;

        /// <summary>Bakes only on an impact query or while a live mark follows a new pose.</summary>
        private void Sample()
        {
            if (frame == Time.frameCount && sampled == Time.timeAsDouble && topology == Source)
                return;
            if (baked == null)
            {
                baked = new Mesh { name = "Spray Skin Pose" };
                baked.MarkDynamic();
            }
            // The query and the drawn patch apply the renderer matrix, including its scale.
            renderer.BakeMesh(baked, useScale: true);
            if (topology != Source)
            {
                topology = Source;
                indices = baked.triangles;
                CacheMaterials();
            }
            frame = Time.frameCount;
            sampled = Time.timeAsDouble;
            pointsDirty = collisionDirty = true;
        }

        /// <summary>Refreshes native triangle queries only when the shot needs this pose.</summary>
        /// <param name="root">Private physics scene object at the origin.</param>
        /// <returns>Collider in the skinned renderer's local space.</returns>
        internal MeshCollider Collider(GameObject root)
        {
            Sample();
            if (collider == null)
                collider = root.AddComponent<MeshCollider>();
            if (collisionDirty)
            {
                collider.sharedMesh = baked;
                collisionDirty = false;
                if (samplesMaterials)
                    ReadVertices();
            }
            return collider;
        }

        /// <summary>Maps the baked triangle order to the renderer's material slots.</summary>
        private void CacheMaterials()
        {
            foreach (SauceClothMarks marks in cloth.Values)
                marks.Clear();
            cloth.Clear();
            Material[] slots = renderer.sharedMaterials;
            materials = new FaceMaterial[baked.subMeshCount];
            includesBackfaces = samplesMaterials = false;
            int end = 0;
            bool paintInUv = false;
            for (int index = 0; index < materials.Length; index++)
            {
                end += (int)baked.GetIndexCount(index) / 3;
                FaceMaterial material = new FaceMaterial(end, index < slots.Length ? slots[index] : null);
                materials[index] = material;
                includesBackfaces |= material.TwoSided;
                samplesMaterials |= material.TwoSided || material.Mask != null;
                paintInUv |= material.PaintInUv;
            }
            uv.Clear();
            if (paintInUv)
                baked.GetUVs(0, uv);
        }

        /// <summary>Finds the first rendered face, including the reverse of two-sided cloth.</summary>
        /// <param name="ray">Unit ray in the baked mesh frame.</param>
        /// <param name="distance">Maximum ray length in that frame.</param>
        /// <param name="hit">Visible face and normal opposing the ray.</param>
        /// <returns>True when a rendered triangle intersects the segment.</returns>
        internal bool Raycast(Ray ray, float distance, out RaycastHit hit)
        {
            if (!samplesMaterials)
                return collider.Raycast(ray, out hit, distance);

            bool previous = Physics.queriesHitBackfaces;
            if (includesBackfaces && !previous)
                Physics.queriesHitBackfaces = true;
            try
            {
                // Continue through hidden backfaces and cutouts until a visible triangle stops the ray.
                float travelled = 0f;
                for (int pass = 0; pass < 8 && travelled < distance; pass++)
                {
                    if (!collider.Raycast(new Ray(ray.GetPoint(travelled), ray.direction), out hit, distance - travelled))
                        break;
                    Point(hit.triangleIndex, hit.barycentricCoordinate, out Vector3 normal);
                    bool back = Vector3.Dot(normal, ray.direction) > 0f;
                    if (MaterialFor(hit.triangleIndex).Includes(hit, back))
                    {
                        hit.normal = back ? -normal : normal;
                        hit.distance += travelled;
                        return true;
                    }
                    travelled += hit.distance + 0.000001f;
                }
            }
            finally
            {
                if (includesBackfaces && !previous)
                    Physics.queriesHitBackfaces = false;
            }
            hit = default;
            return false;
        }

        /// <summary>Checks if a face can contain cutouts even between points on the same triangle.</summary>
        /// <param name="face">Triangle index returned by the baked collider.</param>
        /// <returns>True when the brush must keep sampling the interior.</returns>
        internal bool HasMask(int face) => MaterialFor(face).Mask != null;

        /// <summary>Paints into the receiving material when it supports UV deposits.</summary>
        /// <param name="hit">Original hit on the posed mesh.</param>
        /// <param name="settings">Brush size and opacity.</param>
        /// <param name="colors">Current sauce palette.</param>
        /// <param name="timing">Resolved lifetime for this receiver.</param>
        /// <returns>True when the receiver's material accepted the deposit.</returns>
        internal bool Paint(in RaycastHit hit, SurfaceTrailSettings settings, SprayColorBlend colors, SurfaceMarkTiming timing)
        {
            int face = hit.triangleIndex;
            int slot = SlotFor(face);
            if (slot < 0 || !materials[slot].PaintInUv || uv.Count == 0)
                return false;

            // Convert relative UV distances to metres using the struck triangle in the current pose.
            ReadVertices();
            int first = face * 3;
            int a = indices[first];
            int b = indices[first + 1];
            int c = indices[first + 2];
            Vector2 ab = uv[b] - uv[a];
            Vector2 ac = uv[c] - uv[a];
            float determinant = ab.x * ac.y - ab.y * ac.x;
            if (Mathf.Abs(determinant) < 0.00000001f)
                return false;

            Matrix4x4 world = renderer.localToWorldMatrix;
            Vector3 firstEdge = world.MultiplyVector(vertices[b] - vertices[a]);
            Vector3 secondEdge = world.MultiplyVector(vertices[c] - vertices[a]);
            float signedRadius = determinant * Random.Range(settings.Radius.x, settings.Radius.y);
            Vector3 u = (firstEdge * ac.y - secondEdge * ab.y) / signedRadius;
            Vector3 v = (secondEdge * ab.x - firstEdge * ac.x) / signedRadius;
            Vector3 weights = hit.barycentricCoordinate;
            Vector2 center = uv[a] * weights.x + uv[b] * weights.y + uv[c] * weights.z;
            Color tint = colors.Mixed;
            tint.a *= settings.Opacity;
            // Each slot uploads only on impact. The material handles fade and animated UVs.
            if (!cloth.TryGetValue(slot, out SauceClothMarks marks))
                cloth.Add(slot, marks = new SauceClothMarks(renderer, slot));
            return marks.Deposit(center, new Vector3(u.sqrMagnitude, 2f * Vector3.Dot(u, v), v.sqrMagnitude), tint, timing);
        }

        /// <summary>Finds the material slot that draws the contacted triangle.</summary>
        /// <param name="face">Triangle index returned by the baked collider.</param>
        /// <returns>The slot's policy, or the default front-face policy when there is no slot.</returns>
        private FaceMaterial MaterialFor(int face)
        {
            int slot = SlotFor(face);
            return slot >= 0 ? materials[slot] : default;
        }

        /// <summary>Finds the drawing slot for a triangle in the combined baked index buffer.</summary>
        /// <param name="face">Triangle index from the collider.</param>
        /// <returns>Material slot index, or minus one if no slot matches.</returns>
        private int SlotFor(int face)
        {
            for (int index = 0; index < materials.Length; index++)
                if (face >= 0 && face < materials[index].End)
                    return index;
            return -1;
        }

        /// <summary>Shares vertex data between every patch on this renderer.</summary>
        internal void ReadVertices()
        {
            Sample();
            if (!pointsDirty)
                return;
            baked.GetVertices(vertices);
            pointsDirty = false;
        }

        /// <summary>Reconstructs the deformed point from its triangle and barycentric weights.</summary>
        /// <param name="face">Triangle index returned by the original impact.</param>
        /// <param name="weights">Coordinates within that triangle.</param>
        /// <param name="normal">Current local face normal.</param>
        /// <returns>Local position on the deformed surface.</returns>
        internal Vector3 Point(int face, Vector3 weights, out Vector3 normal)
        {
            int index = face * 3;
            Vector3 a = vertices[indices[index]];
            Vector3 b = vertices[indices[index + 1]];
            Vector3 c = vertices[indices[index + 2]];
            // Imported rigs can keep millimetre-scale triangles in their unscaled mesh frame.
            normal = Vector3.Cross(b - a, c - a);
            float length = normal.magnitude;
            if (length > 0f)
                normal /= length;
            return a * weights.x + b * weights.y + c * weights.z;
        }

        /// <summary>Releases native geometry when this receiver leaves the scene.</summary>
        internal void Dispose()
        {
            foreach (SauceClothMarks marks in cloth.Values)
                marks.Clear();
            if (collider != null)
                Object.Destroy(collider);
            if (baked != null)
                Object.Destroy(baked);
        }

        #endregion
        #endregion
    }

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

        /// <summary>Reuses the slot for a new brush silhouette.</summary>
        internal void Clear()
        {
            anchors.Clear();
            center = 0;
            centerDistance = float.PositiveInfinity;
        }

        /// <summary>Records a welded vertex's binding to the receiving face.</summary>
        /// <param name="hit">Original triangle sample.</param>
        /// <param name="skin">Baked pose providing triangle winding.</param>
        /// <param name="normal">Deposit normal in the baked mesh frame.</param>
        /// <param name="uv">Brush coordinate used to retain the supported point closest to the center.</param>
        internal void Add(RaycastHit hit, SpraySkin skin, Vector3 normal, Vector2 uv)
        {
            float distance = uv.sqrMagnitude;
            if (distance < centerDistance)
            {
                center = anchors.Count;
                centerDistance = distance;
            }
            AddBinding(hit.triangleIndex, hit.barycentricCoordinate, skin, normal);
        }

        /// <summary>Anchors a primary patch corner directly within the original struck triangle.</summary>
        /// <param name="face">Index of the struck triangle.</param>
        /// <param name="weights">Coordinates within that triangle.</param>
        /// <param name="skin">Baked pose providing triangle winding.</param>
        /// <param name="normal">Deposit normal in the baked mesh frame.</param>
        internal void AddBinding(int face, Vector3 weights, SpraySkin skin, Vector3 normal)
        {
            skin.Point(face, weights, out Vector3 front);
            anchors.Add((face, weights, Vector3.Dot(front, normal) < 0f));
        }

        /// <summary>Resolves the current center so repeated hits wet the moved fabric.</summary>
        /// <param name="mark">Live deposit attached to this skin.</param>
        /// <param name="point">Current world center of the deposit.</param>
        /// <param name="normal">Current world normal on the painted side.</param>
        internal void Center(SurfaceMark mark, out Vector3 point, out Vector3 normal)
        {
            mark.Skin.ReadVertices();
            (int face, Vector3 weights, bool reverse) = anchors[center];
            point = mark.Renderer.localToWorldMatrix.MultiplyPoint3x4(mark.Skin.Point(face, weights, out Vector3 localNormal));
            normal = mark.Renderer.worldToLocalMatrix.transpose.MultiplyVector(reverse ? -localNormal : localNormal).normalized;
        }

        /// <summary>Updates only vertex positions and normals while the patch remains visible.</summary>
        /// <param name="mark">Live surface mark and material offset.</param>
        internal void Present(SurfaceMark mark)
        {
            mark.Skin.ReadVertices();
            positions.Clear();
            normals.Clear();
            Matrix4x4 toLocal = mark.Renderer.worldToLocalMatrix;
            foreach ((int face, Vector3 weights, bool reverse) in anchors)
            {
                Vector3 point = mark.Skin.Point(face, weights, out Vector3 normal);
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
