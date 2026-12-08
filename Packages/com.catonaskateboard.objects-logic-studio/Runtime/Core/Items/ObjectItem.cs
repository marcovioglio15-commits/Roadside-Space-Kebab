using CatOnASkateboard.StudioIdentity;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Interaction families that a running modification can temporarily suspend.</summary>
    [Flags]
    public enum InteractionChannels { None = 0, Grab = 1, Release = 2, Hover = 4, Dialogue = 8, Passive = 16, Assembly = 32, Transfer = 64, Spawn = 128, Slice = 256, Animation = 512, Eject = 1024, Continuous = 2048 }

    /// <summary>Owns runtime consumption receipts and independent temporary locks for one object.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(ObjectIdentity))]
    [AddComponentMenu("Objects Logic Studio/Object Item")]
    public sealed class ObjectItem : MonoBehaviour
    {
        #region State

        private readonly Dictionary<ObjectFlag, int> consumedFlags = new Dictionary<ObjectFlag, int>();
        private readonly List<(ObjectFlag[] Flags, int Units)> receipts = new List<(ObjectFlag[], int)>();
        private readonly HashSet<ObjectFlag> appliedIngredients = new HashSet<ObjectFlag>();
        private readonly Dictionary<UnityEngine.Object, InteractionChannels> locks = new Dictionary<UnityEngine.Object, InteractionChannels>();
        private InteractionChannels blocked;
        private UnityEngine.Object reservation;
        private ObjectGrab grab;
        private ObjectContactModifier contactModifier;
        private ObjectIdentity identity;
        private Renderer[] appearanceRenderers;
        /// <summary>Shared prefab occurrence retained through technical suspension.</summary>
        internal readonly ObjectSpawnLifetime Spawn = new ObjectSpawnLifetime();

        #endregion

        #region Properties

        /// <summary>Renderer discovery cached until activation or a direct hierarchy change.</summary>
        internal Renderer[] AppearanceRenderers => appearanceRenderers ??= GetComponentsInChildren<Renderer>(true);

        /// <summary>Flags belonging to this item, cached at activation.</summary>
        public ObjectIdentity Identity => identity != null ? identity : identity = GetComponent<ObjectIdentity>();
        /// <summary>Counts of consumed item flags retained for this runtime instance.</summary>
        public IReadOnlyDictionary<ObjectFlag, int> ConsumedFlags => consumedFlags;
        /// <summary>Changes only when consumption receipts change.</summary>
        public int ConsumptionRevision { get; private set; }
        /// <summary>Whether this item has actually consumed a victim since its last explicit reset.</summary>
        public bool HasConsumption => receipts.Count > 0;
        /// <summary>Whether this item has already been consumed, including after accidental reactivation.</summary>
        public bool IsConsumed { get; private set; }
        /// <summary>Whether this item's cached grab component currently owns the player's carry slot.</summary>
        public bool IsCarried => grab != null && grab.IsHeld;
        /// <summary>Deliberate player releases, retained across disable/enable to distinguish fresh offerings.</summary>
        internal uint ReleaseRevision => grab != null ? grab.ReleaseRevision : 0;
        /// <summary>Scaled time of the most recent player Throw or Drop, cleared on pickup.</summary>
        internal double LastPlayerReleaseTime { get; set; } = double.NegativeInfinity;
        /// <summary>Successful player pickups used to rearm contact dialogue independently of consumption.</summary>
        internal uint PickupRevision => grab != null ? grab.PickupRevision : 0;
        /// <summary>Whether a modification currently owns this item's appearance or consumption state.</summary>
        public bool IsReserved => reservation != null;
        /// <summary>Whether a dispenser magnet currently owns the item's physical motion.</summary>
        internal bool IsFloatingSupply { get; set; }

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Refreshes the optional carry dependency when this item becomes active.</summary>
        private void OnEnable()
        {
            // All new features share this root; no component search is needed during lock checks.
            RefreshRuntimeBindings();
            ObjectGravityGenerator.IncludeSpawn(gameObject);
            SpraySurfaceReceiver.Include(gameObject);
        }

        /// <summary>Refreshes optional dependencies after an explicit runtime card change.</summary>
        internal void RefreshRuntimeBindings()
        {
            appearanceRenderers = null;
            grab = GetComponent<ObjectGrab>();
            contactModifier = GetComponent<ObjectContactModifier>();
            identity = GetComponent<ObjectIdentity>();
        }

        /// <summary>Invalidates appearance discovery when assembly changes this item's direct branches.</summary>
        private void OnTransformChildrenChanged()
        {
            appearanceRenderers = null;
            SpraySurfaceReceiver.Include(gameObject);
        }

        /// <summary>Clears transient ownership and receipts before a Play session that retains scene instances.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void ResetSession()
        {
            // Ordinary disable/enable retains receipts; only a new Play session resets all runtime state.
            foreach (ObjectItem item in FindObjectsByType<ObjectItem>(FindObjectsInactive.Include))
            {
                item.locks.Clear();
                item.blocked = InteractionChannels.None;
                item.reservation = null;
                item.consumedFlags.Clear();
                item.receipts.Clear();
                item.appliedIngredients.Clear();
                item.ConsumptionRevision++;
                item.IsConsumed = false;
                item.LastPlayerReleaseTime = double.NegativeInfinity;
                item.grab = item.GetComponent<ObjectGrab>();
                item.contactModifier = item.GetComponent<ObjectContactModifier>();
            }
        }

        /// <summary>Releases transient ownership when an item leaves the active scene.</summary>
        private void OnDisable()
        {
            ContactMagnetRun.Release(this);
            Spawn.Disable(gameObject);
            // Receipts survive disable/enable; resetting a pooled item is an explicit operation.
            locks.Clear();
            blocked = InteractionChannels.None;
            reservation = null;
        }

        #endregion

        #region Physical Contacts

        /// <summary>Forwards short impacts to both participants before the next passive contact query.</summary>
        /// <param name="collision">Current physics callback; only its item and collider references are forwarded.</param>
        private void OnCollisionEnter(Collision collision)
        {
            // Either body's callback can reach a static counterpart with colliders below its item root.
            if (!isActiveAndEnabled || IsConsumed)
                return;
            for (int index = 0; index < collision.contactCount; index++)
            {
                ContactPoint contact = collision.GetContact(index);
                if (contact.thisCollider.GetComponentInParent<ObjectItem>() != this
                    || contact.otherCollider.GetComponentInParent<ObjectItem>() is not ObjectItem other || other == this
                    || !other.isActiveAndEnabled || other.IsConsumed)
                    continue;
                contactModifier?.RecordImpact(other, contact.thisCollider, contact.otherCollider);
                other.contactModifier?.RecordImpact(this, contact.otherCollider, contact.thisCollider);
            }
        }

        #endregion

        #region Ownership

        /// <summary>Checks visual ownership including ingredients suspended inside this assembled product.</summary>
        /// <param name="branch">Renderer or mesh branch being modified.</param>
        /// <returns>True when this item owns the branch directly or through an attached ingredient.</returns>
        internal bool Owns(Transform branch)
        {
            // Prefab assets and staged products must retain ownership before their hierarchy is activated.
            if (branch.GetComponentInParent<InteractionVfxInstance>(true) != null)
                return false;
            ObjectItem nearest = branch.GetComponentInParent<ObjectItem>(true);
            if (nearest == this)
                return true;
            ObjectAssemblyPart part = branch.GetComponentInParent<ObjectAssemblyPart>(true);
            return part != null && part.Product != null && part.Product.Item == this;
        }

        /// <summary>Checks a temporary block without changing a component's authored enabled state.</summary>
        /// <param name="channels">Interaction families being attempted.</param>
        /// <returns>True for consumed items or any blocked family.</returns>
        public bool IsBlocked(InteractionChannels channels)
        {
            // Flags let independent modifications suspend overlapping families safely.
            return IsConsumed || (blocked & channels) != 0;
        }

        /// <summary>Checks restrictions from other operations while an independent contact retains its own source lock.</summary>
        /// <param name="owner">Rule whose own restriction is excluded.</param>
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

        /// <summary>Reserves this item against overlapping modification transactions.</summary>
        /// <param name="owner">Running modification requesting exclusive visual and consumption ownership.</param>
        /// <param name="channels">Additional interactions suspended until release.</param>
        /// <returns>True when this owner acquired or already holds the item.</returns>
        internal bool Acquire(UnityEngine.Object owner, InteractionChannels channels)
        {
            // Both participants must be reserved before either one receives effects.
            if (IsConsumed || !isActiveAndEnabled || reservation != null && reservation != owner)
                return false;
            reservation = owner;
            Restrict(owner, channels);
            return true;
        }

        /// <summary>Removes only the caller's temporary interaction restrictions.</summary>
        /// <param name="owner">Modification finishing or being cancelled.</param>
        internal void Release(UnityEngine.Object owner)
        {
            // Recompute only at ownership boundaries, never in ordinary frame queries.
            if (reservation == owner)
                reservation = null;
            if (!locks.Remove(owner))
                return;
            RefreshRestrictions();
        }

        /// <summary>Applies shared interaction restrictions without claiming exclusive appearance ownership.</summary>
        /// <param name="owner">Independent contact rule affecting only its counterparts.</param>
        /// <param name="channels">Restrictions retained while this rule has active contacts.</param>
        internal void Restrict(UnityEngine.Object owner, InteractionChannels channels)
        {
            // Read-only sources can serve several contact modifications at once.
            locks[owner] = channels;
            RefreshRestrictions();
            if ((channels & InteractionChannels.Grab) != 0 && grab != null)
                grab.Cancel();
        }

        /// <summary>Combines active restrictions only when an operation acquires or releases ownership.</summary>
        private void RefreshRestrictions()
        {
            blocked = InteractionChannels.None;
            foreach (InteractionChannels restriction in locks.Values)
                blocked |= restriction;
        }

        /// <summary>Checks retained ownership before a paused modification resumes.</summary>
        /// <param name="owner">Modification that originally reserved this participant.</param>
        /// <returns>True when activation changes have not invalidated the reservation.</returns>
        internal bool IsOwnedBy(UnityEngine.Object owner)
        {
            // A disable/enable cycle must not silently reuse a stale visual transaction.
            return reservation == owner && isActiveAndEnabled && !IsConsumed;
        }

        #endregion

        #region Spawn Lifetime

        /// <summary>Reserves the item's shared occurrence before dialogue or order selection.</summary>
        /// <param name="source">Source prefab known by the spawn boundary.</param>
        /// <param name="occurrence">Reserved hierarchy occurrence, or zero for direct activation.</param>
        internal void PrepareSpawn(GameObject source, int occurrence)
        {
            Spawn.Prepare(gameObject, source, occurrence);
        }

        #endregion

        #region Consumption

        /// <summary>Records one reserved victim before deactivating its complete item root.</summary>
        /// <param name="victim">Other participant that disappears.</param>
        /// <param name="owner">Modification holding both participants.</param>
        /// <param name="flags">Receives this victim's flags at consumption time, or an empty array on failure.</param>
        /// <returns>True only for the first successful consumption of this victim.</returns>
        internal bool Consume(ObjectItem victim, UnityEngine.Object owner, out ObjectFlag[] flags)
        {
            // Mark before callbacks can re-enter another interaction; the survivor keeps the receipt.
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
            // Validate every counter before committing any receipt for this multi-flag item.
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
            receipts.Add((flags, units));
            ConsumptionRevision++;
            victim.ConsumeSelf();
            return true;
        }

        /// <summary>Consumes this item after an interaction has committed its outputs and lifecycle events.</summary>
        internal void ConsumeSelf()
        {
            // Finite effects are detached before deactivation can stop their playback.
            if (IsConsumed)
                return;
            foreach (InteractionVfxInstance effect in GetComponentsInChildren<InteractionVfxInstance>(true))
                effect.ReleaseOwner();
            IsConsumed = true;
            gameObject.SetActive(false);
        }

        /// <summary>Reads receipts without exposing a mutable inventory to dialogue conditions.</summary>
        /// <param name="flag">Exact project flag recorded at consumption time.</param>
        /// <returns>The number of consumed items bearing that flag.</returns>
        public int CountConsumed(ObjectFlag flag)
        {
            // A missing flag is an unmet condition, never an implicit wildcard.
            return flag != null && consumedFlags.TryGetValue(flag, out int count) ? count : 0;
        }

        /// <summary>Counts receipts matching any accepted flag without counting a multi-flag victim twice.</summary>
        /// <param name="flags">Alternative flags accepted by a dialogue condition.</param>
        /// <returns>Total consumed units matching at least one selected flag.</returns>
        public long CountConsumed(ObjectFlag[] flags)
        {
            // Snapshots retain the victim's membership at consumption, even if later changes remove those flags.
            long count = 0;
            if (flags == null)
                return count;
            foreach ((ObjectFlag[] Flags, int Units) receipt in receipts)
                foreach (ObjectFlag flag in flags)
                    if (Array.IndexOf(receipt.Flags, flag) >= 0)
                    {
                        count += receipt.Units;
                        break;
                    }
            return count;
        }

        /// <summary>Clears receipts and consumed status before explicitly reusing an inactive pooled item.</summary>
        public void ResetConsumption()
        {
            // Active transactions must finish before their ownership history can be reset.
            if (reservation != null)
            {
                Debug.LogWarning("Finish the active modification before resetting consumption.", this);
                return;
            }
            consumedFlags.Clear();
            receipts.Clear();
            appliedIngredients.Clear();
            IsConsumed = false;
            ConsumptionRevision++;
        }

        #endregion

        #region Recipe Applications

        /// <summary>Retains ingredient provenance through spraying, cooking and container transfers.</summary>
        /// <param name="flags">Ingredient identities captured from the source before its transfer or consumption.</param>
        internal void ApplyIngredient(ObjectFlag[] flags)
        {
            // Repeated applications and nested transfers retain each ingredient flag once.
            foreach (ObjectFlag flag in flags)
                if (flag != null)
                    appliedIngredients.Add(flag);
        }

        /// <summary>Combines inserted ingredients and applied sauces before consumption disables the item.</summary>
        /// <returns>Unique recipe flags, or null when an assembly is unfinished or no recipe provenance exists.</returns>
        internal ObjectFlag[] CaptureRecipeFlags()
        {
            // Unfinished assemblies retain their existing rejection behavior.
            bool assembled = TryGetComponent(out ObjectAssemblyProduct product);
            if (assembled && !product.IsComplete || !assembled && appliedIngredients.Count == 0)
                return null;
            HashSet<ObjectFlag> flags = new HashSet<ObjectFlag>();
            CollectRecipeFlags(flags);
            ObjectFlag[] result = new ObjectFlag[flags.Count];
            flags.CopyTo(result);
            return result;
        }

        /// <summary>Collects ingredient provenance retained by completed recipes and intermediate items.</summary>
        /// <param name="destination">Set receiving ingredients and sauces, including every retained nested base.</param>
        internal void CollectRecipeFlags(HashSet<ObjectFlag> destination)
        {
            // Ingredient snapshots include nested bases; targeting identity remains separate.
            destination.UnionWith(appliedIngredients);
            if (TryGetComponent(out ObjectAssemblyProduct product) && product.IsComplete)
                product.CollectIngredientFlags(destination);
        }

        #endregion

        #endregion
    }
}
