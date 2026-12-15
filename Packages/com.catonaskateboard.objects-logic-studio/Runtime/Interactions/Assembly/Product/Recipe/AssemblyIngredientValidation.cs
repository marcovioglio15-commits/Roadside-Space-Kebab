using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Checks whether a loose ingredient or a finished product can enter another recipe.</summary>
    internal static class AssemblyIngredientValidation
    {
        #region Methods

        #region Eligibility

        /// <summary>Checks body, colliders and ownership before transferring the whole ingredient to a magnet.</summary>
        /// <param name="product">Destination product or its source prefab.</param>
        /// <param name="grab">Proposed ingredient's root interaction.</param>
        /// <param name="requireHeld">Whether the player must currently carry the ingredient.</param>
        /// <param name="previous">Unfinished product whose parts are being transferred during a recipe revision, if any.</param>
        /// <returns>True when the whole ingredient can transfer into one magnet.</returns>
        internal static bool Allows(ObjectAssemblyProduct product, ObjectGrab grab, bool requireHeld, ObjectAssemblyProduct previous = null)
        {
            // A revision can reuse suspended parts only from the product it is replacing.
            if (!requireHeld && previous != null && previous.CanRevise && grab != null
                && grab.TryGetComponent(out ObjectAssemblyPart available) && available.Product == previous && available.Grab == grab)
                return grab.Item != null && !grab.Item.IsConsumed && !grab.Item.IsReserved;
            // Check the outer ingredient and reject a move into its own hierarchy.
            if (grab == null || grab.RequiresAssemblyRelease || !grab.isActiveAndEnabled || requireHeld && !grab.IsHeld || grab.Identity == null
                || grab.transform.IsChildOf(product.transform) || product.transform.IsChildOf(grab.transform)
                || !ObjectGrab.ValidateBody(grab.gameObject, out _) || grab.GetComponentsInChildren<Joint>(true).Length > 0)
                return false;
            if (grab.TryGetComponent(out ObjectAssemblyProduct ingredient) && (!ingredient.isActiveAndEnabled || !ingredient.IsComplete)
                || grab.TryGetComponent(out ObjectAssemblyPart attached) && attached.Product != null)
                return false;
            // A consumed, reserved or blocked child also prevents transfer of the parent ingredient.
            foreach (ObjectItem item in grab.GetComponentsInChildren<ObjectItem>(true))
                if (item.IsConsumed || item.IsReserved || item.IsBlocked(InteractionChannels.Assembly))
                    return false;
            foreach (Collider collider in grab.GetComponentsInChildren<Collider>(true))
                if (collider.enabled && collider.gameObject.activeInHierarchy
                    && collider is not (BoxCollider or SphereCollider or CapsuleCollider or MeshCollider { convex: true, sharedMesh: not null }))
                    return false;
            return true;
        }

        #endregion

        #endregion
    }
}
