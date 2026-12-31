using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Groups the renderers created for one finished look under the product.</summary>
    internal sealed class AssemblyFinishedVisual : MonoBehaviour
    {
        #region Methods

        /// <summary>Builds a render-only group after the recipe selects its finished look.</summary>
        /// <param name="product">Product root that defines the local poses.</param>
        /// <param name="parts">Validated meshes in composition order.</param>
        /// <returns>Group that can be shown again if the look is selected later.</returns>
        internal static GameObject Create(Transform product, AssemblyFinishedMesh[] parts)
        {
            GameObject root = new GameObject("Finished Product Visuals");
            root.SetActive(false);
            root.layer = product.gameObject.layer;
            root.AddComponent<AssemblyFinishedVisual>();
            foreach (AssemblyFinishedMesh part in parts)
            {
                GameObject piece = new GameObject(part.Mesh.name);
                piece.layer = root.layer;
                piece.transform.SetParent(root.transform, false);
                piece.transform.SetLocalPositionAndRotation(part.Position, Quaternion.Euler(part.Rotation));
                piece.transform.localScale = part.Scale;
                piece.AddComponent<MeshFilter>().sharedMesh = part.Mesh;
                MeshRenderer renderer = piece.AddComponent<MeshRenderer>();
                Material[] materials = part.Materials;
                if (materials.Length == 1 && part.Mesh.subMeshCount > 1)
                {
                    materials = new Material[part.Mesh.subMeshCount];
                    Array.Fill(materials, part.Materials[0]);
                }
                renderer.sharedMaterials = materials;
            }
            // Parent the complete group so the item's renderer cache can see all new surfaces.
            root.transform.SetParent(product, false);
            return root;
        }

        #endregion
    }
}
