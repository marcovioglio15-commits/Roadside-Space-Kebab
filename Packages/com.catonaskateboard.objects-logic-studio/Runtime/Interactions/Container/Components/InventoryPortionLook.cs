using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Copies an ingredient's visible meshes and materials for a container fill display.</summary>
    internal sealed class InventoryPortionLook
    {
        #region State

        /// <summary>One shared mesh and its pose relative to the ingredient root.</summary>
        private readonly struct Part
        {
            internal readonly Mesh Mesh;
            internal readonly Material[] Materials;
            internal readonly Matrix4x4 Pose;

            #region Methods

            /// <summary>Stores the data needed to draw this part in a fill slot.</summary>
            /// <param name="mesh">Mesh displayed by this part.</param>
            /// <param name="materials">Shared material slots used by the mesh.</param>
            /// <param name="pose">Transform relative to the ingredient root.</param>
            internal Part(Mesh mesh, Material[] materials, Matrix4x4 pose)
            {
                Mesh = mesh;
                Materials = materials;
                Pose = pose;
            }

            #endregion
        }

        private readonly List<Part> parts = new List<Part>();

        #endregion

        #region Methods

        #region Capture

        /// <summary>Records the visible render parts before the original is consumed or stored.</summary>
        /// <param name="source">Original item or the optional visual model.</param>
        internal InventoryPortionLook(GameObject source)
        {
            // Read child visibility even when the stored root is hidden.
            Transform root = source.transform;
            Matrix4x4 basis = Matrix4x4.Scale(root.localScale) * root.worldToLocalMatrix;
            foreach (Renderer renderer in source.GetComponentsInChildren<Renderer>(true))
            {
                if (!renderer.enabled || !VisibleBranch(renderer.transform, root))
                    continue;
                Mesh mesh = renderer switch
                {
                    MeshRenderer regular when regular.TryGetComponent(out MeshFilter filter) => filter.sharedMesh,
                    SkinnedMeshRenderer skinned => skinned.sharedMesh,
                    _ => null
                };
                if (mesh != null)
                    parts.Add(new Part(mesh, renderer.sharedMaterials, basis * renderer.transform.localToWorldMatrix));
            }
        }

        /// <summary>Checks activation along the renderer's branch below the stored root.</summary>
        /// <param name="branch">Renderer transform being captured.</param>
        /// <param name="root">Ingredient root. Its active state does not affect the check.</param>
        /// <returns>True when the renderer and its parents below the root are active.</returns>
        private static bool VisibleBranch(Transform branch, Transform root)
        {
            while (branch != root)
            {
                if (!branch.gameObject.activeSelf)
                    return false;
                branch = branch.parent;
            }
            return true;
        }

        #endregion

        #region Rendering

        /// <summary>Builds a fill model from the saved meshes and materials.</summary>
        /// <param name="container">Container transform to parent the model to.</param>
        /// <returns>Root of the render-only fill model.</returns>
        internal Transform Build(Transform container)
        {
            // Mark the model so the container's mesh lookup skips its contents.
            Transform unit = new GameObject("Fill Unit", typeof(InventoryVisualInstance)).transform;
            unit.SetParent(container, false);
            // Use one render child for each saved part and reuse its mesh and materials.
            foreach (Part part in parts)
            {
                GameObject renderPart = new GameObject("Ingredient Mesh", typeof(MeshFilter), typeof(MeshRenderer));
                renderPart.layer = container.gameObject.layer;
                Transform pose = renderPart.transform;
                pose.SetParent(unit, false);
                pose.SetLocalPositionAndRotation(part.Pose.GetColumn(3), part.Pose.rotation);
                pose.localScale = part.Pose.lossyScale;
                renderPart.GetComponent<MeshFilter>().sharedMesh = part.Mesh;
                renderPart.GetComponent<MeshRenderer>().sharedMaterials = part.Materials;
            }
            return unit;
        }

        #endregion

        #endregion
    }
}
