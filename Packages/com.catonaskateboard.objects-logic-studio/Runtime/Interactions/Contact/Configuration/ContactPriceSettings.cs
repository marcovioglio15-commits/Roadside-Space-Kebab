using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Chooses whether the first or all selected completions release pending earnings.</summary>
    public enum PriceCompletionMode { All, Any }

    /// <summary>Chooses what happens to pending earnings when the object or visit ends.</summary>
    public enum PendingPriceOnDespawn { Discard, Collect }

    /// <summary>Sets which contact earnings are displayed and whether they wait for another interaction.</summary>
    [Serializable]
    public sealed class ContactPriceSettings
    {
        #region Fields

        [Header("Price Collection")]
        [Tooltip("Collect recipe prices and order prices. An order can also price a consumed item without an Assembly Product.")]
        public bool CollectPrice;
        [Tooltip("Play the cash sound when a positive amount reaches the HUD.")]
        public bool Sound = true;
        [Tooltip("Hold these earnings until the selected interactions let the HUD show them.")]
        public bool DeferDisplay;
        [Tooltip("All waits for every selected completion. Any releases earnings on the first.")]
        public PriceCompletionMode CompletionMode;
        [Tooltip("Keep or discard pending earnings when the object disappears or the visit ends.")]
        public PendingPriceOnDespawn OnDespawn;
        [Tooltip("Interactions or dialogue steps on this object that release pending earnings.")]
        public LocalInteractionReference[] CompletionSources = Array.Empty<LocalInteractionReference>();

        #endregion

        #region Methods

        #region Validation

        /// <summary>Checks deferred collection settings and, if an object is supplied, its completion sources.</summary>
        /// <param name="owner">Destination object, or null while editing a reusable preset.</param>
        /// <param name="warning">Receives a missing, repeated or invalid completion choice.</param>
        /// <returns>True when waiting is off or all deferred settings pass.</returns>
        public bool TryValidate(GameObject owner, out string warning)
        {
            warning = string.Empty;
            if (!CollectPrice || !DeferDisplay)
                return true;
            warning = "Choose local completion sources and decide what happens to pending earnings on despawn.";
            if (CompletionSources == null || CompletionSources.Length == 0 || CompletionMode is not (PriceCompletionMode.All or PriceCompletionMode.Any)
                || OnDespawn is not (PendingPriceOnDespawn.Discard or PendingPriceOnDespawn.Collect))
                return false;
            // Check saved names and indexes, then resolve them on the destination when it is available.
            for (int index = 0; index < CompletionSources.Length; index++)
            {
                LocalInteractionReference source = CompletionSources[index];
                ObjectInteraction interaction = owner != null ? source?.Resolve(owner) : null;
                if (source == null || !source.IsValid || source.Step == null || owner != null && interaction == null)
                {
                    warning = "Choose an available interaction or dialogue step for each price completion.";
                    return false;
                }
                if (interaction != null && !source.Step.TryValidate(interaction, out warning))
                    return false;
                // A source and step should appear only once.
                for (int previous = 0; previous < index; previous++)
                    if (CompletionSources[previous].Kind == source.Kind && CompletionSources[previous].Name == source.Name
                        && CompletionSources[previous].Occurrence == source.Occurrence
                        && CompletionSources[previous].Step.Block == source.Step.Block && CompletionSources[previous].Step.Entry == source.Step.Entry)
                    {
                        warning = "Select each price completion step only once.";
                        return false;
                    }
            }
            warning = string.Empty;
            return true;
        }

        #endregion

        #endregion
    }
}
