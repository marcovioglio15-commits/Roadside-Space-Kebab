using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Squashes a copy of a renderer's mesh so physics and appearance changes can still use the original.</summary>
    internal sealed class ElasticMesh : IDisposable
    {
        #region State

        private readonly MeshFilter filter;
        private readonly SkinnedMeshRenderer skinned;
        private readonly Transform target;
        private Mesh source;
        private Mesh instance;
        private Vector3[] positions;
        private Vector3[] normals;
        private Vector3[] output;
        private Vector3[] outputNormals;
        private Vector4[] tangents;
        private Vector4[] outputTangents;
        private Bounds originalSkinBounds;
        private Mesh rejected;

        #endregion
        #region Methods
        #region Ownership

        /// <summary>Stores the renderer and waits until the first squash to copy its mesh.</summary>
        /// <param name="renderer">Mesh or skinned mesh renderer owned by the item.</param>
        internal ElasticMesh(Renderer renderer)
        {
            // Keep the visual reference separate from the collider's mesh.
            target = renderer.transform;
            skinned = renderer as SkinnedMeshRenderer;
            filter = renderer.GetComponent<MeshFilter>();
        }

        /// <summary>Restores the original mesh if this copy is still assigned.</summary>
        internal void Restore()
        {
            if (target != null && instance != null && Current() == instance)
            {
                Assign(source);
                if (skinned != null)
                    skinned.localBounds = originalSkinBounds;
            }
        }

        /// <summary>Restores the renderer and destroys the mesh copy when the binding ends.</summary>
        public void Dispose()
        {
            Restore();
            if (instance != null)
                UnityEngine.Object.Destroy(instance);
            instance = null;
        }

        /// <summary>Reads the current shared reference to avoid creating another mesh copy.</summary>
        /// <returns>Mesh assigned to the renderer, or null if it is gone.</returns>
        private Mesh Current() => skinned != null ? skinned.sharedMesh : filter != null ? filter.sharedMesh : null;

        /// <summary>Swaps only the renderer's mesh reference.</summary>
        /// <param name="mesh">Original mesh or the deformation copy.</param>
        private void Assign(Mesh mesh)
        {
            if (skinned != null)
                skinned.sharedMesh = mesh;
            else if (filter != null)
                filter.sharedMesh = mesh;
        }

        /// <summary>Reuses the copy, or makes one when the visible source mesh changes.</summary>
        /// <returns>True if the renderer has a readable source mesh and a copy ready to deform.</returns>
        private bool Prepare()
        {
            Mesh mesh = Current();
            if (mesh == instance && instance != null || mesh == source && instance != null)
                return true;
            // Report each unreadable source once until the renderer switches meshes.
            if (mesh == null || !mesh.isReadable)
            {
                if (mesh != null && rejected != mesh)
                    Debug.LogWarning("Elastic Deformation needs Read/Write enabled on mesh '" + mesh.name + "'. Prepare its meshes in Objects Logic Studio.", target);
                rejected = mesh;
                return false;
            }
            // Store the original data so later frames can start from the same vertex positions.
            Dispose();
            source = mesh;
            instance = UnityEngine.Object.Instantiate(source);
            instance.name = source.name + " Elastic Instance";
            instance.MarkDynamic();
            positions = source.vertices;
            normals = source.normals;
            tangents = source.tangents;
            output = new Vector3[positions.Length];
            outputNormals = normals.Length == positions.Length ? new Vector3[positions.Length] : Array.Empty<Vector3>();
            outputTangents = tangents.Length == positions.Length ? new Vector4[positions.Length] : Array.Empty<Vector4>();
            if (skinned != null)
                originalSkinBounds = skinned.localBounds;
            return true;
        }

        #endregion
        #region Deformation

        /// <summary>Deforms a renderer's vertices, normals and tangents with the current squash pose.</summary>
        /// <param name="owner">Object whose local axes define the squash.</param>
        /// <param name="pose">Squash pose shared by the mesh and attachments this frame.</param>
        internal void Apply(Transform owner, ElasticPose pose)
        {
            if (target == null || !Prepare())
                return;
            // Work in the object's space so every renderer squashes around the same point.
            Matrix4x4 toOwner = owner.worldToLocalMatrix * target.localToWorldMatrix;
            Matrix4x4 fromOwner = toOwner.inverse;
            Matrix4x4 normalToOwner = fromOwner.transpose;
            Matrix4x4 normalFromOwner = toOwner.transpose;
            Vector3 minimum = Vector3.positiveInfinity;
            Vector3 maximum = Vector3.negativeInfinity;
            // Start from the original mesh each frame to avoid adding deformation on top of itself.
            for (int index = 0; index < positions.Length; index++)
            {
                output[index] = fromOwner.MultiplyPoint3x4(pose.Point(toOwner.MultiplyPoint3x4(positions[index])));
                minimum = Vector3.Min(minimum, output[index]);
                maximum = Vector3.Max(maximum, output[index]);
                if (outputTangents.Length > 0)
                {
                    Vector3 tangent = toOwner.MultiplyVector(tangents[index]);
                    tangent = fromOwner.MultiplyVector(pose.Vector(tangent)).normalized;
                    outputTangents[index] = new Vector4(tangent.x, tangent.y, tangent.z, tangents[index].w);
                }
                if (outputNormals.Length == 0)
                    continue;
                Vector3 normal = normalToOwner.MultiplyVector(normals[index]);
                outputNormals[index] = normalFromOwner.MultiplyVector(pose.Normal(normal)).normalized;
            }
            // Upload the buffers and keep enough bounds for the original skin and its squash.
            instance.SetVertices(output, 0, output.Length, UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds);
            if (outputNormals.Length > 0)
                instance.SetNormals(outputNormals);
            if (outputTangents.Length > 0)
                instance.SetTangents(outputTangents);
            if (output.Length > 0)
            {
                instance.bounds = new Bounds((minimum + maximum) * 0.5f, maximum - minimum);
                if (skinned != null)
                {
                    Bounds bounds = originalSkinBounds;
                    bounds.Encapsulate(instance.bounds);
                    skinned.localBounds = bounds;
                }
            }
            Assign(instance);
        }

        #endregion
        #endregion
    }
}
