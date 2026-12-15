using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Applies an item's new look and saves the values needed to undo it.</summary>
    internal sealed class ItemAppearanceChanges
    {
        #region State

        private readonly ItemMeshChanges meshes;
        private readonly Renderer[] renderers;
        private readonly Material[][] original;
        private readonly ItemMaterialReplacement[] replacements;
        private readonly ItemVisibilityChanges visibility;

        #endregion

        #region Methods

        #region Binding

        /// <summary>Saves the current material slots before an ingredient or recipe changes them.</summary>
        /// <param name="geometry">Mesh changes ready to apply.</param>
        /// <param name="targets">Renderers that will receive new materials.</param>
        /// <param name="materials">New material slots for each renderer.</param>
        /// <param name="rendererVisibility">Visibility changes, if any.</param>
        private ItemAppearanceChanges(ItemMeshChanges geometry, Renderer[] targets, ItemMaterialReplacement[] materials,
            ItemVisibilityChanges rendererVisibility)
        {
            meshes = geometry;
            renderers = targets;
            replacements = materials;
            visibility = rendererVisibility;
            original = new Material[targets.Length][];
            // Keep the shared asset references so they can be put back in slot order.
            for (int index = 0; index < targets.Length; index++)
                original[index] = targets[index].sharedMaterials;
        }

        /// <summary>Checks all three appearance lists and saves the state needed to restore them.</summary>
        /// <param name="item">Item to prepare.</param>
        /// <param name="settings">Mesh, material, and visibility changes to prepare.</param>
        /// <param name="changes">Prepared change, ready to commit.</param>
        /// <param name="warning">Explains missing settings or components.</param>
        /// <returns>True when all requested changes are ready.</returns>
        internal static bool TryPrepare(ObjectItem item, ItemAppearanceSettings settings, out ItemAppearanceChanges changes, out string warning)
        {
            changes = null;
            warning = "Configure the appearance replacement lists.";
            return settings != null && ItemVisibilityChanges.TryPrepare(item, settings.Visibility, out ItemVisibilityChanges visibility, out warning)
                && TryPrepare(item, settings.Meshes, settings.Materials, out changes, out warning, visibility);
        }

        /// <summary>Finds the meshes and renderers needed before committing a step.</summary>
        /// <param name="item">Item to prepare.</param>
        /// <param name="geometry">Meshes that will be assigned.</param>
        /// <param name="materials">Materials that will be assigned.</param>
        /// <param name="changes">Prepared change, ready to commit.</param>
        /// <param name="warning">Explains failed mesh or renderer checks.</param>
        /// <param name="visibility">Visibility changes already prepared, if any.</param>
        /// <returns>True when all requested changes are ready.</returns>
        internal static bool TryPrepare(ObjectItem item, ContactMeshReplacement[] geometry, ItemMaterialReplacement[] materials,
            out ItemAppearanceChanges changes, out string warning, ItemVisibilityChanges visibility = null)
        {
            changes = null;
            if (!ItemAppearanceSettings.TryValidate(geometry, materials, out warning)
                || !ItemMeshChanges.TryPrepare(item, geometry, out ItemMeshChanges meshes, out warning))
                return false;
            Renderer[] targets = new Renderer[materials.Length];
            // Find every renderer before saving the original slots.
            for (int index = 0; index < targets.Length; index++)
                if (!ItemAppearanceBindings.TryRenderer(item, materials[index], out targets[index], out warning))
                    return false;
            changes = new ItemAppearanceChanges(meshes, targets, materials, visibility);
            return true;
        }

        #endregion

        #region Application

        /// <summary>Applies the prepared look when an interaction or recipe step commits.</summary>
        internal void Commit()
        {
            meshes.Commit();
            visibility?.Apply(false);
            // The renderer may have been destroyed since preparation.
            for (int index = 0; index < renderers.Length; index++)
                if (renderers[index] != null)
                    renderers[index].sharedMaterials = replacements[index].Materials;
        }

        /// <summary>Restores the item's previous look on detachment or recipe rollback.</summary>
        internal void Restore()
        {
            meshes.Restore();
            visibility?.Apply(true);
            // Restore the slots on renderers that still exist.
            for (int index = 0; index < renderers.Length; index++)
                if (renderers[index] != null)
                    renderers[index].sharedMaterials = original[index];
        }

        #endregion

        #endregion
    }
}
