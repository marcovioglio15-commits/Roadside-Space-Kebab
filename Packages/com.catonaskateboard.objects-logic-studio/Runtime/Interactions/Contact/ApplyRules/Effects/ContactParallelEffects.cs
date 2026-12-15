using System.Collections.Generic;
using CatOnASkateboard.StudioIdentity;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Runs separate contact effects on several items while sharing the modifier's restrictions.</summary>
    internal sealed class ContactParallelEffects
    {
        #region Types

        /// <summary>Stores timing, preparation and effects for one contacted item.</summary>
        private sealed class Contact
        {
            internal float Entered;
            internal float Started;
            internal ContactEffectRun Effect;
            internal readonly ContactPreparationRun Preparation = new ContactPreparationRun();
            internal bool StartedEffect;
            internal bool Returning;
        }

        #endregion
        #region State

        private readonly Dictionary<ObjectItem, Contact> entries = new Dictionary<ObjectItem, Contact>();
        private readonly List<ObjectItem> snapshot = new List<ObjectItem>();
        private readonly HashSet<ObjectItem> completed = new HashSet<ObjectItem>();
        private bool restricted;

        #endregion
        #region Properties

        /// <summary>Whether preparation, an effect or its return animation is active.</summary>
        internal bool Running { get; private set; }
        /// <summary>Whether an effect is advancing and can play process audio.</summary>
        internal bool Audible { get; private set; }
        /// <summary>Whether any prepared item awaits confirmation.</summary>
        internal bool Waiting
        {
            get
            {
                foreach (Contact state in entries.Values)
                    if (state.Preparation.Waiting)
                        return true;
                return false;
            }
        }

        #endregion
        #region Methods
        #region Evaluation

        /// <summary>Tracks new contacts and lets completed pairs run again after an allowed separation.</summary>
        /// <param name="owner">Rule accepting the counterparts.</param>
        /// <param name="contacts">Current contacts, including items held by this rule's magnets.</param>
        internal void Scan(ContactModificationRun owner, HashSet<ObjectItem> contacts)
        {
            // Forget destroyed items and completed pairs allowed to repeat after separating.
            snapshot.Clear();
            foreach (ObjectItem item in completed)
                if (item == null || owner.Settings.RepeatAfterSeparation && !contacts.Contains(item))
                    snapshot.Add(item);
            foreach (ObjectItem item in snapshot)
                completed.Remove(item);
            foreach (ObjectItem item in contacts)
                if (Matches(owner, item) && !completed.Contains(item) && !entries.ContainsKey(item))
                    entries.Add(item, new Contact { Entered = Time.time });
        }

        /// <summary>Advances each item and clears the shared restriction when motion and effects stop.</summary>
        /// <param name="owner">Rule owning each independent transition.</param>
        /// <param name="contacts">Most recent contact set.</param>
        internal void Tick(ContactModificationRun owner, HashSet<ObjectItem> contacts)
        {
            // Copy keys because a signal listener can remove entries while effects run.
            snapshot.Clear();
            snapshot.AddRange(entries.Keys);
            Running = Audible = false;
            for (int index = 0; index < snapshot.Count && owner.Active; index++)
                if (entries.TryGetValue(snapshot[index], out Contact state))
                    Advance(owner, snapshot[index], state, contacts.Contains(snapshot[index]));
            if (!Running && restricted)
            {
                owner.Item.Release(owner);
                restricted = false;
            }
        }

        /// <summary>Advances one item's contact delay, preparation, effects and return.</summary>
        /// <param name="owner">Rule supplying preparation and effects.</param>
        /// <param name="item">Accepted counterpart.</param>
        /// <param name="state">Progress for this item.</param>
        /// <param name="touching">Whether contact or docking remains valid.</param>
        private void Advance(ContactModificationRun owner, ObjectItem item, Contact state, bool touching)
        {
            // Keep the return running if completion changed the item's original matching flag.
            if (item == null || !item.isActiveAndEnabled || item.IsConsumed
                || state.Effect != null && !item.IsOwnedBy(owner)
                || !state.Returning && (!Matches(owner, item) || !touching && !owner.Settings.CompleteAfterSeparation))
            {
                ReleaseContact(owner, item);
                return;
            }
            // Wait for contact time and docking before reserving this item's effects.
            if (state.Effect == null)
            {
                if (Time.time - state.Entered < owner.Settings.ContactDuration || item.IsBlocked(InteractionChannels.Passive))
                    return;
                if (!owner.PrepareDock(item))
                {
                    Running |= owner.HasDock(item);
                    return;
                }
                if (!Begin(owner, item, state))
                    return;
            }
            Running = true;
            state.Preparation.Tick(Time.deltaTime);
            if (state.Returning)
            {
                if (!state.Preparation.Returning)
                    Finish(owner, item, state);
                return;
            }
            if (!state.Preparation.Ready)
                return;
            // Announce the effect only after preparation finishes.
            if (!state.StartedEffect)
            {
                state.StartedEffect = true;
                state.Started = Time.time;
                owner.Signal(InteractionMoment.Started, item);
                if (!owner.Active || !entries.ContainsKey(item))
                    return;
            }
            float progress = owner.Settings.Duration > 0f ? Mathf.Clamp01((Time.time - state.Started) / owner.Settings.Duration) : 1f;
            state.Effect.Animate(progress);
            Audible |= progress < 1f;
            if (progress >= 1f)
                Complete(owner, item, state);
        }

        /// <summary>Reserves the item and checks its effect and movement targets.</summary>
        /// <param name="owner">Modification owning restrictions.</param>
        /// <param name="item">Counterpart ready for preparation.</param>
        /// <param name="state">Item state that receives the prepared effects.</param>
        /// <returns>True when preparation started successfully.</returns>
        private bool Begin(ContactModificationRun owner, ObjectItem item, Contact state)
        {
            if (!item.Acquire(owner, owner.Settings.BlockOther))
                return false;
            if (!owner.Settings.Preparation.ValidateTarget(item, out string warning)
                || !ContactEffectRun.TryPrepare(item, owner.Settings.Other, out state.Effect, out warning))
            {
                ReleaseContact(owner, item);
                completed.Add(item);
                Debug.LogWarning(warning, item);
                return false;
            }
            // Apply the shared restriction once the counterpart can start its own effect.
            owner.Item.Restrict(owner, owner.Settings.BlockSelf);
            restricted = true;
            state.Preparation.Begin(owner.Item.transform, item, owner.Settings.Preparation, owner.UsesMagnets);
            return true;
        }

        /// <summary>Applies this item's final effects and starts its return when configured.</summary>
        /// <param name="owner">Rule publishing the completion.</param>
        /// <param name="item">Completed counterpart.</param>
        /// <param name="state">Item's prepared effects and movement state.</param>
        private void Complete(ContactModificationRun owner, ObjectItem item, Contact state)
        {
            if (!state.Effect.CanCommit(owner.Item))
            {
                ReleaseContact(owner, item);
                completed.Add(item);
                return;
            }
            // Publish identity changes after applying the flag and queuing the other effects.
            using ObjectIdentityChangeScope changes = item.Identity.GroupChanges();
            if (owner.Settings.ChangeContactFlag && !InteractionFlagChange.TryApplyFlag(item.gameObject,
                owner.Settings.ContactFlag, out string warning, owner.Settings.ContactFlagOperation))
            {
                ReleaseContact(owner, item);
                Debug.LogWarning(warning, item);
                return;
            }
            state.Effect.Commit(owner.Item);
            completed.Add(item);
            state.Returning = state.Preparation.Return();
            if (!state.Returning)
                Finish(owner, item, state);
            owner.Signal(InteractionMoment.Completed, item);
        }

        /// <summary>Frees the magnet and reservations after the item completes.</summary>
        /// <param name="owner">Rule ending ownership.</param>
        /// <param name="item">Participant whose return ended.</param>
        /// <param name="state">Completed item state.</param>
        private void Finish(ContactModificationRun owner, ObjectItem item, Contact state)
        {
            entries.Remove(item);
            state.Preparation.Release(false);
            item.Release(owner);
            owner.ReleaseDock(item);
            ReleaseRestrictions(owner);
        }

        /// <summary>Checks whether the item is active and still passes the rule's filters.</summary>
        /// <param name="owner">Rule supplying filters.</param>
        /// <param name="item">Candidate counterpart.</param>
        /// <returns>True when active and compatible.</returns>
        private static bool Matches(ContactModificationRun owner, ObjectItem item)
        {
            return item != null && item.isActiveAndEnabled && !item.IsConsumed && owner.Eligible(item)
                && item.Identity != null && item.Identity.Matches(owner.Settings.Flags);
        }

        #endregion
        #region Input And Timing

        /// <summary>Checks whether this item's effect is running for its feedback.</summary>
        /// <param name="item">Participant captured when the feedback started.</param>
        /// <returns>True between this participant's effect start and completion or cancellation.</returns>
        internal bool IsModifying(ObjectItem item)
        {
            return item != null && entries.TryGetValue(item, out Contact state) && state.StartedEffect && !state.Returning;
        }

        /// <summary>Confirms the first item waiting for input.</summary>
        /// <returns>True when one waiting preparation consumed the input.</returns>
        internal bool Confirm()
        {
            foreach (Contact state in entries.Values)
                if (state.Preparation.Confirm())
                    return true;
            return false;
        }

        /// <summary>Estimates when this item will finish so another contact can rank occupied magnets.</summary>
        /// <param name="item">Participant being ranked.</param>
        /// <param name="duration">Configured effect duration.</param>
        /// <returns>Estimated seconds left in preparation and effects, or the remaining return time.</returns>
        internal float Remaining(ObjectItem item, float duration)
        {
            return !entries.TryGetValue(item, out Contact state) ? duration
                : state.Returning ? state.Preparation.Remaining
                : state.Preparation.Remaining + (state.StartedEffect ? Mathf.Max(0f, duration - (Time.time - state.Started)) : duration);
        }

        #endregion
        #region Teardown

        /// <summary>Restores an interrupted item and releases its magnet and reservation.</summary>
        /// <param name="owner">Rule retaining its effect and slot.</param>
        /// <param name="item">Picked-up, disabled or incompatible item.</param>
        internal void ReleaseContact(ContactModificationRun owner, ObjectItem item)
        {
            if (!entries.TryGetValue(item, out Contact state))
                return;
            entries.Remove(item);
            state.Effect?.Cancel();
            state.Preparation.Release(true);
            if (item != null)
                item.Release(owner);
            owner.ReleaseDock(item);
            ReleaseRestrictions(owner);
        }

        /// <summary>Clears the owner's shared restriction once the last contact ends.</summary>
        /// <param name="owner">Rule retaining shared restrictions.</param>
        private void ReleaseRestrictions(ContactModificationRun owner)
        {
            if (entries.Count != 0 || !restricted)
                return;
            owner.Item.Release(owner);
            restricted = false;
        }

        /// <summary>Clears this rule's contacts when the modifier stops or resets.</summary>
        /// <param name="owner">Rule ending its contact session.</param>
        /// <param name="resetHistory">Whether completed items may start again after activation.</param>
        internal void Clear(ContactModificationRun owner, bool resetHistory = false)
        {
            snapshot.Clear();
            snapshot.AddRange(entries.Keys);
            for (int index = 0; index < snapshot.Count; index++)
                ReleaseContact(owner, snapshot[index]);
            if (owner.Item != null)
                owner.Item.Release(owner);
            restricted = Running = Audible = false;
            if (resetHistory)
                completed.Clear();
        }

        #endregion
        #endregion
    }
}
