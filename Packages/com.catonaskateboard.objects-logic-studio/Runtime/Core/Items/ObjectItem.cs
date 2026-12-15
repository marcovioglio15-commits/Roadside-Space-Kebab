using CatOnASkateboard.StudioIdentity;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Groups of interactions that can be paused while an item changes.</summary>
    [Flags]
    public enum InteractionChannels { None = 0, Grab = 1, Release = 2, Hover = 4, Dialogue = 8, Passive = 16, Assembly = 32, Transfer = 64, Spawn = 128, Slice = 256, Animation = 512, Eject = 1024, Continuous = 2048 }

    /// <summary>Keeps an item's interaction locks, delivery receipts and added ingredients.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(ObjectIdentity))]
    [AddComponentMenu("Objects Logic Studio/Object Item")]
    public sealed class ObjectItem : MonoBehaviour
    {
        #region State

        private readonly Dictionary<ObjectFlag, int> consumedFlags = new Dictionary<ObjectFlag, int>();
        private readonly List<ItemConsumptionReceipt> receipts = new List<ItemConsumptionReceipt>();
        private readonly List<ItemConsumptionReceipt> sauceReceipts = new List<ItemConsumptionReceipt>();
        private readonly HashSet<ObjectFlag> appliedSauces = new HashSet<ObjectFlag>();
        private readonly HashSet<ObjectFlag> appliedIngredients = new HashSet<ObjectFlag>();
        private readonly Dictionary<UnityEngine.Object, InteractionChannels> locks = new Dictionary<UnityEngine.Object, InteractionChannels>();
        private InteractionChannels blocked;
        private UnityEngine.Object reservation;
        private ObjectGrab grab;
        private ObjectContactModifier contactModifier;
        private ObjectIdentity identity;
        private Renderer[] appearanceRenderers;
        /// <summary>Spawn number shared by the item's interactions, even while the item is suspended.</summary>
        internal readonly ObjectSpawnLifetime Spawn = new ObjectSpawnLifetime();

        #endregion

        #region Properties

        /// <summary>Renderers used by appearance effects. Rechecked when the item or its children change.</summary>
        internal Renderer[] AppearanceRenderers => appearanceRenderers ??= GetComponentsInChildren<Renderer>(true);

        /// <summary>Flags belonging to this item, cached at activation.</summary>
        public ObjectIdentity Identity => identity != null ? identity : identity = GetComponent<ObjectIdentity>();
        /// <summary>Counts of consumed item flags available for this runtime instance.</summary>
        public IReadOnlyDictionary<ObjectFlag, int> ConsumedFlags => consumedFlags;
        /// <summary>Reports a solid contact or a spray hit to dialogue listeners on this item.</summary>
        internal event Action<Transform, ObjectFlag[], SprayEmission> DialogueContact;
        /// <summary>Changes only when consumption receipts change.</summary>
        public int ConsumptionRevision { get; private set; }
        /// <summary>Whether this item has a receipt for a consumed object.</summary>
        public bool HasConsumption => receipts.Count > 0;
        /// <summary>Version used by dialogue to refresh after a new sauce flag or receipt reset.</summary>
        internal int SauceRevision { get; private set; }
        /// <summary>Whether dialogue has a delivery or direct sauce hit to check.</summary>
        internal bool HasDialogueConsumption => HasConsumption || sauceReceipts.Count > 0;
        /// <summary>Changes each time this item successfully launches itself.</summary>
        internal int EjectionRevision { get; private set; }
        /// <summary>Whether this item was consumed. Stays set if the item is re-enabled.</summary>
        public bool IsConsumed { get; private set; }
        /// <summary>Whether the player currently holds this item.</summary>
        public bool IsCarried => grab != null && grab.IsHeld;
        /// <summary>Version used by contact dialogue to spot a fresh throw or drop.</summary>
        internal uint ReleaseRevision => grab != null ? grab.ReleaseRevision : 0;
        /// <summary>Scaled time of the most recent player Throw or Drop, cleared on pickup.</summary>
        internal double LastPlayerReleaseTime { get; set; } = double.NegativeInfinity;
        /// <summary>Version used by contact dialogue to spot a new pickup.</summary>
        internal uint PickupRevision => grab != null ? grab.PickupRevision : 0;
        /// <summary>Whether a modification has reserved this item for itself.</summary>
        public bool IsReserved => reservation != null;
        /// <summary>Whether the dispenser magnet is holding this supply item in place.</summary>
        internal bool IsFloatingSupply { get; set; }

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Caches related components and registers the item for gravity and spray.</summary>
        private void OnEnable()
        {
            RefreshRuntimeBindings();
            ObjectGravityGenerator.IncludeSpawn(gameObject);
            SpraySurfaceReceiver.Include(gameObject);
        }

        /// <summary>Refreshes the component cache after activation or a change to the item's interactions.</summary>
        internal void RefreshRuntimeBindings()
        {
            appearanceRenderers = null;
            grab = GetComponent<ObjectGrab>();
            contactModifier = GetComponent<ObjectContactModifier>();
            identity = GetComponent<ObjectIdentity>();
        }

        /// <summary>Refreshes the renderer list when a direct child is added or removed.</summary>
        private void OnTransformChildrenChanged()
        {
            appearanceRenderers = null;
            SpraySurfaceReceiver.Include(gameObject);
        }

        /// <summary>Clears locks and receipts before Play in case scene objects were kept loaded.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void ResetSession()
        {
            foreach (ObjectItem item in FindObjectsByType<ObjectItem>(FindObjectsInactive.Include))
            {
                item.locks.Clear();
                item.blocked = InteractionChannels.None;
                item.reservation = null;
                item.ClearConsumption();
                item.EjectionRevision = 0;
                item.LastPlayerReleaseTime = double.NegativeInfinity;
                item.grab = item.GetComponent<ObjectGrab>();
                item.contactModifier = item.GetComponent<ObjectContactModifier>();
            }
        }

        /// <summary>Releases the magnet and interaction locks when the item is disabled.</summary>
        private void OnDisable()
        {
            ContactMagnetRun.Release(this);
            Spawn.Disable(gameObject);
            // Keep receipts through suspension. A pool can clear them when it reuses the item.
            locks.Clear();
            blocked = InteractionChannels.None;
            reservation = null;
        }

        #endregion

        #region Physical Contacts

        /// <summary>Records impacts for both items so brief touches can reach contact rules.</summary>
        /// <param name="collision">Unity collision event with the colliders involved.</param>
        private void OnCollisionEnter(Collision collision)
        {
            // This callback can also report the hit to an item with static child colliders.
            if (!isActiveAndEnabled || IsConsumed)
                return;
            for (int index = 0; index < collision.contactCount; index++)
            {
                ContactPoint contact = collision.GetContact(index);
                if (contact.thisCollider.GetComponentInParent<ObjectItem>() != this)
                    continue;
                ObjectItem other = contact.otherCollider.GetComponentInParent<ObjectItem>();
                if (other != null && (other == this || !other.isActiveAndEnabled || other.IsConsumed))
                    continue;
                // A flag may belong to a collider that has no Object Item.
                DialogueContact?.Invoke(contact.otherCollider.transform, null, null);
                if (other == null)
                    continue;
                other.DialogueContact?.Invoke(contact.thisCollider.transform, null, null);
                contactModifier?.RecordImpact(other, contact.thisCollider, contact.otherCollider);
                other.contactModifier?.RecordImpact(this, contact.otherCollider, contact.thisCollider);
            }
        }

        #endregion

        #region Ownership

        /// <summary>Checks whether the item owns a renderer directly or through an assembled ingredient.</summary>
        /// <param name="branch">Renderer or mesh branch being modified.</param>
        /// <returns>True when this item owns the branch directly or through an attached ingredient.</returns>
        internal bool Owns(Transform branch)
        {
            // Include inactive children during staging. Skip branches owned by effects.
            if (branch.GetComponentInParent<InteractionVfxInstance>(true) != null)
                return false;
            ObjectItem nearest = branch.GetComponentInParent<ObjectItem>(true);
            if (nearest == this)
                return true;
            ObjectAssemblyPart part = branch.GetComponentInParent<ObjectAssemblyPart>(true);
            return part != null && part.Product != null && part.Product.Item == this;
        }

        /// <summary>Checks whether any requested interaction group is blocked.</summary>
        /// <param name="channels">Interaction families being attempted.</param>
        /// <returns>True for consumed items or any blocked family.</returns>
        public bool IsBlocked(InteractionChannels channels)
        {
            return IsConsumed || (blocked & channels) != 0;
        }

        /// <summary>Checks other locks while letting a contact rule ignore the lock it holds itself.</summary>
        /// <param name="owner">Rule to skip in the lock check.</param>
        /// <param name="channels">Requested interaction families.</param>
        /// <returns>True when another operation blocks this request.</returns>
        internal bool IsBlockedByOthers(UnityEngine.Object owner, InteractionChannels channels)
        {
            if (IsConsumed)
                return true;
            foreach (KeyValuePair<UnityEngine.Object, InteractionChannels> restriction in locks)
                if (restriction.Key != owner && (restriction.Value & channels) != 0)
                    return true;
            return false;
        }

        /// <summary>Reserves the item so two modifications cannot change or consume it at once.</summary>
        /// <param name="owner">Modification requesting the item.</param>
        /// <param name="channels">Additional interactions suspended until release.</param>
        /// <returns>True when this owner acquired or already holds the item.</returns>
        internal bool Acquire(UnityEngine.Object owner, InteractionChannels channels)
        {
            if (IsConsumed || !isActiveAndEnabled || reservation != null && reservation != owner)
                return false;
            reservation = owner;
            Restrict(owner, channels);
            return true;
        }

        /// <summary>Clears the caller's reservation and lock. Other operations keep their locks.</summary>
        /// <param name="owner">Modification finishing or being canceled.</param>
        internal void Release(UnityEngine.Object owner)
        {
            if (reservation == owner)
                reservation = null;
            if (!locks.Remove(owner))
                return;
            RefreshRestrictions();
        }

        /// <summary>Blocks selected interactions while still letting other rules reserve the item.</summary>
        /// <param name="owner">Contact rule that holds the lock.</param>
        /// <param name="channels">Interaction groups to block.</param>
        internal void Restrict(UnityEngine.Object owner, InteractionChannels channels)
        {
            // End the carry if the new lock blocks grabbing this item.
            locks[owner] = channels;
            RefreshRestrictions();
            if ((channels & InteractionChannels.Grab) != 0 && grab != null)
                grab.Cancel();
        }

        /// <summary>Rebuilds the combined lock flags when a rule adds or removes a restriction.</summary>
        private void RefreshRestrictions()
        {
            blocked = InteractionChannels.None;
            foreach (InteractionChannels restriction in locks.Values)
                blocked |= restriction;
        }

        /// <summary>Checks whether a paused modification can still use the item.</summary>
        /// <param name="owner">Modification that reserved the item.</param>
        /// <returns>True if the owner still holds the active, unconsumed item.</returns>
        internal bool IsOwnedBy(UnityEngine.Object owner)
        {
            return reservation == owner && isActiveAndEnabled && !IsConsumed;
        }

        #endregion

        #region Spawn Lifetime

        /// <summary>Sets the shared spawn number before dialogue and orders pick their settings.</summary>
        /// <param name="source">Prefab this item was cloned from.</param>
        /// <param name="occurrence">Reserved spawn number, or zero to assign one here.</param>
        internal void PrepareSpawn(GameObject source, int occurrence)
        {
            Spawn.Prepare(gameObject, source, occurrence);
        }

        #endregion

        #region Consumption

        /// <summary>Records an item's units, flags and sauces before removing it from play.</summary>
        /// <param name="victim">Reserved item being consumed.</param>
        /// <param name="owner">Modification holding both participants.</param>
        /// <param name="flags">Item flags captured on success, or an empty array on failure.</param>
        /// <returns>True if the receipt was recorded and the victim disabled.</returns>
        internal bool Consume(ObjectItem victim, UnityEngine.Object owner, out ObjectFlag[] flags)
        {
            // Both items must still belong to the same modification.
            flags = Array.Empty<ObjectFlag>();
            if (victim == null || victim == this || IsConsumed || victim.IsConsumed
                || reservation != owner || victim.reservation != owner)
                return false;

            int units = victim.TryGetComponent(out ObjectGrab grab) ? grab.Units : 1;
            if (units <= 0 || victim.Identity == null)
            {
                Debug.LogWarning("Consumption requires positive units that fit the remaining flag counter.", victim);
                return false;
            }
            // Check every counter before writing any of them so a failed delivery adds no units.
            foreach (ObjectFlag flag in victim.Identity.ActiveFlags)
                if (consumedFlags.TryGetValue(flag, out int count) && units > int.MaxValue - count)
                {
                    Debug.LogWarning("Consumption would exceed a flag counter's capacity.", victim);
                    return false;
                }
            foreach (ObjectFlag flag in victim.Identity.ActiveFlags)
            {
                consumedFlags.TryGetValue(flag, out int count);
                consumedFlags[flag] = count + units;
            }
            flags = new List<ObjectFlag>(victim.Identity.ActiveFlags).ToArray();
            // Save sauce flags with the delivery so dialogue can check them after the item is gone.
            ObjectFlag[] sauces = null;
            if (victim.appliedSauces.Count > 0)
            {
                sauces = new ObjectFlag[victim.appliedSauces.Count];
                victim.appliedSauces.CopyTo(sauces);
            }
            receipts.Add(new ItemConsumptionReceipt(flags, units, sauces));
            ConsumptionRevision++;
            victim.ConsumeSelf();
            return true;
        }

        /// <summary>Marks this item as consumed and disables it after the interaction is done with it.</summary>
        internal void ConsumeSelf()
        {
            // Detach effects that need to finish after the item disappears.
            if (IsConsumed)
                return;
            foreach (InteractionVfxInstance effect in GetComponentsInChildren<InteractionVfxInstance>(true))
                effect.ReleaseOwner();
            IsConsumed = true;
            gameObject.SetActive(false);
        }

        /// <summary>Reads the total number of consumed units with one flag.</summary>
        /// <param name="flag">Exact project flag recorded at consumption time.</param>
        /// <returns>Consumed units for that flag, or zero if it was never recorded.</returns>
        public int CountConsumed(ObjectFlag flag)
        {
            return flag != null && consumedFlags.TryGetValue(flag, out int count) ? count : 0;
        }

        /// <summary>Counts receipts matching any accepted flag without counting a multi-flag victim twice.</summary>
        /// <param name="flags">Alternative flags accepted by a dialogue condition.</param>
        /// <returns>Total consumed units matching at least one selected flag.</returns>
        public long CountConsumed(ObjectFlag[] flags)
        {
            return flags != null ? CountReceipts(receipts, flags, null, false) : 0;
        }

        /// <summary>Counts physical deliveries and first sauce applications for a dialogue flag or group.</summary>
        /// <param name="flags">Explicit alternatives, or null when matching a group.</param>
        /// <param name="group">Group name, or null when matching explicit flags.</param>
        /// <returns>Matching units, counted once per receipt.</returns>
        internal long CountDialogueConsumption(ObjectFlag[] flags, string group = null)
        {
            return CountReceipts(receipts, flags, group, true) + CountReceipts(sauceReceipts, flags, group, false);
        }

        /// <summary>Adds the units from each receipt that matches the dialogue filter.</summary>
        /// <param name="source">Physical deliveries or direct sauce applications.</param>
        /// <param name="flags">Explicit alternatives, when requested.</param>
        /// <param name="group">Group name, when requested.</param>
        /// <param name="includeSauces">Whether sauces on delivered items qualify.</param>
        /// <returns>Total matching units.</returns>
        private static long CountReceipts(List<ItemConsumptionReceipt> source, ObjectFlag[] flags, string group, bool includeSauces)
        {
            long count = 0;
            foreach (ItemConsumptionReceipt receipt in source)
                if (receipt.Matches(flags, group, includeSauces))
                    count += receipt.Units;
            return count;
        }

        /// <summary>Clears receipts and consumed status before explicitly reusing an inactive pooled item.</summary>
        public void ResetConsumption()
        {
            // Let the active modification finish before clearing its receipts.
            if (reservation != null)
            {
                Debug.LogWarning("Finish the active modification before resetting consumption.", this);
                return;
            }
            ClearConsumption();
        }

        /// <summary>Clears delivery and sauce receipts, added ingredients and consumed state.</summary>
        private void ClearConsumption()
        {
            consumedFlags.Clear();
            receipts.Clear();
            sauceReceipts.Clear();
            appliedSauces.Clear();
            appliedIngredients.Clear();
            IsConsumed = false;
            ConsumptionRevision++;
            SauceRevision++;
        }

        #endregion

        #region Recipe Applications

        /// <summary>Records sprayed identity flags once per receiver and retains them for later delivery.</summary>
        /// <param name="flags">Sauce flags carried by the drop.</param>
        /// <param name="emission">Spray that launched this drop.</param>
        internal void ApplySauce(ObjectFlag[] flags, SprayEmission emission)
        {
            // Dialogue can use the impact even when the sauce is already in the receipts.
            DialogueContact?.Invoke(null, flags, emission);
            // Count a sauce flag only on its first hit. Later drops can still refresh the mark.
            List<ObjectFlag> added = null;
            foreach (ObjectFlag flag in flags)
                if (flag != null && appliedSauces.Add(flag))
                {
                    appliedIngredients.Add(flag);
                    (added ??= new List<ObjectFlag>()).Add(flag);
                }
            if (added == null)
                return;
            sauceReceipts.Add(new ItemConsumptionReceipt(added.ToArray(), 1));
            SauceRevision++;
        }

        /// <summary>Saves ingredient flags added by cooking or a transfer for the final recipe check.</summary>
        /// <param name="flags">Ingredient flags copied from the source item.</param>
        internal void ApplyIngredient(ObjectFlag[] flags)
        {
            foreach (ObjectFlag flag in flags)
                if (flag != null)
                    appliedIngredients.Add(flag);
        }

        /// <summary>Reads the recipe flags before the delivery removes the item from play.</summary>
        /// <returns>Unique ingredient flags, or null for an unfinished assembly or a plain item with no added ingredients.</returns>
        internal ObjectFlag[] CaptureRecipeFlags()
        {
            bool assembled = TryGetComponent(out ObjectAssemblyProduct product);
            if (assembled && !product.IsComplete || !assembled && appliedIngredients.Count == 0)
                return null;
            HashSet<ObjectFlag> flags = new HashSet<ObjectFlag>();
            CollectRecipeFlags(flags);
            ObjectFlag[] result = new ObjectFlag[flags.Count];
            flags.CopyTo(result);
            return result;
        }

        /// <summary>Adds applied ingredients and the ingredients of any completed assembly.</summary>
        /// <param name="destination">Set that collects the unique recipe flags.</param>
        internal void CollectRecipeFlags(HashSet<ObjectFlag> destination)
        {
            destination.UnionWith(appliedIngredients);
            if (TryGetComponent(out ObjectAssemblyProduct product) && product.IsComplete)
                product.CollectIngredientFlags(destination);
        }

        #endregion

        #region Self-Ejection

        /// <summary>Lets dialogue detect that this item successfully launched itself.</summary>
        internal void RecordEjection()
        {
            EjectionRevision++;
        }

        #endregion

        #endregion
    }
}
