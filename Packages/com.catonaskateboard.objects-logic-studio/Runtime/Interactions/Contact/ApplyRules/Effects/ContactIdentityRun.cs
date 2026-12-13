using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Runs independent While Contact flag changes for items touching the modifier.</summary>
    internal sealed class ContactIdentityRun
    {
        #region State

        /// <summary>Stores an item's contact timing and whether its temporary change has applied.</summary>
        private sealed class Contact
        {
            internal float Entered;
            internal float Started;
            internal float RevertAt = -1f;
            internal bool Running;
            internal bool Applied;
        }

        private readonly Dictionary<ObjectItem, Contact> entries = new Dictionary<ObjectItem, Contact>();
        private readonly List<ObjectItem> candidates = new List<ObjectItem>();
        private int running;
        private bool processing;

        #endregion

        #region Properties

        /// <summary>Whether any contact is still within its modification duration.</summary>
        internal bool IsRunning => running > 0;
        /// <summary>Whether any active contact is making progress this update.</summary>
        internal bool IsProcessing => running > 0 && processing;

        #endregion

        #region Methods

        #region Evaluation

        /// <summary>Checks whether a specific item is receiving a timed flag effect.</summary>
        /// <param name="item">Contact item to check.</param>
        /// <returns>True while that item is still in its transition.</returns>
        internal bool IsModifying(ObjectItem item)
        {
            return item != null && entries.TryGetValue(item, out Contact contact) && contact.Running;
        }

        /// <summary>Advances tracked items and starts a contact timer for new eligible items.</summary>
        /// <param name="owner">Modifier supplying flag operations and timing.</param>
        /// <param name="contacts">Current physical contacts, including items whose flags have already changed.</param>
        internal void Tick(ContactModificationRun owner, HashSet<ObjectItem> contacts)
        {
            // Recalculate progress from the tracked contacts.
            processing = false;
            // Copy keys because a rule callback can clear entries during the update.
            candidates.Clear();
            candidates.AddRange(entries.Keys);
            for (int index = 0; index < candidates.Count && owner.Active; index++)
                if (entries.TryGetValue(candidates[index], out Contact contact))
                    Update(owner, candidates[index], contact, contacts.Contains(candidates[index]));
            if (!owner.Active)
                return;
            // Give each new arrival its own contact timer.
            candidates.Clear();
            candidates.AddRange(contacts);
            for (int index = 0; index < candidates.Count && owner.Active; index++)
            {
                ObjectItem item = candidates[index];
                if (item == null || entries.ContainsKey(item) || !owner.Eligible(item)
                    || item.Identity == null || !item.Identity.Matches(owner.Settings.Flags)
                    || !owner.Available(InteractionChannels.Passive) || item.IsBlocked(InteractionChannels.Passive))
                    continue;
                Contact contact = new Contact { Entered = Time.time };
                entries.Add(item, contact);
                Update(owner, item, contact, true);
            }
            if (entries.Count == 0 && owner.Item != null)
                owner.Item.Identity.RemoveTemporary(owner);
        }

        /// <summary>Starts, completes or reverts one item's temporary flag change.</summary>
        /// <param name="owner">Modification that controls the change.</param>
        /// <param name="item">Contacted item.</param>
        /// <param name="contact">Current timing and state for this item.</param>
        /// <param name="touching">Whether the physical contact query still contains the item.</param>
        private void Update(ContactModificationRun owner, ObjectItem item, Contact contact, bool touching)
        {
            // Remove changes when an item disappears or loses its reservation.
            if (item == null || !item.isActiveAndEnabled || item.IsConsumed
                || contact.Running && (!item.IsOwnedBy(owner) || !owner.Item.IsOwnedBy(owner)))
            {
                Remove(owner, item, contact);
                return;
            }
            // Start the revert timer on separation or loss of eligibility.
            bool eligible = !owner.IsLocked && owner.ToolAllowed && owner.Eligible(item);
            if (touching && eligible)
                contact.RevertAt = -1f;
            else
            {
                if (contact.RevertAt < 0f)
                    contact.RevertAt = Time.time + owner.Settings.RevertDelay;
                if (!contact.Running && !contact.Applied || Time.time >= contact.RevertAt)
                {
                    Remove(owner, item, contact);
                    return;
                }
            }
            if (!eligible || contact.Applied)
                return;
            if (!contact.Running)
            {
                if (!item.Identity.Matches(owner.Settings.Flags))
                {
                    Remove(owner, item, contact);
                    return;
                }
                if (Time.time - contact.Entered < owner.Settings.ContactDuration || !Begin(owner, item, contact))
                    return;
            }
            // Recheck the run after Started listeners have had a chance to disable it.
            processing = processing || owner.Active && contact.Running && item.isActiveAndEnabled
                && Time.time - contact.Started < owner.Settings.Duration;
            if (owner.Active && contact.Running && item.isActiveAndEnabled
                && Time.time - contact.Started >= owner.Settings.Duration)
            {
                if (owner.Settings.ChangeContactFlag)
                    item.Identity.SetTemporary(owner, owner.Settings.ContactFlag, owner.Settings.ContactFlagOperation);
                contact.Applied = true;
                ReleaseTransition(owner, item, contact);
                owner.Signal(InteractionMoment.Completed, item);
            }
        }

        /// <summary>Reserves both items and adds their restrictions for the timed transition.</summary>
        /// <param name="owner">Modifier requesting the transition.</param>
        /// <param name="item">New participant.</param>
        /// <param name="contact">Timers to activate after successful acquisition.</param>
        /// <returns>True when this contact started successfully.</returns>
        private bool Begin(ContactModificationRun owner, ObjectItem item, Contact contact)
        {
            // Reserve both items before applying restrictions that can force a release.
            if (!owner.Available(InteractionChannels.Passive) || item.IsBlocked(InteractionChannels.Passive)
                || !owner.PrepareDock(item) || !owner.Item.Acquire(owner, running > 0 ? owner.Settings.BlockSelf : InteractionChannels.None))
                return false;
            if (!item.Acquire(owner, InteractionChannels.None))
            {
                if (running == 0)
                    owner.Item.Release(owner);
                return false;
            }
            owner.Item.Acquire(owner, owner.Settings.BlockSelf);
            item.Acquire(owner, owner.Settings.BlockOther);
            contact.Started = Time.time;
            contact.Running = true;
            running++;
            owner.Signal(InteractionMoment.Started, item);
            return true;
        }

        #endregion

        #region Cleanup

        /// <summary>Frees the magnet and reservations while leaving the temporary flags active.</summary>
        /// <param name="owner">Modifier retaining this completed contact.</param>
        /// <param name="item">Participant whose transition ended.</param>
        /// <param name="contact">Transition being released.</param>
        private void ReleaseTransition(ContactModificationRun owner, ObjectItem item, Contact contact)
        {
            // Remove the shared owner hold after the last active transition finishes.
            if (!contact.Running)
                return;
            contact.Running = false;
            running--;
            owner.ReleaseDock(item);
            if (item != null)
                item.Release(owner);
            if (running == 0 && owner.Item != null)
                owner.Item.Release(owner);
        }

        /// <summary>Removes one contact and reverts only the flags this rule applied.</summary>
        /// <param name="owner">Modifier whose operation expires.</param>
        /// <param name="item">Surviving or destroyed participant.</param>
        /// <param name="contact">Stored transition state.</param>
        private void Remove(ContactModificationRun owner, ObjectItem item, Contact contact)
        {
            // Remove the saved key even if Unity has destroyed the underlying item.
            ReleaseTransition(owner, item, contact);
            owner.ReleaseDock(item);
            if (item != null && item.Identity != null)
                item.Identity.RemoveTemporary(owner);
            entries.Remove(item);
        }

        /// <summary>Ends this contact when its item leaves the magnet.</summary>
        /// <param name="owner">Modification owning its temporary flags.</param>
        /// <param name="item">Participant leaving docking.</param>
        internal void ReleaseContact(ContactModificationRun owner, ObjectItem item)
        {
            if (entries.TryGetValue(item, out Contact contact))
                Remove(owner, item, contact);
        }

        /// <summary>Releases all tracked contacts and removes this rule's temporary flag changes.</summary>
        /// <param name="owner">Modifier leaving its current contact session.</param>
        internal void Clear(ContactModificationRun owner)
        {
            // Free each reservation and remove its temporary flag operation.
            foreach (KeyValuePair<ObjectItem, Contact> entry in entries)
            {
                ReleaseTransition(owner, entry.Key, entry.Value);
                owner.ReleaseDock(entry.Key);
                if (entry.Key != null && entry.Key.Identity != null)
                    entry.Key.Identity.RemoveTemporary(owner);
            }
            entries.Clear();
            candidates.Clear();
            running = 0;
            processing = false;
            if (owner.Item != null)
                owner.Item.Identity.RemoveTemporary(owner);
        }

        #endregion

        #endregion
    }
}
