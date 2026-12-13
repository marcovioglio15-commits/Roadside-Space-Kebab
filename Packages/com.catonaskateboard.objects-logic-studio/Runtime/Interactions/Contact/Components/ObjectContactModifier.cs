using System;
using CatOnASkateboard.AudioStudio;
using CatOnASkateboard.StudioIdentity;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Runs this object's contact rules and publishes their effects, receipts and payouts.</summary>
    [DefaultExecutionOrder(200)]
    [DisallowMultipleComponent]
    [AddComponentMenu("Objects Logic Studio/Modify By Contact")]
    public sealed class ObjectContactModifier : ObjectRequestedInteraction
    {
        #region Fields

        [Header("Modify By Contact")]
        [Tooltip("Rules checked from top to bottom. Each has its own contact timer and effects.")]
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

        /// <summary>Contact rules and their shared settings.</summary>
        public ContactModificationSettings Settings => settings;
        /// <summary>Whether a rule needs a confirmation button after snapping or docking.</summary>
        public override bool UsesInput => settings.RequiresInput;
        /// <summary>Shared confirmation targeting for this object's modifications.</summary>
        public override TransferTargetSettings Target => settings.Target;
        /// <summary>Units consumed by the completion currently being published.</summary>
        internal int ConsumedUnits { get; private set; }
        /// <summary>Rule that is currently publishing a signal.</summary>
        internal ContactModificationRun SignalingRun => signaling;
        /// <summary>Contact magnets shared by the modifier's rules.</summary>
        internal ContactMagnetRun Magnets => magnets;
        /// <summary>Current rule duration for VFX, or the shortest rule duration outside a signal.</summary>
        internal override float VfxDuration => signaling != null ? signaling.Settings.Duration : settings.MinimumDuration;
        /// <summary>Whether any rule still owns an active transition.</summary>
        internal override bool VfxRunning => IsModifying || IsPaused;
        /// <summary>Whether the active transition is temporarily paused.</summary>
        internal override bool VfxPaused => IsPaused;
        /// <summary>Whether any rule is actively modifying a participant.</summary>
        public bool IsModifying => Array.Exists(runs, run => run != null && run.IsRunning);
        /// <summary>Whether a rule is paused and can resume.</summary>
        public bool IsPaused => Array.Exists(runs, run => run != null && run.IsPaused);
        /// <summary>Interaction type used by the workspace and action router.</summary>
        public override ExtendedInteractionKind Kind => ExtendedInteractionKind.ModifyByContact;
        /// <summary>Counter for refused offerings, gate changes and successful consumptions.</summary>
        internal int ContactRevision { get; private set; }
        /// <summary>Whether the modifier is reporting a contact refused by the dialogue gate.</summary>
        internal bool AwaitingContact { get; private set; }
        /// <summary>Raised when an immediate or deferred payout reaches the HUD.</summary>
        internal event Action PriceCollected;

        #endregion
        #region Methods
        #region Lifecycle

        /// <summary>Notifies payout listeners, such as the collection animation.</summary>
        internal void NotifyPriceCollected()
        {
            PriceCollected?.Invoke();
        }

        /// <summary>Loads the rules when this interaction becomes active during play.</summary>
        protected override void OnEnable()
        {
            if (InteractionRuntimeState.IsStaging)
                return;
            if (Application.isPlaying)
                Initialize();
        }

        /// <summary>Initializes active modifiers at Play Mode entry, including when scene reload is off.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Rebuild()
        {
            foreach (ObjectContactModifier modifier in FindObjectsByType<ObjectContactModifier>())
                if (modifier.isActiveAndEnabled)
                    modifier.Initialize();
        }

        /// <summary>Checks the modifier and prepares rules, magnets, pricing and the dialogue gate.</summary>
        private void Initialize()
        {
            OnDisable();
            ready = TryValidate(out string warning);
            if (!ready)
            {
                Debug.LogWarning(warning, this);
                return;
            }
            // Reset the dialogue and rejection history when the item begins a new spawn.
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
            // Give each rule its own Unity object to own reservations and temporary flags.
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

        /// <summary>Moves magnets, updates active rules and plays their process sounds after carry motion.</summary>
        private void LateUpdate()
        {
            if (!ready)
                return;
            // Move docked items before the rules check their contacts.
            magnets.Tick(Time.deltaTime);
            bool audible = false;
            bool heating = false;
            // Stop the update if a rule callback disables the modifier.
            for (int index = 0; index < runs.Length && isActiveAndEnabled; index++)
            {
                runs[index].Tick();
                audible = audible || settings.FryingSound && runs[index].IsAudible;
                heating = heating || settings.OvenSound && runs[index].IsProcessing;
            }
            frying.Tick(isActiveAndEnabled && audible, "sfx_frying", transform);
            oven.Tick(isActiveAndEnabled && heating, "sfx_ovenON", transform);
            // Apply queued component edits after stepping all rules.
            InteractionRuntimeState.Flush();
        }

        /// <summary>Stops audio and releases rules and magnets when the interaction is disabled.</summary>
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
            // Settle prices only when the spawn ends. Temporary suspension keeps the visit open.
            if (!gameObject.activeInHierarchy && Item != null && !Item.Spawn.Isavailable)
                price.EndLifetime();
            ready = false;
        }

        /// <summary>Settles pending prices and releases rule objects when destroyed.</summary>
        private void OnDestroy()
        {
            price.EndLifetime();
            DisposeRuns();
        }

        /// <summary>Ends pricing for all collectors under a despawning root, including disabled ones.</summary>
        /// <param name="root">Visitor or physical root whose current lifetime is ending.</param>
        internal static void EndPrices(GameObject root)
        {
            foreach (ObjectContactModifier modifier in root.GetComponentsInChildren<ObjectContactModifier>(true))
                modifier.price.EndLifetime();
        }

        /// <summary>Ends each rule's hold on an item leaving the magnet.</summary>
        /// <param name="item">Participant leaving its magnet.</param>
        internal void ReleaseMagnetContact(ObjectItem item)
        {
            foreach (ContactModificationRun run in runs)
                if (run != null)
                    run.ReleaseMagnetContact(item);
        }

        /// <summary>Disables and destroys the objects that own rule reservations.</summary>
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

        /// <summary>Reloads the collider shapes after assembly changes the item's geometry.</summary>
        internal void RefreshGeometry()
        {
            // Start the rules again if assembly provided the shapes missing at activation.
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

        /// <summary>Checks the applied rules, collider setup and required input.</summary>
        /// <param name="warning">Receives invalid settings or missing dependencies.</param>
        /// <returns>True when every modification can run on this object.</returns>
        public override bool TryValidate(out string warning)
        {
            return TryValidate(settings, out warning) && ValidateInput(settings.RequiresInput, Action, out warning);
        }

        /// <summary>Checks the supplied rules against this object's dialogues, transforms and colliders.</summary>
        /// <param name="configuration">Modifier settings to check.</param>
        /// <param name="warning">Receives the first rule setting or local dependency to fix.</param>
        /// <returns>True when every rule has valid data and compatible geometry.</returns>
        public bool TryValidate(ContactModificationSettings configuration, out string warning)
        {
            warning = "Modify By Contact requires an Object Item and complete modification settings.";
            ObjectItem item = GetComponent<ObjectItem>();
            if (item == null || configuration == null || !configuration.TryValidate(out warning))
                return false;
            bool consumes = configuration.ConsumesAny;
            if (consumes && !configuration.Price.TryValidate(gameObject, out warning))
                return false;
            if (consumes && configuration.ConsumeOn.Enabled)
            {
                ObjectDialogue dialogue = configuration.ConsumeOn.Resolve(gameObject);
                warning = "Choose a local dialogue and a valid completion in Consume On.";
                if (dialogue == null || configuration.ConsumeOn.Step == null
                    || !configuration.ConsumeOn.Step.TryValidate(dialogue, out warning))
                    return false;
            }
            if (configuration.ScoopAnimation?.Motion is { Animate: true } batchMotion && !batchMotion.ValidateTarget(item, out warning))
                return false;
            // Every rule needs usable item colliders for its own trigger setting.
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

        /// <summary>Starts the price receipt while the consumed item and its settings are still available.</summary>
        /// <param name="victim">Reserved item about to be consumed.</param>
        /// <param name="units">Number of units proposed for consumption.</param>
        internal void BeginPrice(ObjectItem victim, int units)
        {
            price.Begin(victim, units);
        }

        /// <summary>Queues a physics contact for eligible rules to process on update.</summary>
        /// <param name="candidate">Other item identified by the collision.</param>
        /// <param name="surface">Exact collider owned by this modifier's item.</param>
        /// <param name="otherSurface">Exact counterpart collider that produced the impact.</param>
        internal void RecordImpact(ObjectItem candidate, Collider surface, Collider otherSurface)
        {
            // Accept hits only while the modifier is active and gameplay is running.
            if (!ready || !isActiveAndEnabled || Time.timeScale <= 0f)
                return;
            foreach (ContactModificationRun run in runs)
                run.RecordImpact(candidate, surface, otherSurface);
        }

        /// <summary>Checks whether the dialogue gate still blocks this consuming rule.</summary>
        /// <param name="rule">Rule being considered for contact activation.</param>
        /// <returns>True only for gated consumption before successful dialogue completion.</returns>
        internal bool AwaitsDialogue(ContactModificationRule rule)
        {
            return !consumeEnabled && consumeDialogue != null && (rule.Self.Consume || rule.Other.Consume);
        }

        /// <summary>Records a refused offering for dialogue without finishing a delivery.</summary>
        /// <param name="candidate">Offering refused until it is picked up and released again.</param>
        internal void ReportAwaitingContact(ObjectItem candidate)
        {
            // Report the same item again only after another pickup.
            if (!rejections.Reject(candidate))
                return;
            AwaitingContact = true;
            ContactRevision++;
        }

        /// <summary>Checks whether the player still needs to offer a refused item again.</summary>
        /// <param name="candidate">Contact being considered for a consuming modification.</param>
        /// <param name="rule">Rule whose consumption policy determines whether rejection applies.</param>
        /// <returns>True while a previously rejected offering still requires a new pickup and release.</returns>
        internal bool RejectsConsumption(ObjectItem candidate, ContactModificationRule rule)
        {
            return (rule.Self.Consume || rule.Other.Consume) && rejections.Blocks(candidate);
        }

        /// <summary>Opens consumption when the selected dialogue or checkpoint completes.</summary>
        /// <param name="source">Interaction publishing its lifecycle event.</param>
        /// <param name="moment">Signal reported by the interaction.</param>
        private void ObserveDialogue(ObjectInteraction source, InteractionMoment moment)
        {
            if (source != consumeDialogue || !settings.ConsumeOn.Step.Matches(source, moment) || consumeEnabled)
                return;
            consumeEnabled = true;
            AwaitingContact = false;
            ContactRevision++;
        }

        /// <summary>Checks whether a waiting rule can use the confirmation button.</summary>
        /// <returns>True when the local tool and lock policies allow confirmation.</returns>
        internal override bool CanRequest()
        {
            return ready && isActiveAndEnabled && !IsLocked && ToolAllowed && Array.Exists(runs, run => run.Waiting);
        }

        /// <summary>Confirms the first waiting rule in list order.</summary>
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

        /// <summary>Publishes a rule signal with its receipt and settles prices after listeners finish.</summary>
        /// <param name="run">Independent rule publishing the event.</param>
        /// <param name="moment">Start or completion to publish.</param>
        /// <param name="receipt">Consumed identity flags, or an empty array for non-consumption.</param>
        /// <param name="units">Number of logical units consumed by this completion.</param>
        /// <param name="ingredients">Captured assembly ingredient flags, or null for non-consumption events.</param>
        /// <param name="victim">Consumed item retaining its recipe price, or null for non-consumption events.</param>
        internal void Publish(ContactModificationRun run, InteractionMoment moment, ObjectFlag[] receipt, int units, ObjectFlag[] ingredients = null, ObjectItem victim = null)
        {
            // Expose the exact rule and receipt only while listeners handle this signal.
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

        /// <summary>Lets a matched order replace one portion's price before the receipt settles.</summary>
        /// <param name="order">Catalog entry whose open ticket accepted one consumed unit.</param>
        internal void OverrideConsumedPrice(OrderEntry order)
        {
            price.Override(order);
        }

        /// <summary>Checks whether the current receipt contains any of the requested identity flags.</summary>
        /// <param name="flags">Alternative identity flags required by an order or availability condition.</param>
        /// <returns>True when this successful consumption included any requested flag.</returns>
        internal bool ConsumedAny(ObjectFlag[] flags)
        {
            return ConsumedMatches(flags, false);
        }

        /// <summary>Matches requested flags against the current receipt.</summary>
        /// <param name="flags">Flags identifying the requested item.</param>
        /// <param name="requireAll">Whether the same item must carry every selected flag.</param>
        /// <returns>True when the current receipt satisfies the requested identity.</returns>
        internal bool ConsumedMatches(ObjectFlag[] flags, bool requireAll)
        {
            // Use the flags captured at consumption so later changes do not affect this delivery.
            if (flags == null || flags.Length == 0 || consumedFlags.Length == 0)
                return false;
            foreach (ObjectFlag flag in flags)
                if ((flag != null && Array.IndexOf(consumedFlags, flag) >= 0) != requireAll)
                    return !requireAll;
            return requireAll;
        }

        /// <summary>Checks the current receipt's item flags and ingredients against one order.</summary>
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


        /// <summary>Applies the modifier's flag change under the current rule for While Contact effects.</summary>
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
