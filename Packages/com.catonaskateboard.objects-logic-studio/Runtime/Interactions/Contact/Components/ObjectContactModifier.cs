using System;
using CatOnASkateboard.AudioStudio;
using CatOnASkateboard.StudioIdentity;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Runs independently configured contact modifications through one object-local interaction.</summary>
    [DefaultExecutionOrder(200)]
    [DisallowMultipleComponent]
    [AddComponentMenu("Objects Logic Studio/Modify By Contact")]
    public sealed class ObjectContactModifier : ObjectRequestedInteraction
    {
        #region Fields

        [Header("Modify By Contact")]
        [Tooltip("Reusable flag-filtered modifications evaluated in array order. Each retains independent contact timers and effects.")]
        [SerializeField]
        private ContactModificationSettings settings = new ContactModificationSettings();
        private ContactModificationRun[] runs = Array.Empty<ContactModificationRun>();
        private ContactModificationRun signaling;
        private ObjectFlag[] consumedFlags = Array.Empty<ObjectFlag>();
        private ObjectFlag[] consumedIngredients = Array.Empty<ObjectFlag>();
        private bool ready;
        private ObjectDialogue consumeDialogue;
        private bool consumeEnabled;
        private int gateGeneration = -1;
        private int gateSpawn;
        private readonly ContactConsumptionRejections rejections = new ContactConsumptionRejections();
        private readonly ContactPriceRun price = new ContactPriceRun();
        private readonly ContactMagnetRun magnets = new ContactMagnetRun();
        private readonly InteractionAudioLoop frying = new InteractionAudioLoop();
        private readonly InteractionAudioLoop oven = new InteractionAudioLoop();

        #endregion
        #region Properties

        /// <summary>Shared modification definitions selected by this interaction.</summary>
        public ContactModificationSettings Settings => settings;
        /// <summary>Whether at least one snapped modification needs confirmation.</summary>
        public override bool UsesInput => settings.RequiresInput;
        /// <summary>Shared confirmation targeting for this object's modifications.</summary>
        public override TransferTargetSettings Target => settings.Target;
        /// <summary>Logical units exposed only during the current consumption completion event.</summary>
        internal int ConsumedUnits { get; private set; }
        /// <summary>Rule context available only while publishing its start or completion.</summary>
        internal ContactModificationRun SignalingRun => signaling;
        /// <summary>Docking ownership shared by this interaction's independent rules.</summary>
        internal ContactMagnetRun Magnets => magnets;
        /// <summary>Duration of the rule currently starting its visual effect.</summary>
        internal override float VfxDuration => signaling != null ? signaling.Settings.Duration : settings.MinimumDuration;
        /// <summary>Whether any rule still owns an active transition.</summary>
        internal override bool VfxRunning => IsModifying || IsPaused;
        /// <summary>Whether the active transition is temporarily paused.</summary>
        internal override bool VfxPaused => IsPaused;
        /// <summary>Whether any rule is actively modifying a participant.</summary>
        public bool IsModifying => Array.Exists(runs, run => run != null && run.IsRunning);
        /// <summary>Whether an interrupted rule retains its appearance for later resumption.</summary>
        public bool IsPaused => Array.Exists(runs, run => run != null && run.IsPaused);
        /// <summary>Identifies this object's sole contact interaction.</summary>
        public override ExtendedInteractionKind Kind => ExtendedInteractionKind.ModifyByContact;
        /// <summary>Changes only on a qualifying gated contact, gate release or real consumption.</summary>
        internal int ContactRevision { get; private set; }
        /// <summary>Whether the latest contact event was rejected solely by the consumption dialogue gate.</summary>
        internal bool AwaitingContact { get; private set; }
        /// <summary>Raised when this collector releases a positive payment, including deferred batches.</summary>
        internal event Action PriceCollected;

        #endregion
        #region Methods
        #region Lifecycle

        /// <summary>Notifies this spawn's animation when a real payment is released.</summary>
        internal void NotifyPriceCollected()
        {
            // Keep animation callbacks separate from contact completion and order accounting.
            PriceCollected?.Invoke();
        }

        /// <summary>Starts reusable rule state only when an object enters gameplay.</summary>
        protected override void OnEnable()
        {
            if (InteractionRuntimeState.IsStaging)
                return;
            if (Application.isPlaying)
                Initialize();
        }

        /// <summary>Recovers cached rule state when scene or domain reload is disabled.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Rebuild()
        {
            // Discovery is restricted to Play entry.
            foreach (ObjectContactModifier modifier in FindObjectsByType<ObjectContactModifier>())
                if (modifier.isActiveAndEnabled)
                    modifier.Initialize();
        }

        /// <summary>Validates once and reuses one distinct reservation owner per modification.</summary>
        private void Initialize()
        {
            OnDisable();
            ready = TryValidate(out string warning);
            if (!ready)
            {
                Debug.LogWarning(warning, this);
                return;
            }
            Item.PrepareSpawn(ObjectSpawnHistory.Source, ObjectSpawnHistory.Occurrence);
            bool newSpawn = gateGeneration != ObjectSpawnHistory.Generation || gateSpawn != Item.Spawn.Index;
            if (newSpawn)
            {
                consumeEnabled = false;
                rejections.Clear();
                ContactRevision = 0;
                AwaitingContact = false;
                gateGeneration = ObjectSpawnHistory.Generation;
                gateSpawn = Item.Spawn.Index;
            }
            magnets.Configure(this, settings.MagnetLock);
            price.Configure(settings.ConsumesAny ? settings.Price : null, this, newSpawn);
            consumeDialogue = settings.ConsumesAny && settings.ConsumeOn.Enabled ? settings.ConsumeOn.Resolve(gameObject) : null;
            ObjectInteraction.Signaled += ObserveDialogue;
            // Runtime state needs distinct Unity identities for existing reservation and temporary-flag ownership.
            if (runs.Length != settings.Modifications.Length)
            {
                DisposeRuns();
                runs = new ContactModificationRun[settings.Modifications.Length];
            }
            for (int index = 0; index < runs.Length; index++)
            {
                if (runs[index] == null)
                {
                    runs[index] = ScriptableObject.CreateInstance<ContactModificationRun>();
                    runs[index].hideFlags = HideFlags.HideAndDontSave;
                }
                runs[index].Initialize(this, settings.Modifications[index].Settings);
            }
            base.OnEnable();
        }

        /// <summary>Advances cached rules after carried objects settle without allocating per frame.</summary>
        private void LateUpdate()
        {
            if (!ready)
                return;
            // A callback may disable this component while a preceding rule publishes an event.
            magnets.Tick(Time.deltaTime);
            bool audible = false;
            bool heating = false;
            for (int index = 0; index < runs.Length && isActiveAndEnabled; index++)
            {
                runs[index].Tick();
                audible = audible || settings.FryingSound && runs[index].IsAudible;
                heating = heating || settings.OvenSound && runs[index].IsProcessing;
            }
            frying.Tick(isActiveAndEnabled && audible, "sfx_frying", transform);
            oven.Tick(isActiveAndEnabled && heating, "sfx_ovenON", transform);
            // Self-removal and preset replacement run only after this rule iteration has completed.
            InteractionRuntimeState.Flush();
        }

        /// <summary>Releases only this interaction's active reservations and reversible effects.</summary>
        protected override void OnDisable()
        {
            if (InteractionRuntimeState.IsStaging)
                return;
            frying.Stop();
            oven.Stop();
            base.OnDisable();
            ObjectInteraction.Signaled -= ObserveDialogue;
            if (AwaitingContact)
            {
                AwaitingContact = false;
                ContactRevision++;
            }
            foreach (ContactModificationRun run in runs)
                if (run != null)
                    run.Disable();
            magnets.Clear();
            // Feature toggles and held animation/inventory suspension do not end the customer's lifetime.
            if (!gameObject.activeInHierarchy && Item != null && !Item.Spawn.IsRetained)
                price.EndLifetime();
            ready = false;
        }

        /// <summary>Releases the cached runtime containers when their owning object is destroyed.</summary>
        private void OnDestroy()
        {
            price.EndLifetime();
            DisposeRuns();
        }

        /// <summary>Closes prices before a whole root is permanently removed, including collectors suspended during walk-out.</summary>
        /// <param name="root">Visitor or physical root whose current lifetime is ending.</param>
        internal static void EndPrices(GameObject root)
        {
            // Discovery occurs only at explicit despawn boundaries, never during ordinary frame updates.
            foreach (ObjectContactModifier modifier in root.GetComponentsInChildren<ObjectContactModifier>(true))
                modifier.price.EndLifetime();
        }

        /// <summary>Cancels active preparation before a docked item is picked up or despawned.</summary>
        /// <param name="item">Participant leaving its magnet.</param>
        internal void ReleaseMagnetContact(ObjectItem item)
        {
            foreach (ContactModificationRun run in runs)
                if (run != null)
                    run.ReleaseMagnetContact(item);
        }

        /// <summary>Disposes per-rule Unity ownership identities outside the frame update path.</summary>
        private void DisposeRuns()
        {
            foreach (ContactModificationRun run in runs)
                if (run != null)
                {
                    run.Disable();
                    if (Application.isPlaying)
                        Destroy(run);
                    else
                        DestroyImmediate(run);
                }
            runs = Array.Empty<ContactModificationRun>();
        }

        #endregion
        #region Validation

        /// <summary>Recaches rule geometry after assembly changes without discarding contact history.</summary>
        internal void RefreshGeometry()
        {
            // Assembly may supply usable geometry after activation initially failed validation.
            if (!ready || runs.Length != settings.Modifications.Length)
            {
                Initialize();
                return;
            }
            ready = TryValidate(out string warning);
            if (!ready)
            {
                OnDisable();
                Debug.LogWarning(warning, this);
                return;
            }
            foreach (ContactModificationRun run in runs)
                run.RefreshGeometry();
        }

        /// <summary>Checks the authored rule array and this object's contact geometry.</summary>
        /// <param name="warning">Receives invalid settings or missing dependencies.</param>
        /// <returns>True when every modification can run on this object.</returns>
        public override bool TryValidate(out string warning)
        {
            return TryValidate(settings, out warning) && ValidateInput(settings.RequiresInput, Action, out warning);
        }

        /// <summary>Validates a detached proposal against the destination's existing collider hierarchy.</summary>
        /// <param name="configuration">Proposed shared modification references.</param>
        /// <param name="warning">Receives an invalid definition or unusable contact geometry.</param>
        /// <returns>True when every rule has valid data and compatible geometry.</returns>
        public bool TryValidate(ContactModificationSettings configuration, out string warning)
        {
            warning = "Modify By Contact requires an Object Item and complete modification settings.";
            ObjectItem item = GetComponent<ObjectItem>();
            if (item == null || configuration == null || !configuration.TryValidate(out warning))
                return false;
            if (configuration.ConsumesAny && !configuration.Price.TryValidate(gameObject, out warning))
                return false;
            if (configuration.ConsumesAny && configuration.ConsumeOn.Enabled
                && !configuration.ConsumeOn.Step.TryValidate(configuration.ConsumeOn.Resolve(gameObject), out warning))
                return false;
            if (configuration.ConsumesAny && configuration.ConsumeOn.Enabled && configuration.ConsumeOn.Resolve(gameObject) == null)
            {
                warning = "Consume On must select an existing Dialogue on this same object.";
                return false;
            }
            if (configuration.ScoopAnimation?.Motion is { Animate: true } batchMotion && !batchMotion.ValidateTarget(item, out warning))
                return false;
            // Collider discovery is limited to activation and explicit authoring checks.
            Collider[] colliders = GetComponentsInChildren<Collider>(true);
            foreach (ContactModificationDefinition definition in configuration.Modifications)
            {
                ContactPreparationSettings preparation = definition.Settings.Preparation;
                if (!preparation.AnimateOther && !preparation.ValidateTarget(item, out warning))
                    return false;
                bool found = false;
                foreach (Collider collider in colliders)
                    if (collider.GetComponentInParent<ObjectItem>(true) == item && ContactDetection.Configured(collider, definition.Settings.IncludeTriggers, item.transform))
                    {
                        found = true;
                        break;
                    }
                if (!found && (Application.isPlaying || GetComponent<ObjectAssemblyProduct>() == null))
                {
                    warning = "Add an enabled contact collider compatible with the trigger policy. Non-convex meshes require a static or kinematic body.";
                    return false;
                }
            }
            warning = string.Empty;
            return true;
        }

        #endregion
        #region Events

        /// <summary>Opens pricing before a consumption can deactivate its own collector or trigger despawn callbacks.</summary>
        /// <param name="victim">Reserved physical item proposed for consumption.</param>
        /// <param name="units">Positive logical units captured before deactivation.</param>
        internal void BeginPrice(ObjectItem victim, int units)
        {
            // Publish confirms whether consumption succeeded before any price reaches the ledger.
            price.Begin(victim, units);
        }

        /// <summary>Retains solver-confirmed impacts without executing effects inside physics callbacks.</summary>
        /// <param name="candidate">Other item identified by the collision.</param>
        /// <param name="surface">Exact collider owned by this modifier's item.</param>
        /// <param name="otherSurface">Exact counterpart collider that produced the impact.</param>
        internal void RecordImpact(ObjectItem candidate, Collider surface, Collider otherSurface)
        {
            // Disabled modifiers and paused gameplay cannot retain offerings for later activation.
            if (!ready || !isActiveAndEnabled || Time.timeScale <= 0f)
                return;
            foreach (ContactModificationRun run in runs)
                run.RecordImpact(candidate, surface, otherSurface);
        }

        /// <summary>Reports whether a consuming rule is still waiting for its selected local dialogue.</summary>
        /// <param name="rule">Rule being considered for contact activation.</param>
        /// <returns>True only for gated consumption before successful dialogue completion.</returns>
        internal bool AwaitsDialogue(ContactModificationRule rule)
        {
            return !consumeEnabled && consumeDialogue != null && (rule.Self.Consume || rule.Other.Consume);
        }

        /// <summary>Publishes a contact attempt without creating a receipt or completing an order.</summary>
        /// <param name="candidate">Offering refused until it is picked up and released again.</param>
        internal void ReportAwaitingContact(ObjectItem candidate)
        {
            // Repeated contact only publishes again when the player submits a new offering.
            if (!rejections.Reject(candidate))
                return;
            AwaitingContact = true;
            ContactRevision++;
        }

        /// <summary>Preserves dialogue-gated rejection across contact loss and modifier reactivation.</summary>
        /// <param name="candidate">Contact being considered for a consuming modification.</param>
        /// <param name="rule">Rule whose consumption policy determines whether rejection applies.</param>
        /// <returns>True while a previously rejected offering still requires a new pickup and release.</returns>
        internal bool RejectsConsumption(ObjectItem candidate, ContactModificationRule rule)
        {
            return (rule.Self.Consume || rule.Other.Consume) && rejections.Blocks(candidate);
        }

        /// <summary>Opens consumption only for completion of the exact selected dialogue.</summary>
        /// <param name="source">Interaction publishing its lifecycle event.</param>
        /// <param name="moment">Successful start or completion.</param>
        private void ObserveDialogue(ObjectInteraction source, InteractionMoment moment)
        {
            if (source != consumeDialogue || !settings.ConsumeOn.Step.Matches(source, moment) || consumeEnabled)
                return;
            consumeEnabled = true;
            AwaitingContact = false;
            ContactRevision++;
        }

        /// <summary>Offers confirmation only while an acquired modification is waiting.</summary>
        /// <returns>True when the local tool and lock policies allow confirmation.</returns>
        internal override bool CanRequest()
        {
            return ready && isActiveAndEnabled && !IsLocked && ToolAllowed && Array.Exists(runs, run => run.Waiting);
        }

        /// <summary>Confirms the first waiting modification in authored priority order.</summary>
        /// <returns>True when one process consumed the player's request.</returns>
        internal override bool Request()
        {
            if (!CanRequest())
                return false;
            foreach (ContactModificationRun run in runs)
                if (run.Confirm())
                    return true;
            return false;
        }

        /// <summary>Publishes a successful rule boundary with its exact receipt and temporary identity context.</summary>
        /// <param name="run">Independent rule publishing the event.</param>
        /// <param name="moment">Successful start or completion.</param>
        /// <param name="receipt">Consumed identity flags, or an empty array for non-consumption.</param>
        /// <param name="units">Number of logical units consumed by this completion.</param>
        /// <param name="ingredients">Captured assembly ingredient flags, or null for non-consumption events.</param>
        /// <param name="victim">Consumed item retaining its recipe price, or null for non-consumption events.</param>
        internal void Publish(ContactModificationRun run, InteractionMoment moment, ObjectFlag[] receipt, int units, ObjectFlag[] ingredients = null, ObjectItem victim = null)
        {
            signaling = run;
            consumedFlags = receipt;
            consumedIngredients = ingredients;
            ConsumedUnits = units;
            if (moment == InteractionMoment.Completed)
            {
                price.Confirm(victim, units);
                if (run.Settings.CookedSound)
                    StudioAudio.Play("sfx_foodcooked", transform);
            }
            if (units > 0)
            {
                AwaitingContact = false;
                ContactRevision++;
            }
            try
            {
                Signal(moment);
            }
            finally
            {
                signaling = null;
                consumedFlags = Array.Empty<ObjectFlag>();
                consumedIngredients = Array.Empty<ObjectFlag>();
                ConsumedUnits = 0;
                if (moment == InteractionMoment.Completed)
                    price.Commit();
            }
        }

        /// <summary>Applies a ticket's price to the same receipt that fulfilled it, before HUD settlement.</summary>
        /// <param name="order">Catalog entry whose open ticket accepted one consumed unit.</param>
        internal void OverrideConsumedPrice(OrderEntry order)
        {
            price.Override(order);
        }

        /// <summary>Matches only the victim of the completion currently being published.</summary>
        /// <param name="flags">Alternative identity flags required by an order or availability condition.</param>
        /// <returns>True when this successful consumption included any requested flag.</returns>
        internal bool ConsumedAny(ObjectFlag[] flags)
        {
            return ConsumedMatches(flags, false);
        }

        /// <summary>Checks this completion's receipt against one order's identity selection.</summary>
        /// <param name="flags">Flags identifying the requested item.</param>
        /// <param name="requireAll">Whether the same item must carry every selected flag.</param>
        /// <returns>True when the current receipt satisfies the requested identity.</returns>
        internal bool ConsumedMatches(ObjectFlag[] flags, bool requireAll)
        {
            // Cumulative receipts and later identity changes cannot satisfy this event's filter.
            if (flags == null || flags.Length == 0 || consumedFlags.Length == 0)
                return false;
            foreach (ObjectFlag flag in flags)
                if ((flag != null && Array.IndexOf(consumedFlags, flag) >= 0) != requireAll)
                    return !requireAll;
            return requireAll;
        }

        /// <summary>Checks both the consumed root identity and the actual recipe ingredients for one drawn candidate.</summary>
        /// <param name="candidate">Base or recipe-specific order drawn for this spawn.</param>
        /// <returns>True when this exact receipt satisfies every active order requirement.</returns>
        internal bool ConsumedMatches(OrderCandidate candidate)
        {
            return ConsumedUnits > 0 && ConsumedMatches(candidate.Entry.Flags, candidate.Entry.RequireAllFlags)
                && candidate.MatchesRecipe(consumedIngredients);
        }

        /// <summary>Compares a pending recipe with the ingredients recorded before consumption.</summary>
        /// <param name="candidate">Pending order and its selected variants.</param>
        /// <returns>The number of requested ingredient flags present in the receipt.</returns>
        internal int ConsumedIngredientOverlap(OrderCandidate candidate)
        {
            return candidate.IngredientOverlap(consumedIngredients);
        }


        /// <summary>Keeps this interaction's identity change scoped to the rule that published it.</summary>
        /// <param name="moment">Successful event being published.</param>
        protected override void ApplyIdentityChange(InteractionMoment moment)
        {
            if (signaling == null || !signaling.Settings.WhileContact)
                base.ApplyIdentityChange(moment);
            else if (FlagChange.Enabled && FlagChange.Moment == moment && Item != null)
                Item.Identity.SetTemporary(signaling, FlagChange.Flag, FlagChange.Operation);
        }

        #endregion
        #endregion
    }
}
