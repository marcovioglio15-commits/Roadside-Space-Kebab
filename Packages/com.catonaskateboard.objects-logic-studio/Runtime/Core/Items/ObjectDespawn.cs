using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Finds and removes the whole item when a collider enters a despawn zone.</summary>
    internal static class ObjectDespawn
    {
        #region Methods
        #region Removal

        /// <summary>Finds the item that owns the contacted collider.</summary>
        /// <param name="shape">Contacted collider or trigger.</param>
        /// <returns>The item, identity or body root; otherwise the contacted GameObject.</returns>
        internal static GameObject Root(Collider shape)
        {
            Transform root = shape.attachedRigidbody != null ? shape.attachedRigidbody.transform : shape.transform;
            ObjectItem item = root.GetComponentInParent<ObjectItem>();
            if (item != null)
                return item.gameObject;
            CatOnASkateboard.StudioIdentity.ObjectIdentity identity = root.GetComponentInParent<CatOnASkateboard.StudioIdentity.ObjectIdentity>();
            return identity != null ? identity.gameObject : root.gameObject;
        }

        /// <summary>Recycles a sauce drop or disables the item before scheduling destruction.</summary>
        /// <param name="target">Independent object being removed from gameplay.</param>
        internal static void Remove(GameObject target)
        {
            if (target == null || !target.activeSelf)
                return;
            // Return sauce drops to the pool so its bodies can be reused.
            if (target.TryGetComponent(out LiquidDroplet droplet))
            {
                droplet.Recycle();
                return;
            }
            ObjectContactModifier.EndPrices(target);
            target.SetActive(false);
            Object.Destroy(target);
        }

        #endregion
        #endregion
    }
}
