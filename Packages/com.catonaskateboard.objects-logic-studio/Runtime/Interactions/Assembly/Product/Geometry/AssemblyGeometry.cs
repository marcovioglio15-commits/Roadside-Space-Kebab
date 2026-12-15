using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Copies an attached ingredient's collider shapes onto the product while its originals are suspended.</summary>
    internal static class AssemblyGeometry
    {
        #region Methods

        #region Compound Geometry

        /// <summary>Builds the product's collision copy from the ingredient's supported shapes.</summary>
        /// <param name="ingredient">Ingredient already placed in its product-local pose.</param>
        /// <param name="colliders">Original owned shapes captured before suspension.</param>
        /// <param name="shapes">Links original colliders to their copies for mesh changes.</param>
        /// <returns>Inactive collision objects that can be enabled after the original shapes are suspended.</returns>
        internal static GameObject Create(Transform ingredient, Collider[] colliders, Dictionary<Collider, Collider> shapes)
        {
            // Copy parent paths so local scale and rotation still match the visible ingredient.
            GameObject root = new GameObject("Assembly Physics · " + ingredient.name);
            root.SetActive(false);
            root.transform.SetParent(ingredient.parent, false);
            CopyPose(ingredient, root.transform);
            Dictionary<Transform, Transform> paths = new Dictionary<Transform, Transform> { { ingredient, root.transform } };
            foreach (Collider source in colliders)
            {
                if (source == null || !source.enabled || !InteractionHierarchy.ActiveWithin(source.transform, ingredient))
                    continue;
                Transform target = Resolve(source.transform, paths);
                Collider shape = source switch
                {
                    BoxCollider box => CopyBox(target.gameObject.AddComponent<BoxCollider>(), box),
                    SphereCollider sphere => CopySphere(target.gameObject.AddComponent<SphereCollider>(), sphere),
                    CapsuleCollider capsule => CopyCapsule(target.gameObject.AddComponent<CapsuleCollider>(), capsule),
                    MeshCollider mesh => CopyMesh(target.gameObject.AddComponent<MeshCollider>(), mesh),
                    _ => null
                };
                if (shape == null)
                    continue;
                shape.sharedMaterial = source.sharedMaterial;
                shape.isTrigger = source.isTrigger;
                shape.contactOffset = source.contactOffset;
                shape.includeLayers = source.includeLayers;
                shape.excludeLayers = source.excludeLayers;
                shape.layerOverridePriority = source.layerOverridePriority;
                shape.providesContacts = source.providesContacts;
                shapes.Add(source, shape);
            }
            return root;
        }

        /// <summary>Finds or copies the parent chain for a collider under the product.</summary>
        /// <param name="source">Source collider transform or one of its ancestors.</param>
        /// <param name="paths">Already mirrored source-to-product paths.</param>
        /// <returns>The corresponding transform under the product's collision branch.</returns>
        private static Transform Resolve(Transform source, Dictionary<Transform, Transform> paths)
        {
            if (paths.TryGetValue(source, out Transform target))
                return target;
            Transform parent = Resolve(source.parent, paths);
            target = new GameObject(source.name).transform;
            target.SetParent(parent, false);
            CopyPose(source, target);
            target.gameObject.SetActive(source.gameObject.activeSelf);
            paths.Add(source, target);
            return target;
        }

        /// <summary>Matches the original object's local pose, scale and layer.</summary>
        /// <param name="source">Configured ingredient transform.</param>
        /// <param name="target">New collision-only transform.</param>
        private static void CopyPose(Transform source, Transform target)
        {
            target.SetLocalPositionAndRotation(source.localPosition, source.localRotation);
            target.localScale = source.localScale;
            target.gameObject.layer = source.gameObject.layer;
        }

        /// <summary>Sets the copied box's local center and size.</summary>
        /// <param name="target">New shape.</param>
        /// <param name="source">Original shape.</param>
        /// <returns>The configured shape.</returns>
        private static Collider CopyBox(BoxCollider target, BoxCollider source)
        {
            target.center = source.center;
            target.size = source.size;
            return target;
        }

        /// <summary>Sets the copied sphere's local center and radius.</summary>
        /// <param name="target">New shape.</param>
        /// <param name="source">Original shape.</param>
        /// <returns>The configured shape.</returns>
        private static Collider CopySphere(SphereCollider target, SphereCollider source)
        {
            target.center = source.center;
            target.radius = source.radius;
            return target;
        }

        /// <summary>Copies capsule dimensions and its local axis.</summary>
        /// <param name="target">New shape.</param>
        /// <param name="source">Original shape.</param>
        /// <returns>The configured shape.</returns>
        private static Collider CopyCapsule(CapsuleCollider target, CapsuleCollider source)
        {
            target.center = source.center;
            target.radius = source.radius;
            target.height = source.height;
            target.direction = source.direction;
            return target;
        }

        /// <summary>Uses the same convex mesh and cooking settings on the collider copy.</summary>
        /// <param name="target">New shape.</param>
        /// <param name="source">Original shape.</param>
        /// <returns>The configured shape.</returns>
        private static Collider CopyMesh(MeshCollider target, MeshCollider source)
        {
            // Set the options and convex flag before assigning the mesh Unity will cook.
            target.cookingOptions = source.cookingOptions;
            target.convex = source.convex;
            target.sharedMesh = source.sharedMesh;
            return target;
        }

        #endregion

        #endregion
    }
}
