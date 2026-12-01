using System;
using System.Collections.Generic;
using CatOnASkateboard.StudioIdentity;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Owns one modification's cached detection, timers and reversible reservations without creating components.</summary>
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
        private bool retained;
        private bool effectsStarted;
        private bool preparationStarted;
        private bool returning;
        private float revertAt = -1f;
        private string lastWarning = string.Empty;

        #endregion

        #region Properties

        /// <summary>Flags, timing and effects owned by this independent modification.</summary>
        internal ContactModificationRule Settings => settings;
        /// <summary>Whether owner-local docking replaces the rule's legacy snap.</summary>
        internal bool UsesMagnets => owner.Settings.MagnetLock.Enabled;
        /// <summary>Exact counterpart retained by this rule until its transaction releases.</summary>
        internal ObjectItem Counterpart => signalingOther != null ? signalingOther : other;
        /// <summary>Shared item whose reservations use this run as a distinct ownership token.</summary>
        internal ObjectItem Item => owner != null ? owner.Item : null;
        /// <summary>Whether the containing interaction remains active.</summary>
        internal bool Active => owner != null && owner.isActiveAndEnabled;
        /// <summary>Whether the containing interaction is locked.</summary>
        internal bool IsLocked => owner.IsLocked;
        /// <summary>Whether the containing interaction accepts the active player tool.</summary>
        internal bool ToolAllowed => owner.ToolAllowed;
        /// <summary>Whether any transition owned by this rule is running.</summary>
        internal bool IsRunning => running || returning || identityRun.IsRunning || parallel is { Running: true };
        /// <summary>Whether this rule retains a snapped item while awaiting its Button.</summary>
        internal bool Waiting => preparation.Waiting || parallel is { Waiting: true };
        /// <summary>Whether an interrupted visual transition retains its counterpart.</summary>
        internal bool IsPaused => paused;
        /// <summary>Whether the effect is actively advancing rather than preparing, retaining or returning.</summary>
        internal bool IsAudible => parallel is { Audible: true } || running && effectsStarted && !paused && !IsLocked && ToolAllowed;
        /// <summary>Active appearance or flag-only progress, excluding retained and return states.</summary>
        internal bool IsProcessing => IsAudible || settings.IdentityOnly && identityRun.IsProcessing && !IsLocked && ToolAllowed;

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Reuses this rule's state container when its component is activated.</summary>
        /// <param name="component">Interaction publishing this rule's lifecycle events.</param>
        /// <param name="configuration">Validated flags, timing and effects for this rule.</param>
        internal void Initialize(ObjectContactModifier component, ContactModificationRule configuration)
        {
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

        /// <summary>Restores unfinished appearance and releases restrictions on the surviving participant.</summary>
        internal void Disable()
        {
            // Deactivation or consumption can occur inside another feature's completion callback.
            Cancel();
            parallel?.Clear(this, true);
            impacts.Clear();
            contacts.Clear();
            entered.Clear();
        }

        /// <summary>Queries after carried poses settle, while animating only an active transition each frame.</summary>
        internal void Tick()
        {
            // Inactive items perform no physics queries or visual updates.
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
            // Brief impacts are processed once, before interval-based overlap queries can miss them.
            if (ProcessImpacts())
                return;
            if (returning)
            {
                // Consumption may already have deactivated the counterpart; only the owner animates its return.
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
                // Flag-only zones track every contacted item and release reservations when each change completes.
                if (Time.time >= nextQuery)
                {
                    nextQuery = Time.time + settings.QueryInterval;
                    QueryContacts();
                    identityRun.Tick(this, contacts);
                }
                return;
            }
            // Locked effects skip contact queries but still release a lost counterpart or interrupt their active transition.
            if ((!IsLocked && ToolAllowed || settings.WhileContact && (running || retained)) && Time.time >= nextQuery)
            {
                nextQuery = Time.time + settings.QueryInterval;
                QueryContacts();
                UpdateContacts();
            }
            Advance(false);
        }

        /// <summary>Combines physical contacts with retained docking ownership for this rule.</summary>
        private void QueryContacts()
        {
            detection.Query(Item, settings, contacts);
            owner.Magnets.Collect(contacts, this);
        }

        /// <summary>Cancels the current counterpart before its magnet releases physics.</summary>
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

        /// <summary>Claims a free slot and waits for attraction before starting independent effects.</summary>
        /// <param name="item">Participant accepted by this rule.</param>
        /// <returns>True when docking is disabled or this item reached its slot.</returns>
        internal bool PrepareDock(ObjectItem item)
        {
            return owner.Magnets.Accepts(item, this) && owner.Magnets.Ready(item);
        }

        /// <summary>Checks whether attraction already owns this participant.</summary>
        /// <param name="item">Participant waiting for preparation.</param>
        /// <returns>True while this rule owns its magnet lease.</returns>
        internal bool HasDock(ObjectItem item)
        {
            return owner.Magnets.Owns(item, this);
        }

        /// <summary>Restores docking physics when this modification finishes or is cancelled.</summary>
        /// <param name="item">Participant whose modification ended.</param>
        internal void ReleaseDock(ObjectItem item)
        {
            owner.Magnets.ReleaseOwned(item, this);
        }

        /// <summary>Shares one contact query among all independent tint transitions on this rule.</summary>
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

        /// <summary>Advances an acquired pair using live contact or one solver-confirmed impact.</summary>
        /// <param name="impact">Whether this update is the initial response to a buffered physical hit.</param>
        private void Advance(bool impact)
        {
            // Impact confirmation lasts for this update; later frames retain the authored separation policy.
            if ((running || paused || retained) && (other == null || !other.IsOwnedBy(this) || !Item.IsOwnedBy(this)))
            {
                Cancel();
                return;
            }
            if (settings.WhileContact && (running || retained))
            {
                UpdateRetention();
                if (retained || !running || IsLocked || !ToolAllowed || !Eligible(other))
                    return;
            }
            if (!running)
                return;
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

        /// <summary>Recaches compound geometry after a completed assembly change without clearing contact history.</summary>
        internal void RefreshGeometry()
        {
            detection.Bind(Item);
            nextQuery = 0f;
        }

        /// <summary>Uses the containing interaction's shared availability and item restrictions.</summary>
        /// <param name="channels">Interaction family being requested.</param>
        /// <returns>True when the component may start this modification.</returns>
        internal bool Available(InteractionChannels channels)
        {
            return parallel == null ? owner.Available(channels) : owner.isActiveAndEnabled && !owner.IsLocked && owner.ToolAllowed
                && Item != null && !Item.IsBlockedByOthers(this, channels);
        }

        /// <summary>Publishes a rule event while preserving its duration and reversible identity context.</summary>
        /// <param name="moment">Successful start or completion boundary.</param>
        /// <param name="participant">Exact identity-only contact, or null for the reserved appearance participant.</param>
        internal void Signal(InteractionMoment moment, ObjectItem participant = null)
        {
            // Temporary context lets simultaneous flag-only contacts anchor independent effects.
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

        /// <summary>Checks effect lifetime against its original contact instead of another active item.</summary>
        /// <param name="participant">Participant captured when the effect started.</param>
        /// <returns>True while this contact still owns its timed operation.</returns>
        internal bool KeepsEffect(ObjectItem participant)
        {
            return settings.IdentityOnly ? identityRun.IsModifying(participant)
                : parallel != null ? parallel.IsModifying(participant) : other == participant && (IsRunning || IsPaused);
        }

        #endregion

        #region Contacts

        /// <summary>Captures an eligible immediate consumption before collision response separates the shapes.</summary>
        /// <param name="candidate">Other participant identified by an actual collision.</param>
        /// <param name="surface">Collider owned by this rule's item.</param>
        /// <param name="otherSurface">Counterpart collider that physically touched the owner.</param>
        internal void RecordImpact(ObjectItem candidate, Collider surface, Collider otherSurface)
        {
            // Dwell-time and temporary-contact rules still require uninterrupted measured contact.
            if (settings.ContactDuration > 0f || settings.WhileContact || !settings.Self.Consume && !settings.Other.Consume
                || !ContactDetection.Usable(surface, settings.IncludeTriggers) || !ContactDetection.Usable(otherSurface, settings.IncludeTriggers)
                || ContactDetection.ExcludesMotion(surface, Item, settings) || ContactDetection.ExcludesMotion(otherSurface, candidate, settings)
                || !Eligible(candidate) || !Matches(candidate) || !CanBegin(candidate) || !AcceptsConsumption(candidate))
                return;
            impacts.Record(candidate);
        }

        /// <summary>Handles every eligible immediate offering once during the next modifier update.</summary>
        /// <returns>True when an impact started or resumed a transaction in this update.</returns>
        private bool ProcessImpacts()
        {
            bool processed = false;
            // Several instant consumptions can finish in one frame without discarding simultaneous hits.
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
            // Independent contacts retain their own start time and preparation sequence.
            return parallel != null ? parallel.Remaining(item, settings.Duration)
                : !effectsStarted ? settings.Duration + preparation.Remaining
                : Mathf.Max(0f, settings.Duration - (Time.time - started));
        }

        /// <summary>Checks transaction state and shared restrictions before selecting a matching contact.</summary>
        /// <param name="candidate">Already matched counterpart being considered.</param>
        /// <returns>True when this rule can acquire or resume the counterpart.</returns>
        private bool CanBegin(ObjectItem candidate)
        {
            return !running && !returning && !retained && (!paused || candidate == other)
                && Available(InteractionChannels.Passive) && !candidate.IsBlocked(InteractionChannels.Passive)
                && !completed.Contains(candidate) && !failed.Contains(candidate);
        }

        /// <summary>Shares dialogue gating and rejected-offering checks between polling and real impacts.</summary>
        /// <param name="candidate">Matching item whose consumption eligibility is checked.</param>
        /// <returns>True when the dialogue permits this offering.</returns>
        private bool AcceptsConsumption(ObjectItem candidate)
        {
            // Completing a dialogue cannot retroactively accept an offering rejected before it opened.
            if (!owner.AwaitsDialogue(settings))
                return !owner.RejectsConsumption(candidate, settings);
            if (!candidate.IsReserved && !Item.IsReserved)
                owner.ReportAwaitingContact(candidate);
            return false;
        }

        /// <summary>Accepts the observer's confirmation for this rule without resetting its snap.</summary>
        /// <returns>True when this rule was awaiting the request.</returns>
        internal bool Confirm()
        {
            return parallel != null ? parallel.Confirm() : preparation.Confirm();
        }

        /// <summary>Maintains continuous per-item timing and selects one deterministic ready participant.</summary>
        private void UpdateContacts()
        {
            // Another modification may change flags while contact remains continuous. Only physical separation permits repetition.
            departed.Clear();
            foreach (ObjectItem candidate in completed)
                if (candidate == null || settings.RepeatAfterSeparation && !contacts.Contains(candidate))
                    departed.Add(candidate);
            foreach (ObjectItem candidate in departed)
                completed.Remove(candidate);
            // Compound colliders share one timer; leaving contact removes their accumulated dwell time.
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

        /// <summary>Starts a new transaction or resumes the retained counterpart without repeating preparation.</summary>
        /// <param name="candidate">Eligible contact selected by polling or a physical impact.</param>
        private void StartContact(ObjectItem candidate)
        {
            // A paused pair already owns both items and retains its effect progress.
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

        /// <summary>Checks both independently configured carry conditions before starting or continuing effects.</summary>
        /// <param name="candidate">Other participant in this contact pair.</param>
        /// <returns>True when neither participant violates its carry policy.</returns>
        internal bool Eligible(ObjectItem candidate)
        {
            // Cached grab state avoids hierarchy searches in contact polling.
            return (settings.AllowCarriedSelf || !Item.IsCarried) && (settings.AllowCarriedOther || !candidate.IsCarried);
        }

        /// <summary>Retains physical contact after this modifier changes its counterpart's identity.</summary>
        /// <param name="candidate">Contacted item being evaluated.</param>
        /// <returns>True for an accepted alternative or this modifier's retained counterpart.</returns>
        private bool Matches(ObjectItem candidate)
        {
            // A completion-time flag replacement must not itself simulate separation.
            return retained && candidate == other || candidate.Identity != null && candidate.Identity.Matches(settings.Flags);
        }

        /// <summary>Reserves both items and prepares all effects before the first visible change.</summary>
        /// <param name="candidate">Matching item that completed its uninterrupted contact delay.</param>
        private void Begin(ObjectItem candidate)
        {
            // Failed ownership acquisition does not consume contact time or modify either object.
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
                // Invalid bindings are retried only after separation, avoiding recurring allocations and warnings.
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

        /// <summary>Retains a pair's current transition or rolls it back according to the interruption policy.</summary>
        private void Interrupt()
        {
            // Keep visual ownership so another modifier cannot overwrite the retained baseline.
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

        /// <summary>Commits mesh effects and a single consumption receipt before releasing ownership.</summary>
        private void Complete()
        {
            if (!selfEffect.CanCommit(other) || !otherEffect.CanCommit(Item))
            {
                ObjectItem rejected = other;
                Cancel();
                failed.Add(rejected);
                return;
            }
            // Clear running first: deactivating the victim must not roll back an already completed tint.
            selfEffect.Commit(other);
            otherEffect.Commit(Item);
            bool consumes = settings.Self.Consume || settings.Other.Consume;
            if (!consumes)
                completed.Add(other);
            running = false;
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
            // Receipts describe what was consumed; completion listeners observe the counterpart's final flag.
            if (settings.ChangeContactFlag && other != null)
            {
                if (settings.WhileContact)
                    other.Identity.SetTemporary(this, settings.ContactFlag, settings.ContactFlagOperation);
                else if (!InteractionFlagChange.TryApplyFlag(other.gameObject, settings.ContactFlag, out string warning, settings.ContactFlagOperation))
                    Report(warning);
            }
            if (settings.WhileContact)
            {
                // Keep visual ownership but release interaction restrictions so either item may move away.
                ReleaseDock(other);
                retained = true;
                Item.Acquire(this, InteractionChannels.None);
                other.Acquire(this, InteractionChannels.None);
            }
            else if (!settings.Self.Consume && preparation.Return())
                returning = true;
            else
                Release();
            // Expose this receipt only during the exact completion event, including self-consumption.
            owner.Publish(this, InteractionMoment.Completed, receipt, consumed ? units : 0, ingredients, consumed ? victim : null);
        }

        /// <summary>Restores an active or completed temporary change after uninterrupted separation.</summary>
        private void UpdateRetention()
        {
            // Physical contact remains authoritative even if completion changed the counterpart's flags.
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

        /// <summary>Reverses only unfinished visual effects and restarts continuous contact timing.</summary>
        private void Cancel()
        {
            // Independent identity contacts may be active even when no visual transition owns the item.
            identityRun.Clear(this);
            // Permanent completions no longer own a snapshot; temporary completions restore theirs here.
            if (!running && !paused && !retained && !returning)
                return;
            bool committed = returning;
            running = false;
            paused = false;
            retained = false;
            returning = false;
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

        /// <summary>Drops effect references and releases each participant's independent restrictions.</summary>
        private void Release()
        {
            preparation.Release(false);
            // Unity fake-null checks also cover a participant destroyed during a transition.
            if (Item != null)
                Item.Release(this);
            if (other != null)
                other.Release(this);
            ReleaseDock(other);
            other = null;
            revertAt = -1f;
            selfEffect = otherEffect = null;
        }

        /// <summary>Reports a changed configuration failure without repeating it every contact query.</summary>
        /// <param name="warning">Action needed to make the interaction usable.</param>
        private void Report(string warning)
        {
            // Successful activation clears the diagnostic so a later independent failure remains visible.
            if (string.IsNullOrEmpty(warning) || lastWarning == warning)
                return;
            lastWarning = warning;
            Debug.LogWarning($"Modify by Contact '{owner.InteractionName}', modification '{settings.Name}': {warning}", owner);
        }

        #endregion

        #endregion
    }
}
