using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Assigns contact magnets and releases items when their rules or spawns end.</summary>
    internal sealed class ContactMagnetRun
    {
        #region State

        private static readonly Dictionary<ObjectItem, ContactMagnetRun> owners = new Dictionary<ObjectItem, ContactMagnetRun>();
        private readonly List<ContactMagnetLease> held = new List<ContactMagnetLease>();
        private readonly Dictionary<object, int> supplies = new Dictionary<object, int>();
        private readonly Dictionary<ObjectItem, ContactModificationRun> rejected = new Dictionary<ObjectItem, ContactModificationRun>();
        private readonly List<ObjectItem> separated = new List<ObjectItem>();
        private readonly ContactMagnetPlacement placement = new ContactMagnetPlacement();
        private ObjectContactModifier owner;
        private ContactMagnetSettings settings;

        #endregion
        #region Methods
        #region Lifecycle

        /// <summary>Releases old magnet holds when a new Play Mode session starts.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            // Restore items Unity kept when Editor reloads are disabled.
            foreach (ContactMagnetRun run in new HashSet<ContactMagnetRun>(owners.Values))
                run.Clear();
            owners.Clear();
        }

        /// <summary>Releases previous items and loads the modifier's checked magnet settings.</summary>
        /// <param name="component">Modifier that owns the magnets.</param>
        /// <param name="configuration">Docking settings to use.</param>
        internal void Configure(ObjectContactModifier component, ContactMagnetSettings configuration)
        {
            Clear();
            owner = component;
            settings = configuration;
        }

        /// <summary>Moves held items and releases any whose spawn or hierarchy changed.</summary>
        /// <param name="delta">Game time since the previous update.</param>
        internal void Tick(float delta)
        {
            // Notify the rule before releasing a dead slot. The callback may already release it.
            for (int index = held.Count - 1; index >= 0; index--)
                if (!held[index].Alive)
                {
                    ContactMagnetLease lease = held[index];
                    owner.ReleaseMagnetContact(lease.Item);
                    int remaining = held.IndexOf(lease);
                    if (remaining >= 0)
                        ReleaseAt(remaining);
                }
                else
                    held[index].Tick(delta);
        }

        /// <summary>Releases all magnet holds and clears remembered rejections.</summary>
        internal void Clear()
        {
            // Walk backwards as Release removes entries from the list.
            for (int index = held.Count - 1; index >= 0; index--)
                ReleaseAt(index);
            rejected.Clear();
        }

        /// <summary>Ends an item's magnet hold so Grab or despawn can take over.</summary>
        /// <param name="item">Item being picked up or leaving its active lifetime.</param>
        internal static void Release(ObjectItem item)
        {
            if (item == null || !owners.TryGetValue(item, out ContactMagnetRun run))
                return;
            // Cancel the contact rule before restoring magnet physics.
            if (run.owner != null)
                run.owner.ReleaseMagnetContact(item);
            for (int index = run.held.Count - 1; index >= 0; index--)
                if (run.held[index].Item == item)
                    run.ReleaseAt(index);
        }

        /// <summary>Releases the hold owned by one specific modification.</summary>
        /// <param name="item">Participant released by the rule.</param>
        /// <param name="rule">Modification that owns this hold.</param>
        internal void ReleaseOwned(ObjectItem item, ContactModificationRun rule)
        {
            for (int index = held.Count - 1; index >= 0; index--)
                if (held[index].Item == item && held[index].Rule == rule)
                    ReleaseAt(index);
        }

        /// <summary>Unregisters one hold and restores the held item's physics.</summary>
        /// <param name="index">Index of the hold in the active list.</param>
        private void ReleaseAt(int index)
        {
            // Forget the lookup first so another release cannot restore the item twice.
            ContactMagnetLease lease = held[index];
            owners.Remove(lease.Item);
            lease.Release();
            held.RemoveAt(index);
        }

        #endregion
        #region Contact

        /// <summary>Keeps docked items in the rule's contact set even if they moved off the original collider.</summary>
        /// <param name="contacts">Items found touching during this contact check.</param>
        /// <param name="rule">Rule whose holds should count as contact.</param>
        internal void Collect(HashSet<ObjectItem> contacts, ContactModificationRun rule)
        {
            if (settings is not { Enabled: true })
                return;
            // Clear refused items once they separate so a later touch can try again.
            separated.Clear();
            foreach (KeyValuePair<ObjectItem, ContactModificationRun> entry in rejected)
                if (entry.Value == rule && (entry.Key == null || !contacts.Contains(entry.Key)))
                    separated.Add(entry.Key);
            foreach (ObjectItem item in separated)
                rejected.Remove(item);
            // A docked item still counts for its own rule after the magnet moves it.
            foreach (ContactMagnetLease lease in held)
                if (lease.Alive && lease.Rule == rule)
                    contacts.Add(lease.Item);
        }

        /// <summary>Checks whether preparation can start after magnet movement.</summary>
        /// <param name="item">Reserved contact participant.</param>
        /// <returns>True when docking is disabled or this participant reached its slot.</returns>
        internal bool Ready(ObjectItem item)
        {
            return settings is not { Enabled: true }
                || owners.TryGetValue(item, out ContactMagnetRun run) && run == this && Find(item).Ready;
        }

        /// <summary>Lets a contact proceed when docking is off or the item can claim a slot.</summary>
        /// <param name="item">Contact participant to dock.</param>
        /// <param name="rule">Modification that would hold the item.</param>
        /// <returns>True when docking is disabled or the item owns a slot in this interaction.</returns>
        internal bool Accepts(ObjectItem item, ContactModificationRun rule)
        {
            return settings is not { Enabled: true } || Capture(item, rule);
        }

        /// <summary>Claims a free compatible magnet or tries to share one when allowed.</summary>
        /// <param name="item">Physically contacting item already accepted by a rule.</param>
        /// <param name="rule">Modification retaining this slot.</param>
        /// <returns>True when the item owns a slot here.</returns>
        private bool Capture(ObjectItem item, ContactModificationRun rule)
        {
            // Keep an item with its current modifier and rule until release.
            if (owners.TryGetValue(item, out ContactMagnetRun existing))
                return existing == this && Find(item).Rule == rule;
            if (rejected.ContainsKey(item))
                return false;
            if (item.IsCarried || item.IsReserved || item.IsConsumed || !item.isActiveAndEnabled || item == owner.Item
                || owner.transform.IsChildOf(item.transform))
                return false;
            // Free compatible slots always win, ordered by priority and then world distance.
            int selected = Select(item, false);
            if (selected < 0 && settings.WhenOccupied == ContactMagnetOverflow.ShareNearestCompletion)
                selected = Select(item, true);
            if (selected < 0)
            {
                if (settings.WhenOccupied == ContactMagnetOverflow.Reject && Select(item, true) >= 0)
                    rejected[item] = rule;
                return false;
            }
            // Check clearance around the selected magnet before registering the hold.
            ContactMagnet magnet = settings.Magnets[selected];
            Bounds shape = ContactMagnetPlacement.Capture(item);
            Vector3 target = owner.transform.TransformPoint(magnet.Position);
            if (!placement.TryPlace(shape, target, owner.transform.rotation * Quaternion.Euler(magnet.Rotation),
                item.transform.lossyScale, held, null, out Vector3 placed))
                return false;
            Vector3 offset = owner.transform.InverseTransformVector(placed - target);
            held.Add(new ContactMagnetLease(item, owner.transform, settings, selected, rule, shape, offset, placement, held));
            owners.Add(item, this);
            return true;
        }

        /// <summary>Ranks compatible magnets in either the free or occupied group.</summary>
        /// <param name="item">Incoming compatible item.</param>
        /// <param name="occupied">Whether this pass considers only occupied magnets.</param>
        /// <returns>Selected slot index, or -1 when none qualify.</returns>
        private int Select(ObjectItem item, bool occupied)
        {
            int selected = -1;
            int priority = int.MinValue;
            float completion = float.PositiveInfinity;
            float distance = float.PositiveInfinity;
            // Occupied slots rank by earliest finish, then priority and distance. Free slots skip finish time.
            for (int index = 0; index < settings.Magnets.Length; index++)
            {
                ContactMagnet magnet = settings.Magnets[index];
                if (!magnet.AnyItem && !item.Identity.Matches(magnet.Flags))
                    continue;
                bool taken = false;
                float remaining = float.PositiveInfinity;
                foreach (ContactMagnetLease lease in held)
                    if (lease.Index == index)
                    {
                        taken = true;
                        remaining = Mathf.Min(remaining, lease.Remaining);
                    }
                // A displayed supply blocks the slot and cannot share it with another item.
                bool supplied = false;
                foreach (int supply in supplies.Values)
                    supplied |= supply == index;
                taken |= supplied;
                if (taken != occupied || occupied && supplied)
                    continue;
                float score = (owner.transform.TransformPoint(magnet.Position) - item.transform.position).sqrMagnitude;
                if (selected >= 0 && (occupied && remaining > completion
                    || (!occupied || remaining == completion) && (magnet.Priority < priority || magnet.Priority == priority && score >= distance)))
                    continue;
                selected = index;
                completion = remaining;
                priority = magnet.Priority;
                distance = score;
            }
            return selected;
        }

        /// <summary>Checks whether this rule still holds the item at a magnet.</summary>
        /// <param name="item">Attracting participant.</param>
        /// <param name="rule">Modification asking about its own item.</param>
        /// <returns>True while this rule retains the participant's docking lease.</returns>
        internal bool Owns(ObjectItem item, ContactModificationRun rule)
        {
            return owners.TryGetValue(item, out ContactMagnetRun run) && run == this && Find(item).Rule == rule;
        }

        /// <summary>Resolves the lease already registered for an item.</summary>
        /// <param name="item">Registered participant.</param>
        /// <returns>The item's hold, or null when it has none here.</returns>
        private ContactMagnetLease Find(ObjectItem item)
        {
            foreach (ContactMagnetLease lease in held)
                if (lease.Item == item)
                    return lease;
            return null;
        }

        /// <summary>Finds the magnet pose for stock loaded by a contact item.</summary>
        /// <param name="item">Item being replaced by portions.</param>
        /// <param name="frame">Transform used for the dispenser's local coordinates.</param>
        /// <param name="requireLease">True to use only an existing hold for this item.</param>
        /// <param name="anchor">Receives the chosen slot, local pose and ingredient flags.</param>
        /// <returns>True when a compatible contact slot is available.</returns>
        internal bool TrySupplyAnchor(ObjectItem item, Transform frame, bool requireLease, out ScoopDisplayAnchor anchor)
        {
            anchor = default;
            if (settings is not { Enabled: true })
                return false;
            // Reuse the current hold with its clearance offset, or look for a free magnet.
            ContactMagnetLease lease = Find(item);
            int index = lease != null ? lease.Index : requireLease ? -1 : Select(item, false);
            if (index < 0)
                return false;
            Pose pose = lease != null ? lease.TargetPose : new Pose(owner.transform.TransformPoint(settings.Magnets[index].Position),
                owner.transform.rotation * Quaternion.Euler(settings.Magnets[index].Rotation));
            anchor = new ScoopDisplayAnchor(this, index, new Pose(frame.InverseTransformPoint(pose.position), Quaternion.Inverse(frame.rotation) * pose.rotation),
                item.CaptureRecipeFlags());
            return true;
        }

        /// <summary>Reserves a contact magnet while the loaded display has portions.</summary>
        /// <param name="display">Supply or pending load claiming the slot.</param>
        /// <param name="index">Contact magnet represented by this supply.</param>
        /// <param name="occupied">Whether the display still has portions.</param>
        internal void SupplyOccupancy(object display, int index, bool occupied)
        {
            if (occupied)
                supplies[display] = index;
            else
                supplies.Remove(display);
        }

        #endregion
        #endregion
    }
}
