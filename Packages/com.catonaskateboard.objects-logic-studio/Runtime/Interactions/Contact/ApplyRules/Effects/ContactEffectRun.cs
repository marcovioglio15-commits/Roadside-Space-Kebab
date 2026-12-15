using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Prepares, applies and restores the contact effects on one item.</summary>
    internal sealed class ContactEffectRun
    {
        #region Bindings

        /// <summary>Stores the starting color and property block for one material slot.</summary>
        private sealed class TintBinding
        {
            internal readonly Renderer Renderer;
            internal readonly int Slot;
            internal readonly Color Color;
            internal readonly MaterialPropertyBlock Original = new MaterialPropertyBlock();
            internal readonly MaterialPropertyBlock Working = new MaterialPropertyBlock();

            /// <summary>Reads the slot's current color and saves its overrides for restoration.</summary>
            /// <param name="renderer">Configured renderer.</param>
            /// <param name="slot">Material slot with the selected shader property.</param>
            /// <param name="property">Cached shader property ID.</param>
            /// <param name="material">Shared material supplying the fallback color.</param>
            internal TintBinding(Renderer renderer, int slot, int property, Material material)
            {
                // Start from the slot override, then the renderer override or material color.
                Renderer = renderer;
                Slot = slot;
                renderer.GetPropertyBlock(Original, slot);
                if (Original.isEmpty)
                    renderer.GetPropertyBlock(Working);
                Color = Original.HasColor(property) ? Original.GetColor(property)
                    : Original.isEmpty && Working.HasColor(property) ? Working.GetColor(property) : material.GetColor(property);
            }
        }

        #endregion

        #region State

        private readonly List<TintBinding> tints = new List<TintBinding>();
        private ItemMeshChanges meshes;
        private InteractionChangeRun interactions;
        private readonly Color multiplier;
        private readonly int property;

        #endregion

        #region Methods

        #region Preparation

        /// <summary>Caches the shader property ID and color multiplier for this effect.</summary>
        /// <param name="effects">Checked settings for this participant.</param>
        private ContactEffectRun(ContactEffects effects)
        {
            property = Shader.PropertyToID(effects.ColorProperty ?? string.Empty);
            multiplier = effects.Multiplier;
        }

        /// <summary>Finds the tint and mesh targets and checks pending interaction changes.</summary>
        /// <param name="item">Participant receiving these effects.</param>
        /// <param name="effects">Checked settings for this participant.</param>
        /// <param name="run">Receives the prepared effect state.</param>
        /// <param name="warning">Receives the first missing visual or interaction target.</param>
        /// <returns>True when all changes can be prepared on this item.</returns>
        internal static bool TryPrepare(ObjectItem item, ContactEffects effects, out ContactEffectRun run, out string warning)
        {
            run = new ContactEffectRun(effects);
            warning = string.Empty;
            if (effects.Tint)
            {
                // Use only renderers the item owns, within the selected branch.
                Transform branch = ItemMeshChanges.Resolve(item.transform, effects.RendererPath);
                if (branch != null)
                    foreach (Renderer renderer in branch.GetComponentsInChildren<Renderer>(true))
                        if (item.Owns(renderer.transform))
                        {
                            Material[] materials = renderer.sharedMaterials;
                            for (int slot = 0; slot < materials.Length; slot++)
                                if ((effects.MaterialSlot < 0 || effects.MaterialSlot == slot) && materials[slot] != null
                                    && materials[slot].HasColor(run.property))
                                    run.tints.Add(new TintBinding(renderer, slot, run.property, materials[slot]));
                        }
                if (run.tints.Count == 0)
                    warning = "Choose a renderer and material slot on this item that use the selected tint property.";
            }
            if (warning.Length == 0)
                return ItemMeshChanges.TryPrepare(item, effects.Meshes, out run.meshes, out warning)
                    && InteractionChangeRun.TryPrepare(item, effects.Interactions, out run.interactions, out warning);
            return false;
        }

        #endregion

        #region Effects

        /// <summary>Blends the saved color toward the final tint on each prepared material slot.</summary>
        /// <param name="progress">Normalized effect progress.</param>
        internal void Animate(float progress)
        {
            // Read the current block so other property overrides survive this tint update.
            foreach (TintBinding tint in tints)
                if (tint.Renderer != null)
                {
                    tint.Renderer.GetPropertyBlock(tint.Working, tint.Slot);
                    if (tint.Working.isEmpty)
                        tint.Renderer.GetPropertyBlock(tint.Working);
                    tint.Working.SetColor(property, Color.Lerp(tint.Color, tint.Color * multiplier, progress));
                    tint.Renderer.SetPropertyBlock(tint.Working, tint.Slot);
                }
        }

        /// <summary>Rechecks the interaction changes before the rule completes.</summary>
        /// <param name="trigger">Contact item used to check where any new supply will load.</param>
        /// <returns>True when all prepared interaction changes remain valid.</returns>
        internal bool CanCommit(ObjectItem trigger)
        {
            return interactions == null || interactions.CanCommit(trigger);
        }

        /// <summary>Applies mesh changes and queues interaction changes after the timed effect.</summary>
        /// <param name="trigger">Contact item used to place the newly enabled supply.</param>
        internal void Commit(ObjectItem trigger)
        {
            meshes.Commit();
            interactions?.Commit(trigger);
        }

        /// <summary>Restores the saved state when the effect is cancelled or expires.</summary>
        internal void Cancel()
        {
            // Use the same saved state for interrupted effects and completed While Contact effects.
            meshes?.Restore();
            interactions?.Cancel();
            foreach (TintBinding tint in tints)
                if (tint.Renderer != null)
                    tint.Renderer.SetPropertyBlock(tint.Original.isEmpty ? null : tint.Original, tint.Slot);
        }

        #endregion

        #endregion
    }
}
