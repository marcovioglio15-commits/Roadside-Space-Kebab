using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Draws tool meshes in the muzzle preview using the source hierarchy's render data.</summary>
    internal sealed class PlayerToolPreviewGeometry : IDisposable
    {
        #region State

        /// <summary>Stores one mesh with its placement and materials for preview drawing.</summary>
        private readonly struct Entry
        {
            internal readonly Mesh Mesh;
            internal readonly Matrix4x4 Matrix;
            internal readonly Material[] Materials;

            /// <summary>Saves one renderer's draw data when the preview source changes.</summary>
            /// <param name="mesh">Shared mesh or baked skinned mesh.</param>
            /// <param name="matrix">Placement relative to the preview root.</param>
            /// <param name="materials">Materials from the source renderer.</param>
            internal Entry(Mesh mesh, Matrix4x4 matrix, Material[] materials)
            {
                Mesh = mesh;
                Matrix = matrix;
                Materials = materials;
            }
        }

        private readonly List<Entry> entries = new List<Entry>();
        private readonly List<Mesh> baked = new List<Mesh>();
        private Bounds bounds;

        #endregion

        #region Properties

        /// <summary>Bounds of the preview meshes used by Frame.</summary>
        internal Bounds Bounds => bounds;

        #endregion

        #region Methods

        #region Geometry

        /// <summary>Rebuilds the draw data and bounds from enabled mesh renderers.</summary>
        /// <param name="root">Hierarchy chosen as the tools root for this preview.</param>
        internal void Refresh(GameObject root)
        {
            Dispose();
            bounds = new Bounds(Vector3.zero, Vector3.one * 0.1f);
            Matrix4x4 basis = root.transform.worldToLocalMatrix;
            // Bake skinned meshes at their current pose and reuse regular meshes.
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>())
            {
                if (!renderer.enabled)
                    continue;
                Mesh mesh = null;
                switch (renderer)
                {
                    case SkinnedMeshRenderer skinned when skinned.sharedMesh != null:
                        mesh = new Mesh { hideFlags = HideFlags.HideAndDontSave };
                        skinned.BakeMesh(mesh);
                        baked.Add(mesh);
                        break;
                    case MeshRenderer regular when regular.TryGetComponent(out MeshFilter filter):
                        mesh = filter.sharedMesh;
                        break;
                }
                if (mesh == null)
                    continue;
                Matrix4x4 matrix = basis * renderer.transform.localToWorldMatrix;
                entries.Add(new Entry(mesh, matrix, renderer.sharedMaterials));
                // Transform all eight corners to fit mesh children with rotation or scale.
                for (int corner = 0; corner < 8; corner++)
                    bounds.Encapsulate(matrix.MultiplyPoint3x4(mesh.bounds.center + Vector3.Scale(mesh.bounds.extents,
                        new Vector3((corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f))));
            }
        }

        /// <summary>Queues the preview submeshes with their saved material slots.</summary>
        /// <param name="preview">Renderer used by the muzzle window.</param>
        internal void Draw(PreviewRenderUtility preview)
        {
            // Use the last material when a mesh has more submeshes than slots.
            foreach (Entry entry in entries)
                if (entry.Mesh != null && entry.Materials.Length > 0)
                    for (int submesh = 0; submesh < entry.Mesh.subMeshCount; submesh++)
                    {
                        Material material = entry.Materials[Mathf.Min(submesh, entry.Materials.Length - 1)];
                        if (material != null)
                            preview.DrawMesh(entry.Mesh, entry.Matrix, material, submesh);
                    }
        }

        /// <summary>Frees baked meshes and clears the preview draw list.</summary>
        public void Dispose()
        {
            foreach (Mesh mesh in baked)
                if (mesh != null)
                    UnityEngine.Object.DestroyImmediate(mesh);
            baked.Clear();
            entries.Clear();
        }

        #endregion

        #endregion
    }
}
