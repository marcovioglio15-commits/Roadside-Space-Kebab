using System;
using System.Collections.Generic;
using CatOnASkateboard.StudioIdentity;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Runs one contact rule from detection and preparation through completion, interruption or release.</summary>
    internal sealed class ContactModificationRun : ScriptableObject
    {
        #region State

        private ObjectContactModifier owner;
        private ContactModificationRule settings;
        private readonly ContactDetection detection = new ContactDetection();
        private readonly ContactImpactBuffer impacts = new ContactImpactBuffer();
        private readonly ContactIdentityRun identityRun = new ContactIdentityRun();
        private readonly ContactPreparationRun preparation = new ContactPreparationRun();
        private ContactParallelEffects parallel;
        private readonly HashSet<ObjectItem> contacts = new HashSet<ObjectItem>();
        private readonly HashSet<ObjectItem> completed = new HashSet<ObjectItem>();
        private readonly HashSet<ObjectItem> failed = new HashSet<ObjectItem>();
        private readonly Dictionary<ObjectItem, float> entered = new Dictionary<ObjectItem, float>();
        private readonly List<ObjectItem> departed = new List<ObjectItem>();
        private ObjectItem other;
        private ObjectItem signalingOther;
        private ContactEffectRun selfEffect;
        private ContactEffectRun otherEffect;
        private float nextQuery;
        private float started;
        private float elapsed;
        private bool paused;
        private bool running;
        private bool available;
        private bool effectsStarted;
        private bool preparationStarted;
        private bool returning;
        private float revertAt = -1f;
        private string lastWarning = string.Empty;

        #endregion

        #region Properties

        /// <summary>Flags, timing and effects for this rule.</summary>
        internal ContactModificationRule Settings => settings;
        /// <summary>Whether the modifier uses magnets to align the contacted item.</summary>
        internal bool UsesMagnets => owner.Settings.MagnetLock.Enabled;
        /// <summary>Item in the current signal or held by the current effect.</summary>
        internal ObjectItem Counterpart => signalingOther != null ? signalingOther : other;
        /// <summary>Item that owns this rule and supplies its contact shapes.</summary>
        internal ObjectItem Item => owner != null ? owner.Item : null;
        /// <summary>Whether the containing interaction remains active.</summary>
        internal bool Active => owner != null && owner.isActiveAndEnabled;
        /// <summary>Whether the containing interaction is locked.</summary>
        internal bool IsLocked => owner.IsLocked;
        /// <summary>Whether the containing interaction accepts the active player tool.</summary>
        internal bool ToolAllowed => owner.ToolAllowed;
        /// <summary>Whether any transition owned by this rule is running.</summary>
        internal bool IsRunning => running || returning || identityRun.IsRunning || parallel is { Running: true };
        /// <summary>Whether a prepared contact is waiting for the confirmation button.</summary>
        internal bool Waiting => preparation.Waiting || parallel is { Waiting: true };
        /// <summary>Whether the current visual effect is paused and can resume.</summary>
        internal bool IsPaused => paused;
        /// <summary>Whether a visual effect is running and can play frying audio.</summary>
        internal bool IsAudible => parallel is { Audible: true } || running && effectsStarted && !paused && !IsLocked && ToolAllowed;
        /// <summary>Whether a visual or flag effect is advancing and can play oven audio.</summary>
        internal bool IsProcessing => IsAudible || settings.IdentityOnly && identityRun.IsProcessing && !IsLocked && ToolAllowed;

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Resets the rule for its modifier and caches the owner's collider shapes.</summary>
        /// <param name="component">Interaction publishing this rule's lifecycle events.</param>
        /// <param name="configuration">Validated flags, timing and effects for this rule.</param>
        internal void Initialize(ObjectContactModifier component, ContactModificationRule configuration)
        {
            // End the previous run before changing its owner or settings.
            Cancel();
            owner = component;
            parallel?.Clear(this, true);
            settings = configuration;
            parallel = settings.ParallelOther || owner.Settings.MagnetLock.Enabled && settings.SupportsMagnetParallel
                ? parallel ?? new ContactParallelEffects() : null;
            contacts.Clear();
            entered.Clear();
            completed.Clear();
            failed.Clear();
            impacts.Clear();
            detection.Bind(Item);
            nextQuery = 0f;
            lastWarning = string.Empty;
        }

        /// <summary>Cancels active effects, clears pending hits and releases item restrictions.</summary>
        internal void Disable()
        {
            Cancel();
            parallel?.Clear(this, true);
            impacts.Clear();
            contacts.Clear();
            entered.Clear();
        }

        /// <summary>Processes queued hits and advances the rule on the modifier's late update.</summary>
        internal void Tick()
        {
            // Expired owners release their effects. Paused gameplay drops queued hits.
            if (!Active || Item == null || !Item.isActiveAndEnabled || Item.IsConsumed)
            {
                Cancel();
                parallel?.Clear(this);
                impacts.Clear();
                return;
            }
            if (Time.timeScale <= 0f)
            {
                impacts.Clear();
                return;
            }
            if (parallel != null)
            {
                TickParallel();
                return;
            }
            // Process short impacts before the next overlap check can miss them.
            if (ProcessImpacts())
                return;
            if (returning)
            {
                // Finish any return before the rule can look for another contact.
                preparation.Tick(Time.deltaTime);
                if (!preparation.Returning)
                {
                    returning = false;
                    Release();
                }
                return;
            }
            if (settings.IdentityOnly)
            {
                // Give each item its own temporary flag timer.
                if (Time.time >= nextQuery)
                {
                    nextQuery = Time.time + settings.QueryInterval;
                    QueryContacts();
                    identityRun.Tick(this, contacts);
                }
                return;
            }
            // An active While Contact effect still needs separation checks while locked.
            if ((!IsLocked && ToolAllowed || settings.WhileContact && (running || available)) && Time.time >= nextQuery)
            {
                nextQuery = Time.time + settings.QueryInterval;
                QueryContacts();
                UpdateContacts();
            }
            Advance(false);
        }

        /// <summary>Combines physical contacts and items still held by this rule's magnets.</summary>
        private void QueryContacts()
        {
            detection.Query(Item, settings, contacts);
            owner.Magnets.Collect(contacts, this);
        }

        /// <summary>Ends this rule's contact state when an item leaves its magnet.</summary>
        /// <param name="item">Participant leaving the docking slot.</param>
        internal void ReleaseMagnetContact(ObjectItem item)
        {
            if (other == item)
                Cancel();
            identityRun.ReleaseContact(this, item);
            parallel?.ReleaseContact(this, item);
            contacts.Remove(item);
            entered.Remove(item);
        }

        /// <summary>Tries to claim a magnet and checks whether the item has reached it.</summary>
        /// <param name="item">Participant accepted by this rule.</param>
        /// <returns>True when docking is disabled or this item reached its slot.</returns>
        internal bool PrepareDock(ObjectItem item)
        {
            return owner.Magnets.Accepts(item, this) && owner.Magnets.Ready(item);
        }

        /// <summary>Checks whether this rule is already moving or holding the item at a magnet.</summary>
        /// <param name="item">Participant waiting for preparation.</param>
        /// <returns>True while this rule owns its magnet lease.</returns>
        internal bool HasDock(ObjectItem item)
        {
            return owner.Magnets.Owns(item, this);
        }

        /// <summary>Releases the magnet and restores the item's physics.</summary>
        /// <param name="item">Participant whose modification ended.</param>
        internal void ReleaseDock(ObjectItem item)
        {
            owner.Magnets.ReleaseOwned(item, this);
        }

        /// <summary>Updates independent effects using one shared contact scan.</summary>
        private void TickParallel()
        {
            if (!Available(InteractionChannels.Passive))
            {
                parallel.Clear(this);
                nextQuery = 0f;
                return;
            }
            if (Time.time >= nextQuery)
            {
                nextQuery = Time.time + settings.QueryInterval;
                QueryContacts();
                parallel.Scan(this, contacts);
            }
            parallel.Tick(this, contacts);
        }

        /// <summary>Advances preparation or effects for the current pair.</summary>
        /// <param name="impact">True for the first update after a buffered collision hit.</param>
        private void Advance(bool impact)
        {
            // Stop the effect if either item lost this rule's reservation.
            if ((running || paused || available) && (other == null || !other.IsOwnedBy(this) || !Item.IsOwnedBy(this)))
            {
                Cancel();
                return;
            }
            // While Contact owns its effect until the revert delay expires.
            if (settings.WhileContact && (running || available))
            {
                UpdateRetention();
                if (available || !running || IsLocked || !ToolAllowed || !Eligible(other))
                    return;
            }
            if (!running)
                return;
            // Wait for docking and preparation before announcing the start of the effect.
            if (!effectsStarted)
            {
                if (IsLocked || !ToolAllowed)
                    return;
                if (!owner.Magnets.Ready(other))
                    return;
                if (!preparationStarted)
                {
                    preparation.Begin(owner.transform, other, settings.Preparation, owner.Settings.MagnetLock.Enabled);
                    preparationStarted = true;
                }
                preparation.Tick(Time.deltaTime);
                if (!preparation.Ready)
                    return;
                effectsStarted = true;
                started = Time.time;
                Signal(InteractionMoment.Started);
                if (!running)
                    return;
            }
            else
                preparation.Tick(Time.deltaTime);
            // A buffered hit counts as contact for its first update. Later updates use the separation policy.
            if (!settings.WhileContact && (IsLocked || !ToolAllowed || !Eligible(other)
                || !impact && !settings.Preparation.HoldsOther && !settings.CompleteAfterSeparation && !contacts.Contains(other)))
            {
                Interrupt();
                return;
            }
            float progress = settings.Duration > 0f ? Mathf.Clamp01((Time.time - started) / settings.Duration) : 1f;
            selfEffect.Animate(progress);
            otherEffect.Animate(progress);
            if (progress >= 1f)
                Complete();
        }

        #endregion

        #region Validation

        /// <summary>Reloads collider shapes after an assembly change and keeps contact history.</summary>
        internal void RefreshGeometry()
        {
            detection.Bind(Item);
            nextQuery = 0f;
        }

        /// <summary>Checks whether the modifier and item allow this rule to use a channel.</summary>
        /// <param name="channels">Interaction family being requested.</param>
        /// <returns>True when the component may start this modification.</returns>
        internal bool Available(InteractionChannels channels)
        {
            return parallel == null ? owner.Available(channels) : owner.isActiveAndEnabled && !owner.IsLocked && owner.ToolAllowed
                && Item != null && !Item.IsBlockedByOthers(this, channels);
        }

        /// <summary>Publishes a rule signal with its current counterpart available to listeners.</summary>
        /// <param name="moment">Successful start or completion boundary.</param>
        /// <param name="participant">Specific item for an independent effect, or null to use the reserved counterpart.</param>
        internal void Signal(InteractionMoment moment, ObjectItem participant = null)
        {
            // Give feedback listeners the exact item even when several effects run together.
            signalingOther = participant;
            try
            {
                owner.Publish(this, moment, Array.Empty<ObjectFlag>(), 0);
            }
            finally
            {
                signalingOther = null;
            }
        }

        /// <summary>Checks whether the original contact still needs its effect feedback.</summary>
        /// <param name="participant">Participant captured when the effect started.</param>
        /// <returns>True while this contact still owns its timed operation.</returns>
        internal bool KeepsEffect(ObjectItem participant)
        {
            return settings.IdentityOnly ? identityRun.IsModifying(participant)
                : parallel != null ? parallel.IsModifying(participant) : other == participant && (IsRunning || IsPaused);
        }

        #endregion

        #region Contacts

        /// <summary>Queues an eligible consumption hit before physics can move the colliders apart.</summary>
        /// <param name="candidate">Other participant identified by an actual collision.</param>
        /// <param name="surface">Collider owned by this rule's item.</param>
        /// <param name="otherSurface">Counterpart collider that physically touched the owner.</param>
        internal void RecordImpact(ObjectItem candidate, Collider surface, Collider otherSurface)
        {
            // Buffer only immediate consumption. Timed contact and reversible effects use overlap checks.
            if (settings.ContactDuration > 0f || settings.WhileContact || !settings.Self.Consume && !settings.Other.Consume
                || !ContactDetection.Usable(surface, settings.IncludeTriggers) || !ContactDetection.Usable(otherSurface, settings.IncludeTriggers)
                || ContactDetection.ExcludesMotion(surface, Item, settings) || ContactDetection.ExcludesMotion(otherSurface, candidate, settings)
                || !Eligible(candidate) || !Matches(candidate) || !CanBegin(candidate) || !AcceptsConsumption(candidate))
                return;
            impacts.Record(candidate);
        }

        /// <summary>Processes immediate consumption hits queued for this frame.</summary>
        /// <returns>True when an impact started or resumed a transaction in this update.</returns>
        private bool ProcessImpacts()
        {
            bool processed = false;
            // Process multiple hits in order while the modifier and its item remain active.
            while (Active && Item != null && Item.isActiveAndEnabled && !Item.IsConsumed && impacts.TryTake(out ObjectItem candidate))
            {
                if (!Eligible(candidate) || !Matches(candidate) || !CanBegin(candidate) || !AcceptsConsumption(candidate))
                    continue;
                entered.TryAdd(candidate, Time.time);
                StartContact(candidate);
                Advance(true);
                processed = true;
            }
            impacts.Clear();
            if (processed)
                nextQuery = 0f;
            return processed;
        }

        /// <summary>Estimates completion time for occupied-magnet selection.</summary>
        /// <param name="item">Participant whose remaining transition is requested.</param>
        /// <returns>Remaining preparation and effect seconds, or infinity while awaiting input.</returns>
        internal float Remaining(ObjectItem item)
        {
            // Each parallel item has its own preparation and effect timer.
            return parallel != null ? parallel.Remaining(item, settings.Duration)
                : !effectsStarted ? settings.Duration + preparation.Remaining
                : Mathf.Max(0f, settings.Duration - (Time.time - started));
        }

        /// <summary>Checks whether the rule can start or resume this pair.</summary>
        /// <param name="candidate">Already matched counterpart being considered.</param>
        /// <returns>True when this rule can acquire or resume the counterpart.</returns>
        private bool CanBegin(ObjectItem candidate)
        {
            return !running && !returning && !available && (!paused || candidate == other)
                && Available(InteractionChannels.Passive) && !candidate.IsBlocked(InteractionChannels.Passive)
                && !completed.Contains(candidate) && !failed.Contains(candidate);
        }

        /// <summary>Checks the dialogue gate for an overlap or buffered hit.</summary>
        /// <param name="candidate">Matching item whose consumption eligibility is checked.</param>
        /// <returns>True when the dialogue permits this offering.</returns>
        private bool AcceptsConsumption(ObjectItem candidate)
        {
            // A refused item still needs a new release after the gate opens.
            if (!owner.AwaitsDialogue(settings))
                return !owner.RejectsConsumption(candidate, settings);
            if (!candidate.IsReserved && !Item.IsReserved)
                owner.ReportAwaitingContact(candidate);
            return false;
        }

        /// <summary>Passes the confirmation button to the rule's waiting preparation.</summary>
        /// <returns>True when this rule was awaiting the request.</returns>
        internal bool Confirm()
        {
            return parallel != null ? parallel.Confirm() : preparation.Confirm();
        }

        /// <summary>Tracks contact time per item and chooses the nearest eligible item ready to start.</summary>
        private void UpdateContacts()
        {
            // A completed pair can repeat after separation when the rule allows it.
            departed.Clear();
            foreach (ObjectItem candidate in completed)
                if (candidate == null || settings.RepeatAfterSeparation && !contacts.Contains(candidate))
                    departed.Add(candidate);
            foreach (ObjectItem candidate in departed)
                completed.Remove(candidate);
            // Clear dwell time for an item that left or no longer matches.
            departed.Clear();
            foreach (ObjectItem candidate in entered.Keys)
                if (candidate == null || !contacts.Contains(candidate) || !Eligible(candidate) || !Matches(candidate))
                    departed.Add(candidate);
            foreach (ObjectItem candidate in departed)
            {
                entered.Remove(candidate);
                failed.Remove(candidate);
            }
            ObjectItem selected = null;
            float distance = float.PositiveInfinity;
            // Rank ready items by distance and use Unity's ID to break ties.
            foreach (ObjectItem candidate in contacts)
            {
                if (!Eligible(candidate) || !Matches(candidate))
                    continue;
                if (!entered.TryGetValue(candidate, out float time))
                    entered.Add(candidate, time = Time.time);
                if (!CanBegin(candidate) || Time.time - time < settings.ContactDuration || !AcceptsConsumption(candidate))
                    continue;
                float score = (candidate.transform.position - owner.transform.position).sqrMagnitude;
                if (score < distance || score == distance && selected != null
                    && EntityId.ToULong(candidate.GetEntityId()) < EntityId.ToULong(selected.GetEntityId()))
                {
                    selected = candidate;
                    distance = score;
                }
            }
            if (selected != null)
                StartContact(selected);
        }

        /// <summary>Starts a new pair or continues its paused effect.</summary>
        /// <param name="candidate">Eligible contact selected by polling or a physical impact.</param>
        private void StartContact(ObjectItem candidate)
        {
            // Restore the restrictions and start from the saved progress.
            if (paused)
            {
                Item.Acquire(this, settings.BlockSelf);
                other.Acquire(this, settings.BlockOther);
                started = Time.time - elapsed;
                paused = false;
                running = true;
            }
            else
                Begin(candidate);
        }

        /// <summary>Checks the rule's carry setting for each item.</summary>
        /// <param name="candidate">Other participant in this contact pair.</param>
        /// <returns>True when neither participant violates its carry policy.</returns>
        internal bool Eligible(ObjectItem candidate)
        {
            return (settings.AllowCarriedSelf || !Item.IsCarried) && (settings.AllowCarriedOther || !candidate.IsCarried);
        }

        /// <summary>Checks the required flags or accepts the item already holding a temporary effect.</summary>
        /// <param name="candidate">Contacted item being evaluated.</param>
        /// <returns>True for an item with a matching flag or the current retained item.</returns>
        private bool Matches(ObjectItem candidate)
        {
            // A flag changed by the effect does not count as separation.
            return available && candidate == other || candidate.Identity != null && candidate.Identity.Matches(settings.Flags);
        }

        /// <summary>Reserves both items and prepares all effects before the first visible change.</summary>
        /// <param name="candidate">Matching item that completed its uninterrupted contact delay.</param>
        private void Begin(ObjectItem candidate)
        {
            // Reserve both items before applying restrictions that can force a release.
            if (!Item.Acquire(this, InteractionChannels.None))
                return;
            if (!owner.Magnets.Accepts(candidate, this) || !candidate.Acquire(this, InteractionChannels.None))
            {
                Item.Release(this);
                ReleaseDock(candidate);
                return;
            }
            if (!settings.Preparation.ValidateTarget(settings.Preparation.AnimateOther ? candidate : Item, out string warning)
                || !ContactEffectRun.TryPrepare(Item, settings.Self, out selfEffect, out warning)
                || !ContactEffectRun.TryPrepare(candidate, settings.Other, out otherEffect, out warning))
            {
                selfEffect?.Cancel();
                otherEffect?.Cancel();
                Item.Release(this);
                candidate.Release(this);
                ReleaseDock(candidate);
                Report(warning);
                // Retry a bad binding only after the pair separates.
                failed.Add(candidate);
                return;
            }
            other = candidate;
            revertAt = -1f;
            Item.Acquire(this, settings.BlockSelf);
            candidate.Acquire(this, settings.BlockOther | (settings.Preparation.HoldsOther && !owner.Settings.MagnetLock.Enabled ? InteractionChannels.Grab : InteractionChannels.None));
            started = Time.time;
            elapsed = 0f;
            running = true;
            effectsStarted = false;
            lastWarning = string.Empty;
            preparationStarted = !owner.Settings.MagnetLock.Enabled;
            if (preparationStarted)
                preparation.Begin(owner.transform, candidate, settings.Preparation);
        }

        #endregion

        #region Completion

        /// <summary>Pauses a resumable effect or cancels it when it cannot continue.</summary>
        private void Interrupt()
        {
            // Keep the appearance reserved while a resumable effect is paused.
            if (settings.Preparation.HoldsOther || !settings.ResumeAfterInterruption)
            {
                Cancel();
                return;
            }
            elapsed = Time.time - started;
            running = false;
            paused = true;
            Item.Acquire(this, InteractionChannels.None);
            other.Acquire(this, InteractionChannels.None);
            entered.Clear();
        }

        /// <summary>Applies final effects, records consumption and publishes completion.</summary>
        private void Complete()
        {
            if (!selfEffect.CanCommit(other) || !otherEffect.CanCommit(Item))
            {
                ObjectItem rejected = other;
                Cancel();
                failed.Add(rejected);
                return;
            }
            // Apply the visual changes and queue interaction edits before any item is consumed.
            selfEffect.Commit(other);
            otherEffect.Commit(Item);
            bool consumes = settings.Self.Consume || settings.Other.Consume;
            if (!consumes)
                completed.Add(other);
            running = false;
            // Capture recipe data before consumption stops the item's other interactions.
            ObjectFlag[] receipt = Array.Empty<ObjectFlag>();
            ObjectItem victim = settings.Self.Consume ? Item : other;
            int units = victim != null && victim.TryGetComponent(out ObjectGrab grab) ? grab.Units : 1;
            bool consumed = false;
            ObjectFlag[] ingredients = consumes && victim != null ? victim.CaptureRecipeFlags() : null;
            if (consumes)
                owner.BeginPrice(victim, units);
            if (settings.Self.Consume)
                consumed = other.Consume(Item, this, out receipt);
            else if (settings.Other.Consume)
                consumed = Item.Consume(other, this, out receipt);
            // Change the counterpart's flag after saving the receipt.
            if (settings.ChangeContactFlag && other != null)
            {
                if (settings.WhileContact)
                    other.Identity.SetTemporary(this, settings.ContactFlag, settings.ContactFlagOperation);
                else if (!InteractionFlagChange.TryApplyFlag(other.gameObject, settings.ContactFlag, out string warning, settings.ContactFlagOperation))
                    Report(warning);
            }
            if (settings.WhileContact)
            {
                // Keep the effect state and release restrictions so the items can separate.
                ReleaseDock(other);
                available = true;
                Item.Acquire(this, InteractionChannels.None);
                other.Acquire(this, InteractionChannels.None);
            }
            else if (!settings.Self.Consume && preparation.Return())
                returning = true;
            else
                Release();
            // Send the receipt with this completion only.
            owner.Publish(this, InteractionMoment.Completed, receipt, consumed ? units : 0, ingredients, consumed ? victim : null);
        }

        /// <summary>Starts or clears the revert timer for a While Contact effect.</summary>
        private void UpdateRetention()
        {
            // Clear the timer if eligible contact returns before the effect expires.
            if (contacts.Contains(other) && Eligible(other) && !IsLocked && ToolAllowed)
            {
                revertAt = -1f;
                return;
            }
            if (revertAt < 0f)
                revertAt = Time.time + settings.RevertDelay;
            if (Time.time >= revertAt)
                Cancel();
        }

        /// <summary>Restores temporary or unfinished changes and releases the current pair.</summary>
        private void Cancel()
        {
            // Clear independent flag effects even when there is no visual transition.
            identityRun.Clear(this);
            if (!running && !paused && !available && !returning)
                return;
            bool committed = returning;
            running = false;
            paused = false;
            available = false;
            returning = false;
            // Keep final effects if the rule has already reached its return.
            if (!committed)
            {
                selfEffect?.Cancel();
                otherEffect?.Cancel();
            }
            preparation.Release(!committed);
            if (other != null)
            {
                completed.Remove(other);
                other.Identity.RemoveTemporary(this);
            }
            if (Item != null)
                Item.Identity.RemoveTemporary(this);
            Release();
            entered.Clear();
        }

        /// <summary>Ends preparation and releases both items and the magnet.</summary>
        private void Release()
        {
            preparation.Release(false);
            if (Item != null)
                Item.Release(this);
            if (other != null)
                other.Release(this);
            ReleaseDock(other);
            other = null;
            revertAt = -1f;
            selfEffect = otherEffect = null;
        }

        /// <summary>Logs a new rule warning and skips repeats until the next successful start.</summary>
        /// <param name="warning">Action needed to make the interaction usable.</param>
        private void Report(string warning)
        {
            if (string.IsNullOrEmpty(warning) || lastWarning == warning)
                return;
            lastWarning = warning;
            Debug.LogWarning($"Modify by Contact '{owner.InteractionName}', modification '{settings.Name}': {warning}", owner);
        }

        #endregion

        #endregion
    }
}
