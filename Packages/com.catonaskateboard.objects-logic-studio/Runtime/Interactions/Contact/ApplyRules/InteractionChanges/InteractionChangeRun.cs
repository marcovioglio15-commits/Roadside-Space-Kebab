using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Checks and applies a batch of interaction changes for one contact item.</summary>
    internal sealed class InteractionChangeRun
    {
        #region Types

        /// <summary>Stores an operation and the specific component it will change.</summary>
        private readonly struct Operation
        {
            internal readonly InteractionChangeSettings Settings;
            internal readonly ObjectInteraction Feature;
            internal readonly bool Added;
            internal readonly bool RequiresEmptySupply;
            /// <summary>Whether Enable should refill the active empty scoop display.</summary>
            internal bool ReloadsSupply => RequiresEmptySupply && Settings.Operation == InteractionChangeOperation.Enable;

            #region Methods

            /// <summary>Saves the exact target and conditions to recheck at completion.</summary>
            /// <param name="settings">Operation settings from the contact rule.</param>
            /// <param name="feature">Existing or staged interaction.</param>
            /// <param name="added">Whether this batch created the component.</param>
            /// <param name="requiresEmptySupply">Whether the dispenser must still be empty at Apply.</param>
            internal Operation(InteractionChangeSettings settings, ObjectInteraction feature, bool added, bool requiresEmptySupply = false)
            {
                Settings = settings;
                Feature = feature;
                Added = added;
                RequiresEmptySupply = requiresEmptySupply;
            }

            #endregion
        }

        #endregion

        #region State

        private static readonly HashSet<InteractionChangeRun> claimed = new HashSet<InteractionChangeRun>();
        private readonly ObjectItem item;
        private readonly List<Operation> operations = new List<Operation>();
        private readonly Dictionary<ObjectInteraction, InteractionRuntimeSnapshot> snapshots = new Dictionary<ObjectInteraction, InteractionRuntimeSnapshot>();
        private readonly HashSet<ObjectInteraction> removed = new HashSet<ObjectInteraction>();
        private readonly HashSet<ObjectInteraction> created = new HashSet<ObjectInteraction>();
        private readonly Dictionary<ObjectInteraction, bool> availability = new Dictionary<ObjectInteraction, bool>();
        private bool applied;
        private bool cancelled;
        private ScoopDisplayAnchor supplyAnchor;
        private bool contactSupply;

        #endregion

        #region Methods

        #region Preparation

        /// <summary>Starts a batch for the item receiving the changes.</summary>
        /// <param name="item">Reserved contact participant.</param>
        private InteractionChangeRun(ObjectItem item)
        {
            this.item = item;
        }

        /// <summary>Resolves all targets and tests the combined settings before the contact starts.</summary>
        /// <param name="item">Reserved participant receiving edits.</param>
        /// <param name="settings">Operations in the order to prepare them.</param>
        /// <param name="run">Receives the prepared batch, or null for an empty list.</param>
        /// <param name="warning">Receives a missing interaction, group or dependency when one is found.</param>
        /// <returns>True when the batch passes its preparation checks.</returns>
        internal static bool TryPrepare(ObjectItem item, InteractionChangeSettings[] settings, out InteractionChangeRun run, out string warning)
        {
            run = null;
            warning = string.Empty;
            if (settings.Length == 0)
                return true;
            InteractionChangeRun proposed = new InteractionChangeRun(item);
            try
            {
                foreach (InteractionChangeSettings change in settings)
                {
                    if (!change.TryValidate(out warning))
                        return proposed.Reject(out run);
                    // Resolve which interactions can actually be enabled or disabled.
                    if (change.Operation is InteractionChangeOperation.Enable or InteractionChangeOperation.Disable)
                    {
                        if (!proposed.PrepareAvailability(change))
                            return proposed.Reject(out run);
                        continue;
                    }
                    // A removal can succeed when the target is already gone.
                    if (change.Operation == InteractionChangeOperation.Remove)
                    {
                        proposed.PrepareRemoval(change);
                        continue;
                    }
                    ObjectInteraction feature;
                    bool added = false;
                    if (change.Operation == InteractionChangeOperation.Add)
                    {
                        if (proposed.HasEnabled(change.Kind, null))
                            return proposed.Reject(out run);
                        // Reuse a removed component so its existing references stay valid.
                        feature = InteractionRuntimeState.FindRemoved(item.gameObject, change.Kind);
                        foreach (Operation previous in proposed.operations)
                            if (previous.Settings.Operation == InteractionChangeOperation.Remove && previous.Settings.Kind == change.Kind)
                                feature = previous.Feature;
                        if (feature == null)
                        {
                            if (!proposed.CanCreate(change.Kind, out warning))
                                return proposed.Reject(out run);
                            using (InteractionRuntimeState.Stage())
                            {
                                feature = InteractionRuntimeCatalog.Create(change.Kind, item.gameObject);
                                feature.enabled = false;
                            }
                            added = true;
                            proposed.created.Add(feature);
                        }
                    }
                    else
                        feature = change.Target.Resolve(item.gameObject);
                    if (feature == null)
                    {
                        warning = "Select an interaction that exists on the affected object.";
                        return proposed.Reject(out run);
                    }
                    proposed.operations.Add(new Operation(change, feature, added));
                }
                if (proposed.operations.Count == 0)
                    return true;
                // Test the combined settings and restore fields before leaving preparation.
                bool valid = proposed.StageValues(out warning);
                proposed.Restore(false);
                if (!valid)
                    return proposed.Reject(out run);
                claimed.Add(proposed);
                run = proposed;
                return true;
            }
            catch (Exception exception) when (exception is ArgumentException or InvalidCastException or OverflowException)
            {
                proposed.Restore(false);
                warning = exception.Message;
                return proposed.Reject(out run);
            }
        }

        /// <summary>Queues removal of the exact target or every matching interaction.</summary>
        /// <param name="change">Removal selection from the reusable contact preset.</param>
        private void PrepareRemoval(InteractionChangeSettings change)
        {
            // Missing targets leave the removal list empty.
            if (!change.Target.AllOfType)
            {
                ObjectInteraction feature = change.Target.Resolve(item.gameObject);
                if (feature != null)
                    operations.Add(new Operation(change, feature, false));
                return;
            }
            foreach (ObjectInteraction feature in item.GetComponents<ObjectInteraction>())
                if (InteractionRuntimeCatalog.KindOf(feature) == change.Kind && !InteractionRuntimeState.IsRemoved(feature))
                    operations.Add(new Operation(change, feature, false));
        }

        /// <summary>Queues an enable, disable or empty supply reload when the target allows it.</summary>
        /// <param name="change">Type or exact interaction selected by the contact rule.</param>
        /// <returns>True when an eligible target can change without an activation conflict.</returns>
        private bool PrepareAvailability(InteractionChangeSettings change)
        {
            bool enable = change.Operation == InteractionChangeOperation.Enable;
            if (!change.Target.AllOfType)
            {
                // An exact Enable can reload an active dispenser if its supply is empty.
                ObjectInteraction feature = change.Target.Resolve(item.gameObject);
                if (feature == null)
                    return false;
                bool reload = enable && feature is ObjectDispenser { CanReloadScoopSupply: true };
                if (feature.enabled == enable && !reload)
                    return false;
                if (enable && feature is ObjectDispenser { SupportsScoopLoading: true } dispenser)
                    StageDepletedSupply(dispenser);
                if (enable && HasEnabled(change.Kind, feature))
                    return false;
                operations.Add(new Operation(change, feature, false, reload));
                return true;
            }

            // A type-wide selection changes the first eligible component.
            if (enable && HasEnabled(change.Kind, null))
                return false;
            int previousCount = operations.Count;
            foreach (ObjectInteraction feature in item.GetComponents<ObjectInteraction>())
                if (InteractionRuntimeCatalog.KindOf(feature) == change.Kind && !InteractionRuntimeState.IsRemoved(feature)
                    && feature.enabled != enable)
                {
                    operations.Add(new Operation(change, feature, false));
                    break;
                }
            return operations.Count > previousCount;
        }

        /// <summary>Queues disablement for a different dispenser that has run out of stock.</summary>
        /// <param name="incoming">Dispenser the loading pack wants to enable.</param>
        private void StageDepletedSupply(ObjectDispenser incoming)
        {
            // Only empty Scoop Only displays can yield their slot to a new recipe.
            foreach (ObjectDispenser source in item.GetComponents<ObjectDispenser>())
                if (source != incoming && source.enabled && source.CanYieldSupply && !YieldsSupply(source))
                    operations.Add(new Operation(new InteractionChangeSettings
                    {
                        Operation = InteractionChangeOperation.Disable,
                        Target = new RuntimeInteractionReference { Kind = InteractionRuntimeKind.Dispenser }
                    }, source, false, true));
        }

        /// <summary>Checks whether an empty display is queued to make room for a different one.</summary>
        /// <param name="feature">Interaction to check for a pending supply change.</param>
        /// <returns>True when this batch will disable the empty dispenser.</returns>
        private bool YieldsSupply(ObjectInteraction feature)
        {
            if (feature is not ObjectDispenser { CanYieldSupply: true })
                return false;
            foreach (Operation operation in operations)
                if (operation.Feature == feature && operation.RequiresEmptySupply && !operation.ReloadsSupply)
                    return true;
            return false;
        }

        /// <summary>Checks for an enabled interaction of this type or a pending activation.</summary>
        /// <param name="kind">Interaction type that would become enabled.</param>
        /// <param name="except">Interaction being edited, if any.</param>
        /// <returns>True when another interaction of the same type is active or queued.</returns>
        private bool HasEnabled(InteractionRuntimeKind kind, ObjectInteraction except)
        {
            foreach (ObjectInteraction feature in item.GetComponents<ObjectInteraction>())
                if (feature != except && feature.enabled && InteractionRuntimeCatalog.KindOf(feature) == kind && !YieldsSupply(feature))
                    return true;
            if (Claims(kind, except))
                return true;
            // Keep checking other prepared batches after a completed rule gives up its reservation.
            foreach (InteractionChangeRun run in claimed)
                if (run != this && run.item == item && run.Claims(kind, null))
                    return true;
            return false;
        }

        /// <summary>Checks for an Add or Enable of this type in the current batch.</summary>
        /// <param name="kind">Type being checked for a conflict.</param>
        /// <param name="except">Current interaction to skip while rechecking the batch.</param>
        /// <returns>True when a different operation will activate this type.</returns>
        private bool Claims(InteractionRuntimeKind kind, ObjectInteraction except)
        {
            foreach (Operation operation in operations)
                if (operation.Feature != except && operation.Settings.Kind == kind
                    && operation.Settings.Operation is InteractionChangeOperation.Add or InteractionChangeOperation.Enable)
                    return true;
            return false;
        }

        /// <summary>Rechecks the targets, stock and activation conflicts after the contact delay.</summary>
        /// <param name="trigger">Loading item used to capture a supply anchor, if still available.</param>
        /// <returns>True when the targets still allow the prepared changes.</returns>
        internal bool CanCommit(ObjectItem trigger)
        {
            if (item == null || item.IsConsumed)
                return false;
            // Capture the supply slot before consumption can remove the loading item.
            if (contactSupply && supplyAnchor.Source == null)
                supplyAnchor = ScoopDisplayAnchor.Capture(item, trigger);
            if (contactSupply && supplyAnchor.Source == null)
                return false;
            foreach (Operation operation in operations)
            {
                // Recheck empty dispensers in case a scoop or refill started during the delay.
                ObjectInteraction feature = operation.Feature;
                if (feature == null || operation.RequiresEmptySupply && feature is not ObjectDispenser { CanYieldSupply: true })
                    return false;
                switch (operation.Settings.Operation)
                {
                    case InteractionChangeOperation.Enable when operation.ReloadsSupply
                        ? feature is not ObjectDispenser { CanReloadScoopSupply: true } : feature.enabled:
                    case InteractionChangeOperation.Disable when !feature.enabled:
                        return false;
                    case InteractionChangeOperation.Add:
                    case InteractionChangeOperation.Enable:
                        if (HasEnabled(operation.Settings.Kind, feature))
                            return false;
                        break;
                }
            }
            return true;
        }

        /// <summary>Clears pending activation claims for the next Play Mode session.</summary>
        internal static void ResetClaims()
        {
            claimed.Clear();
        }

        /// <summary>Checks for duplicate components and the dependencies required to add an interaction.</summary>
        /// <param name="kind">Interaction type to create.</param>
        /// <param name="warning">Receives a missing component or duplicate interaction warning.</param>
        /// <returns>True when the interaction can be added to this item.</returns>
        private bool CanCreate(InteractionRuntimeKind kind, out string warning)
        {
            warning = "This object already has that interaction. Edit it instead of adding another.";
            if (kind is not (InteractionRuntimeKind.Hover or InteractionRuntimeKind.Dialogue or InteractionRuntimeKind.Unlock
                or InteractionRuntimeKind.Dispenser or InteractionRuntimeKind.Container))
                foreach (ObjectInteraction feature in item.GetComponents<ObjectInteraction>())
                    if (InteractionRuntimeCatalog.KindOf(feature) == kind)
                        return false;
            warning = "Grab requires an existing Rigidbody and valid owned colliders.";
            if (kind == InteractionRuntimeKind.Grab && !ObjectGrab.ValidateBody(item.gameObject, out warning))
                return false;
            warning = "Assembly Product requires an existing Rigidbody.";
            if (kind == InteractionRuntimeKind.AssemblyProduct && item.GetComponent<Rigidbody>() == null)
                return false;
            warning = "Spray Sauce requires Elastic Deformation on the affected object.";
            if (kind == InteractionRuntimeKind.SpraySauce && item.GetComponent<ObjectElasticDeformation>() == null)
                return false;
            warning = "Drop and Throw require Grab on the affected object.";
            if ((kind is InteractionRuntimeKind.Drop or InteractionRuntimeKind.Throw) && item.GetComponent<ObjectGrab>() == null)
                return false;
            warning = string.Empty;
            return true;
        }

        /// <summary>Saves current settings, loads the proposed fields and checks them before activation.</summary>
        /// <param name="warning">Receives the first invalid group or interaction setting.</param>
        /// <returns>True when every operation and remaining dependency is valid.</returns>
        private bool StageValues(out string warning)
        {
            snapshots.Clear();
            removed.Clear();
            availability.Clear();
            contactSupply = false;
            warning = "An interaction changed or disappeared before the contact completed.";
            // Save each interaction once, then prepare its final settings and enable state in list order.
            foreach (Operation operation in operations)
            {
                if (operation.Feature == null)
                    return false;
                if (!snapshots.ContainsKey(operation.Feature))
                    snapshots.Add(operation.Feature, new InteractionRuntimeSnapshot(operation.Feature));
                InteractionChangeSettings settings = operation.Settings;
                if (settings.Operation == InteractionChangeOperation.Remove)
                {
                    removed.Add(operation.Feature);
                    continue;
                }
                if (settings.Operation is InteractionChangeOperation.Enable or InteractionChangeOperation.Disable)
                {
                    availability[operation.Feature] = settings.Operation == InteractionChangeOperation.Enable;
                    continue;
                }
                if (settings.Operation == InteractionChangeOperation.Add)
                {
                    availability[operation.Feature] = true;
                    removed.Remove(operation.Feature);
                    operation.Feature.SetRuntimeName(settings.Name);
                    InteractionRuntimeCatalog.BindActions(operation.Feature, settings.Action, settings.AdvanceAction);
                }
                if (!InteractionRuntimeCatalog.Import(operation.Feature, settings.Groups, out warning))
                    return false;
            }
            // Check the final settings on interactions that will remain in use.
            foreach (ObjectInteraction feature in snapshots.Keys)
            {
                if (!removed.Contains(feature) && feature is ObjectDispenser { Settings: { ScoopOnly: true, ScoopDisplay: { Placement: ScoopMagnetMode.ContactMagnet } } }
                    && (!availability.TryGetValue(feature, out bool available) || available))
                    contactSupply = true;
                if (!removed.Contains(feature) && (!availability.TryGetValue(feature, out bool enable) || enable)
                    && !InteractionRuntimeCatalog.Validate(feature, out warning))
                    return false;
            }
            warning = string.Empty;
            return true;
        }

        #endregion

        #region Commit And Reversal

        /// <summary>Reserves any supply slot and queues the batch for the modifier to apply.</summary>
        /// <param name="trigger">Loading item used to find the supply slot.</param>
        internal void Commit(ObjectItem trigger)
        {
            if (!cancelled && !applied && CanCommit(trigger))
            {
                supplyAnchor.Source?.SupplyOccupancy(this, supplyAnchor.Index, true);
                InteractionRuntimeState.Enqueue(this);
            }
        }

        /// <summary>Rechecks and applies the queued changes after the modifier finishes its rule update.</summary>
        internal void Apply()
        {
            claimed.Remove(this);
            if (cancelled || applied)
                return;
            if (!CanCommit(null))
            {
                Cancel();
                return;
            }
            try
            {
                // Save the original component state for Play Mode recovery before writing.
                foreach (Operation operation in operations)
                    if (!operation.Added)
                        InteractionRuntimeState.Remember(operation.Feature);
                if (!StageValues(out string warning))
                {
                    Restore(false);
                    Debug.LogWarning("Contact interaction edit failed. " + warning, item);
                    Cancel();
                    return;
                }
                applied = true;
                // Disable the old empty display before enabling or reloading new stock.
                ObjectDispenser reload = null;
                foreach (Operation operation in operations)
                    if (operation.ReloadsSupply)
                        reload = (ObjectDispenser)operation.Feature;
                    else if (operation.RequiresEmptySupply)
                        operation.Feature.enabled = false;
                foreach (ObjectInteraction feature in snapshots.Keys)
                {
                    if (feature is ObjectDispenser dispenser)
                        dispenser.SetScoopAnchor(supplyAnchor);
                    if (created.Contains(feature))
                        InteractionRuntimeState.Include(feature);
                    InteractionRuntimeState.SetRemoved(feature, removed.Contains(feature));
                    if (removed.Contains(feature))
                        feature.enabled = false;
                    else if (availability.TryGetValue(feature, out bool enable) && feature.enabled != enable)
                        feature.enabled = enable;
                    else if (feature == reload)
                        reload.ReloadScoopSupply();
                    else
                        InteractionRuntimeCatalog.Refresh(feature);
                }
                InteractionRuntimeRefresh.RebindRoot(item.gameObject);
            }
            catch (Exception exception) when (exception is ArgumentException or InvalidCastException or OverflowException)
            {
                Restore(applied);
                applied = false;
                Debug.LogWarning("Contact interaction edit failed. " + exception.Message, item);
                Cancel();
            }
            finally
            {
                supplyAnchor.Source?.SupplyOccupancy(this, supplyAnchor.Index, false);
            }
        }

        /// <summary>Reverses applied edits or drops the batch if it has yet to run.</summary>
        internal void Cancel()
        {
            if (cancelled)
                return;
            cancelled = true;
            supplyAnchor.Source?.SupplyOccupancy(this, supplyAnchor.Index, false);
            claimed.Remove(this);
            if (applied)
                Restore(true);
            // Remove batch additions and keep the original components that were restored.
            foreach (ObjectInteraction feature in created)
                if (feature != null)
                {
                    feature.enabled = false;
                    using (InteractionRuntimeState.Stage())
                        UnityEngine.Object.DestroyImmediate(feature);
                }
            if (item != null)
                InteractionRuntimeRefresh.RebindRoot(item.gameObject);
        }

        /// <summary>Restores the saved state of each affected interaction.</summary>
        /// <param name="refresh">Whether to restore enable state and refresh runtime links too.</param>
        private void Restore(bool refresh)
        {
            foreach (InteractionRuntimeSnapshot snapshot in snapshots.Values)
                snapshot.Restore(refresh);
        }

        /// <summary>Discards staged components after preparation fails.</summary>
        /// <param name="run">Receives null for the rejected batch.</param>
        /// <returns>False for direct use by preparation checks.</returns>
        private bool Reject(out InteractionChangeRun run)
        {
            Cancel();
            run = null;
            return false;
        }

        #endregion

        #endregion
    }
}
