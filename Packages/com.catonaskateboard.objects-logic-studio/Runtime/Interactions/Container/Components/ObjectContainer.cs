using System;
using System.Collections.Generic;
using CatOnASkateboard.StudioIdentity;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Stores carried items, refills a linked dispenser or scoops stock while held.</summary>
    [AddComponentMenu("Objects Logic Studio/Object Container")]
    public sealed class ObjectContainer : ObjectInventoryInteraction
    {
        #region Serialized Fields

        [Header("Container")]
        [Tooltip("Choose accepted items, capacity and how the contents appear.")]
        [SerializeField]
        private ContainerSettings settings = new ContainerSettings();

        #endregion

        #region State

        private readonly List<StoredObject> stored = new List<StoredObject>();
        private bool transferring;
        private int fillCount;
        private bool fillInitialized;
        private ScoopRun scoop;
        private ContainerFillVisuals itemFill;
        private bool hasItemFill;
        private bool itemFillSuppressed;

        #endregion

        #region Properties

        /// <summary>Settings for deposits, scoops and fill display.</summary>
        public ContainerSettings Settings => settings;
        /// <summary>Number of originals held in storage.</summary>
        public int StoredCount => stored.Count;
        /// <summary>Number of portions in scoop mode or originals in storage mode.</summary>
        public int FillCount => settings.ScoopFromDispenser ? fillInitialized ? fillCount : settings.InitialFill : stored.Count;
        /// <summary>Limits one scoop to the available space and the amount configured for this ingredient.</summary>
        internal int ScoopSpace => Mathf.Min(settings.ScoopAmount, settings.Capacity - FillCount);
        /// <summary>Whether a scoop currently owns this held object's movement.</summary>
        internal bool IsScooping => scoop != null && scoop.Active;
        /// <summary>Whether the container binds input. Scoop mode uses its binding only when assigned.</summary>
        public override bool UsesInput => !settings.ScoopFromDispenser || Action != null;
        /// <summary>Interaction type used by the workspace and action router.</summary>
        public override SingleInteractionKind Kind => SingleInteractionKind.Container;
        /// <summary>Range and aim checks for targeting the container.</summary>
        public override TransferTargetSettings Target => settings.Target;

        #endregion

        #region Methods

        #region Session

        /// <summary>Clears stored entries, scoops and fill models when Play Mode starts.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void ResetSession()
        {
            // Reset the inventory even if Unity keeps the scene objects.
            foreach (ObjectContainer container in FindObjectsByType<ObjectContainer>(FindObjectsInactive.Include))
            {
                container.stored.Clear();
                container.itemFill?.Clear();
                container.itemFill = null;
                container.transferring = false;
                container.scoop?.Cancel();
                container.scoop = null;
                container.fillInitialized = false;
                container.itemFillSuppressed = false;
            }
        }

        #endregion

        #region Validation

        /// <summary>Checks the applied setup before the container binds input.</summary>
        /// <param name="warning">Receives the first setting or dependency to fix.</param>
        /// <returns>True when the current settings pass.</returns>
        protected override bool TryValidateSettings(out string warning)
        {
            return TryValidate(settings, out warning);
        }

        /// <summary>Checks the settings, fill steps and components the selected mode needs.</summary>
        /// <param name="configuration">Container settings to check.</param>
        /// <param name="warning">Receives the first setting or dependency to fix.</param>
        /// <returns>True when the setup passes for this object.</returns>
        public bool TryValidate(ContainerSettings configuration, out string warning)
        {
            // Check the preset settings and resolve its fill targets on the item.
            warning = "Container settings are missing.";
            if (configuration == null || !configuration.TryValidate(out warning)
                || !InventoryFillStep.CanBind(configuration.FillSteps, Item, out warning))
                return false;
            if (configuration.ScoopFromDispenser)
            {
                warning = "Scoop From Dispenser needs Grab. Clear stored supply on the local Dispenser if it is enabled.";
                if (GetComponent<ObjectGrab>() == null || GetComponent<ObjectDispenser>() is ObjectDispenser local && local.Settings.StoredSupply)
                    return false;
                return ScoopRun.ValidateVisual(transform, configuration.ScoopAnimation, out warning);
            }
            if (configuration.LimitToDispenserSpace && (GetComponent<ObjectDispenser>() is not ObjectDispenser dispenser
                || dispenser.Settings.Unlimited || dispenser.Settings.Stock <= 0))
                warning = "Limit to Dispenser Space requires a finite Dispenser on this object with positive Stock.";
            else if (configuration.RefillDispenser && (GetComponent<ObjectDispenser>() is not ObjectDispenser supply
                || supply.Settings.UseContainer || supply.Settings.Unlimited || supply.Settings.Stock <= 0))
                warning = "Refill Dispenser requires finite prefab supply on this same object.";
            return warning.Length == 0;
        }

        #endregion

        #region Inventory

        /// <summary>Checks whether a child Rigidbody belongs to stored contents.</summary>
        /// <param name="body">Nested body found while checking a grab of the container.</param>
        /// <returns>True when the body is under a stored original.</returns>
        internal bool OwnsStoredBody(Rigidbody body)
        {
            foreach (StoredObject entry in stored)
                if (entry.Grab != null && body.transform.IsChildOf(entry.Grab.transform))
                    return true;
            return false;
        }

        /// <summary>Checks whether the container can accept the carried item.</summary>
        /// <param name="grab">Object occupying the observer's carry slot.</param>
        /// <returns>True when the item matches, fits and can be moved into storage or used for refill.</returns>
        internal bool CanStore(ObjectGrab grab)
        {
            // Clear missing entries before checking free space and the carried item's flags.
            Prune();
            if (settings.ScoopFromDispenser || transferring || !Available(InteractionChannels.Transfer) || Item.IsReserved || grab == null || !grab.IsHeld
                || transform.IsChildOf(grab.transform) || grab.transform.IsChildOf(transform)
                || !settings.RefillDispenser && (!settings.Unlimited && stored.Count >= settings.Capacity
                    || settings.LimitToDispenserSpace && (Dispenser == null || !Dispenser.HasStorageSpace(stored.Count)))
                || settings.RefillDispenser && (Dispenser == null || !Dispenser.CanRefill(grab.Units))
                || grab.Identity == null || !grab.Identity.Matches(settings.AllowedFlags, settings.Match))
                return false;
            // Keep the entire item available to its current interactions if any part is reserved.
            foreach (ObjectItem item in grab.GetComponentsInChildren<ObjectItem>(true))
                if (item.IsReserved || item.IsBlocked(InteractionChannels.Transfer))
                    return false;
            return true;
        }

        /// <summary>Moves the carried item into storage or consumes it to refill the linked dispenser.</summary>
        /// <param name="grab">Eligible carried item.</param>
        /// <returns>True after storage or refill succeeds.</returns>
        internal bool Store(ObjectGrab grab)
        {
            // Recheck the deposit before releasing Grab and changing the inventory.
            if (!CanStore(grab))
                return false;
            transferring = true;
            try
            {
                grab.Cancel();
                if (settings.RefillDispenser)
                {
                    if (!Refill(grab))
                        return false;
                }
                else
                {
                    StoredObject entry = new StoredObject(grab);
                    entry.Suspend(this, stored.Count);
                    stored.Add(entry);
                }
                // Publish events after updating stock and appearance.
                RefreshFill();
                Signal(InteractionMoment.Started);
                Signal(InteractionMoment.Completed);
                return true;
            }
            finally
            {
                transferring = false;
            }
        }

        /// <summary>Reserves the two items and consumes the deposit before refilling stock.</summary>
        /// <param name="grab">Accepted item released from the player's carry slot.</param>
        /// <returns>True when the dispenser stock was replenished.</returns>
        private bool Refill(ObjectGrab grab)
        {
            ObjectItem victim = grab.Item;
            if (!Item.Acquire(this, InteractionChannels.None))
                return false;
            try
            {
                if (!victim.Acquire(this, InteractionChannels.None) || !Item.Consume(victim, this, out _))
                    return false;
                Dispenser.Refill(grab.Units);
                return true;
            }
            finally
            {
                victim.Release(this);
                Item.Release(this);
            }
        }

        /// <summary>Checks whether stored items can be taken out by the dispenser.</summary>
        /// <returns>True when a linked Dispenser can attempt recovery.</returns>
        internal bool HasStoredItem()
        {
            // Recovery ignores the deposit lock and still checks the shared Transfer restrictions.
            Prune();
            return !transferring && gameObject.activeInHierarchy && !Item.IsReserved
                && !Item.IsBlocked(InteractionChannels.Transfer) && stored.Count > 0;
        }

        /// <summary>Checks whether the last stored original fits the hand or the player's occupied weapon wheel.</summary>
        /// <param name="held">Currently held object, or null when the hand is free.</param>
        /// <returns>True when the available original can be offered for pickup.</returns>
        internal bool FitsHand(ObjectGrab held) => stored.Count > 0
            && (held == null || held.HasWeaponSlot(stored[stored.Count - 1].Weapon));

        /// <summary>Returns the last stored original and puts it back if pickup fails.</summary>
        /// <param name="observer">Player receiving the stored object.</param>
        /// <param name="position">World output position.</param>
        /// <param name="rotation">World output orientation.</param>
        /// <param name="grab">Receives the Grab component of the recovered item.</param>
        /// <param name="source">Dispenser root ignored during the pickup transition.</param>
        /// <param name="duration">Seconds spent travelling from the dispenser to the carry pose.</param>
        /// <param name="carry">Whether to acquire the player's carry slot or release the original at the output pose.</param>
        /// <returns>True when the original is held or was released at the outlet.</returns>
        internal bool TryTake(HoverObserver observer, Vector3 position, Quaternion rotation, out ObjectGrab grab, Transform source, float duration, bool carry)
        {
            grab = null;
            if (!HasStoredItem() || carry && (observer == null || !FitsHand(observer.HeldObject)))
                return false;
            transferring = true;
            StoredObject entry = stored[stored.Count - 1];
            try
            {
                entry.Restore(position, rotation);
                if (!carry || entry.Grab.Begin(observer, source, duration) && entry.Grab.IsHeld)
                {
                    grab = entry.Grab;
                    stored.RemoveAt(stored.Count - 1);
                    RefreshFill();
                    return true;
                }
                // Restore storage state when the hand could not take the item.
                entry.Suspend(this, stored.Count - 1);
                return false;
            }
            finally
            {
                transferring = false;
            }
        }

        /// <summary>Clears missing originals when the inventory is queried or changed.</summary>
        private void Prune()
        {
            // Recheck the capacity and visuals after another system removes a stored original.
            bool changed = false;
            for (int index = stored.Count - 1; index >= 0; index--)
                if (stored[index].Grab == null)
                {
                    stored.RemoveAt(index);
                    changed = true;
                }
            if (changed)
                RefreshFill();
        }

        #endregion

        #region Scoop

        /// <summary>Gets the next original for dispenser checks while it stays stored.</summary>
        /// <returns>The last available item, or null when empty.</returns>
        internal ObjectItem PeekStored()
        {
            Prune();
            return stored.Count > 0 ? stored[stored.Count - 1].Grab.Item : null;
        }

        /// <summary>Consumes a stored original that still sits at the top of the stack.</summary>
        /// <param name="expected">Exact original selected when the dispenser reserved supply.</param>
        /// <returns>True when the same original was removed.</returns>
        internal bool ConsumeStored(ObjectItem expected)
        {
            // Match the exact last entry so a scoop cannot consume a different item.
            if (stored.Count == 0 || stored[stored.Count - 1].Grab.Item != expected)
                return false;
            stored.RemoveAt(stored.Count - 1);
            // Detach it so its suspended body does not remain under a grabbable dispenser.
            expected.transform.SetParent(null, true);
            expected.ConsumeSelf();
            RefreshFill();
            return true;
        }

        /// <summary>Reserves compatible supply for the held container and starts its scoop.</summary>
        /// <param name="source">Targeted dispenser supplying the portions.</param>
        /// <param name="grab">Grab currently carrying this container.</param>
        /// <returns>True when the scoop started, even if it runs without animation.</returns>
        internal bool TryScoop(ObjectDispenser source, ObjectGrab grab)
        {
            // Check room and availability before asking the dispenser to reserve a portion.
            if (!settings.ScoopFromDispenser || IsScooping || grab == null || !grab.CanScoop || grab.gameObject != gameObject
                || !Available(InteractionChannels.Transfer) || Item.IsReserved || FillCount >= settings.Capacity
                || source == null || source.transform.IsChildOf(transform) || transform.IsChildOf(source.transform)
                || !source.MatchesScoop(this) || !source.TryReserveScoop(this, out ObjectItem output))
                return false;
            // Keep the container held and release both reservations if setup fails.
            if (!Item.Acquire(this, InteractionChannels.Release | InteractionChannels.Transfer))
            {
                source.ReleaseScoop(this);
                return false;
            }
            if (!ScoopRun.TryCreate(this, source, grab, output, out scoop, out string warning))
            {
                Item.Release(this);
                source.ReleaseScoop(this);
                Debug.LogWarning(warning, this);
                return false;
            }
            ScoopRun operation = scoop;
            grab.BeginScoop(scoop, source);
            source.Signal(InteractionMoment.Started);
            Signal(InteractionMoment.Started);
            operation.Start();
            return true;
        }

        /// <summary>Adds the scooped portions after the dispenser has withdrawn them.</summary>
        /// <param name="amount">Portions successfully withdrawn during this scoop.</param>
        internal void CommitScoop(int amount)
        {
            // Start the first successful scoop from the configured initial fill.
            if (!fillInitialized)
            {
                fillCount = settings.InitialFill;
                fillInitialized = true;
            }
            fillCount += amount;
            RefreshFill();
        }

        /// <summary>Clears the scoop and releases the container's temporary reservation.</summary>
        internal void EndScoop()
        {
            Item.Release(this);
            scoop = null;
        }

        /// <summary>Checks visual fill support before registering the interaction.</summary>
        protected override void OnEnable()
        {
            if (InteractionRuntimeState.IsStaging)
                return;
            CheckItemFill();
            base.OnEnable();
        }

        /// <summary>Checks if any active fill step can show copies of the ingredients.</summary>
        internal void CheckItemFill()
        {
            hasItemFill = settings.SupportsItemFill && settings.FillSteps != null
                && Array.Exists(settings.FillSteps, step => step is { Mode: InventoryFillMode.ActualItemFill });
        }

        /// <summary>Records the recipe flags and optionally the look of a scooped portion.</summary>
        /// <param name="source">Scooped item or its supply prefab.</param>
        internal void RecordScoopPortion(GameObject source)
        {
            // Keep ingredient flags for recipes even when the container shows no copies.
            if (source.TryGetComponent(out ObjectItem portion) && portion.CaptureRecipeFlags() is ObjectFlag[] ingredients)
                Item.ApplyIngredient(ingredients);
            if (!hasItemFill)
                return;
            itemFill ??= new ContainerFillVisuals(transform);
            itemFill.Record(source);
        }

        /// <summary>Updates the fill models for the current step or hides them when unused.</summary>
        /// <param name="index">Selected fill step, or minus one below the first threshold.</param>
        internal void RefreshItemFill(int index)
        {
            if (!hasItemFill || !isActiveAndEnabled)
            {
                itemFill?.Hide();
                return;
            }
            InventoryFillStep step = index >= 0 ? settings.FillSteps[index] : null;
            if (step is not { Mode: InventoryFillMode.ActualItemFill } || FillCount <= 0)
            {
                itemFill?.Hide();
                return;
            }
            itemFill ??= new ContainerFillVisuals(transform);
            itemFill.SetSuppressed(itemFillSuppressed);
            itemFill.Update(step.ItemFill, FillCount, settings.InitialFill, settings.ScoopFromDispenser ? null : stored);
        }

        /// <summary>Temporarily hides fill models while an assembly preview is visible.</summary>
        /// <param name="suppressed">Whether a provisional assembly mesh replaces those visual copies.</param>
        internal void SetItemFillSuppressed(bool suppressed)
        {
            if (itemFillSuppressed == suppressed)
                return;
            itemFillSuppressed = suppressed;
            itemFill?.SetSuppressed(suppressed);
        }

        /// <summary>Removes the fill models when the container is destroyed.</summary>
        private void OnDestroy()
        {
            itemFill?.Clear();
        }

        /// <summary>Cancels the scoop and hides fill models before unregistering the interaction.</summary>
        protected override void OnDisable()
        {
            if (InteractionRuntimeState.IsStaging)
                return;
            scoop?.Cancel();
            itemFill?.Hide();
            base.OnDisable();
        }

        #endregion

        #endregion
    }
}
