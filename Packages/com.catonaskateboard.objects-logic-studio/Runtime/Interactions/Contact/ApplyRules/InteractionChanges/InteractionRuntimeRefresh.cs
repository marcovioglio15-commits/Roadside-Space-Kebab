using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Refreshes runtime state after a contact rule edits an interaction.</summary>
    internal static class InteractionRuntimeRefresh
    {
        #region Methods

        #region Binding

        /// <summary>Refreshes an active edited interaction using the update path for its type.</summary>
        /// <param name="feature">Changed interaction whose settings already passed validation.</param>
        internal static void Apply(ObjectInteraction feature)
        {
            if (feature == null || !feature.isActiveAndEnabled)
                return;
            switch (feature)
            {
                // Keep Grab active so it can retain the current hold.
                case ObjectGrab grab:
                    break;
                case ObjectDialogue dialogue:
                    dialogue.RefreshRuntime();
                    break;
                case ObjectDispenser dispenser:
                    dispenser.RefreshDisplay();
                    dispenser.RefreshRuntimeFill();
                    break;
                case ObjectInventoryInteraction inventory:
                    inventory.RefreshRuntimeFill();
                    break;
                case ObjectHover hover:
                    hover.Refresh();
                    break;
                default:
                    // Re-enable other interactions so they rebuild from the new settings.
                    feature.enabled = false;
                    feature.enabled = true;
                    break;
            }
            RebindRoot(feature.gameObject);
        }

        /// <summary>Reloads item links, carry geometry and the targeting registry after an interaction change.</summary>
        /// <param name="root">Object whose interactions changed.</param>
        internal static void RebindRoot(GameObject root)
        {
            if (root.TryGetComponent(out ObjectItem item))
                item.RefreshRuntimeBindings();
            if (root.TryGetComponent(out ObjectGrab grab) && grab.isActiveAndEnabled)
                grab.RefreshCarryGeometry();
            SingleInteractionRegistry.Invalidate();
        }

        #endregion

        #endregion
    }
}
