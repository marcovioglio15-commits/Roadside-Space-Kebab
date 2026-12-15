using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Runs the dialogue tree chosen for this spawn and shows its pages on the shared HUD.</summary>
    [AddComponentMenu("Objects Logic Studio/Dialogue")]
    public sealed class ObjectDialogue : ObjectExtendedInteraction
    {
        #region Serialized Fields

        [Header("Dialogue")]
        [Tooltip("Dialogue trees and defaults for range, controls, replay and audio.")]
        [SerializeField]
        private DialogueSettings settings = new DialogueSettings();
        [Header("Input")]
        [Tooltip("Button used by Input Action triggers that leave their own action empty.")]
        [SerializeField]
        private InputActionReference startAction;
        [Tooltip("Button that finishes typing, changes page or closes the last page.")]
        [SerializeField]
        private InputActionReference advanceAction;

        #endregion

        #region Stored Progress

        /// <summary>Stores dialogue progress while a container holds the item.</summary>
        internal readonly struct StoredProgress
        {
            internal readonly DialogueSession Session;
            internal readonly bool Armed;
            internal readonly bool Available;
            internal readonly DialoguePolicy Presentation;

            /// <summary>Saves the dialogue state after it has handled interruption.</summary>
            /// <param name="dialogue">Dialogue entering storage.</param>
            internal StoredProgress(ObjectDialogue dialogue)
            {
                Session = dialogue.session;
                Armed = dialogue.armed;
                Available = dialogue.available;
                Presentation = dialogue.Presentation;
            }
        }

        #endregion

        #region State

        private readonly List<int> eligible = new List<int>();
        private readonly List<int> interruptionEligible = new List<int>();
        private readonly DialogueConsumptionEvents consumption = new DialogueConsumptionEvents();
        private readonly DialogueContactEvents contacts = new DialogueContactEvents();
        private readonly DialogueAudioRun audio = new DialogueAudioRun();
        private readonly DialoguePolicyCache policies = new DialoguePolicyCache();
        internal readonly DialogueSightGeometry SightGeometry = new DialogueSightGeometry();
        private ObjectAvailableOrders orders;
        private ObjectContactModifier contact;
        private DialogueSession session;
        private DialogueTree content;
        private DialoguePolicy presentation;
        private DialogueNode interruptionTarget;
        private DialogueHud hud;
        private int generation = -1;
        private int pending = -1;
        private bool armed = true;
        private bool available;
        private bool awaitingSight;
        private bool arrivalOnly;
        private bool arrivalPending;
        private bool arrivalSession;
        private bool arrivalInterruptionUsed;

        #endregion

        #region Properties

        /// <summary>Dialogue trees and default settings saved on this card.</summary>
        public DialogueSettings Settings => settings;
        /// <summary>Settings for the requested or active block.</summary>
        internal DialoguePolicy Presentation => presentation ?? settings;
        /// <summary>Settings for the entry that can interrupt the active dialogue.</summary>
        internal DialoguePolicy InterruptionPresentation => policies.Resolve(interruptionTarget);
        /// <summary>Trigger for the selected route, resumed page or waiting row.</summary>
        private DialogueTriggerPreset RequestTrigger => interruptionTarget != null ? interruptionTarget.Entries[pending].Trigger
            : session.RouteRow?.Trigger ?? (available ? session.ActivationTrigger : session.RequestBlock.Entries[pending].Trigger);
        /// <summary>True while Day Flow arrival rules can skip normal range and sight checks.</summary>
        private bool ArrivalContext => (arrivalSession || arrivalPending && session.Block.Type != DialogueBlockType.Interruption)
            && (string.IsNullOrEmpty(content.ArrivalBlock)
            || (session.Route ?? session.Block).Id == content.ArrivalBlock);
        /// <summary>Default button for Input Action triggers.</summary>
        public InputActionReference StartAction => startAction;
        /// <summary>Button that advances the current page.</summary>
        public InputActionReference AdvanceAction => advanceAction;
        /// <summary>True while this card owns the active page.</summary>
        public bool IsSpeaking { get; private set; }
        /// <summary>Spawn number shared with Available Orders, starting at one.</summary>
        public int SpawnIndex { get; private set; }
        /// <summary>ID of the block the session has reached.</summary>
        public string CurrentBlock => session?.Block.Id;
        /// <summary>ID of the active row, if one has started.</summary>
        public string CurrentEntry => session?.Row?.Id;
        /// <summary>ID of the finished block while listeners handle Progressed.</summary>
        public string CompletedBlock { get; private set; }
        /// <summary>ID of the finished row while listeners handle Progressed.</summary>
        public string CompletedEntry { get; private set; }
        /// <summary>True when the selected tree and its controls have passed validation.</summary>
        internal bool Ready { get; private set; }
        /// <summary>True when this visitor waits for Day Flow before opening its first dialogue.</summary>
        internal bool ArrivalOnly => arrivalOnly;
        /// <summary>Input selected for the pending row, or null for an automatic trigger.</summary>
        internal InputActionReference RequestedAction => pending >= 0 && RequestTrigger.Type == DialogueTrigger.InputAction
            && (interruptionTarget != null || !arrivalPending || !ArrivalContext) ? DialogueInputBindings.Resolve(RequestTrigger, startAction) : null;
        /// <summary>Card kind used by the workspace and runtime settings.</summary>
        public override ExtendedInteractionKind Kind => ExtendedInteractionKind.Dialogue;

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Prepares this object's dialogue and registers it with the driver.</summary>
        private void OnEnable()
        {
            if (InteractionRuntimeState.IsStaging)
                return;
            Initialize();
            DialogueRegistry.Register(this);
        }

        /// <summary>Closes this card's page before unregistering the card.</summary>
        private void OnDisable()
        {
            if (InteractionRuntimeState.IsStaging)
                return;
            Interrupt();
            contacts.Configure(null, null);
            DialogueRegistry.Unregister(this);
        }

        /// <summary>Resets the conversation and loads the tree for this spawn.</summary>
        internal void Initialize()
        {
            if (IsSpeaking && hud != null)
                hud.Hide();
            hud = null;
            presentation = settings;
            IsSpeaking = available = awaitingSight = false;
            armed = true;
            pending = -1;
            interruptionTarget = null;
            consumption.Reset();
            // Find the local cards and colliders before checking trigger settings.
            orders = GetComponent<ObjectAvailableOrders>();
            contact = GetComponent<ObjectContactModifier>();
            audio.Stop();
            SightGeometry.Bind(transform);
            PrepareSpawn();
            Ready = TryValidate(out string warning);
            policies.Configure(Ready ? content : null, settings);
            session = Ready ? new DialogueSession(content, Item, contact) : null;
            contacts.Configure(Item, Ready ? content : null);
            if (!Ready)
                Debug.LogWarning("Dialogue '" + InteractionName + "': " + warning, this);
        }

        /// <summary>Selects the dialogue tree once for this prefab spawn.</summary>
        internal void PrepareSpawn()
        {
            if (Item == null)
                return;
            Item.PrepareSpawn(ObjectSpawnHistory.Source, ObjectSpawnHistory.Occurrence);
            if (generation == ObjectSpawnHistory.Generation && SpawnIndex == Item.Spawn.Index && content != null)
                return;
            generation = ObjectSpawnHistory.Generation;
            SpawnIndex = Item.Spawn.Index;
            content = settings?.ResolveTree(SpawnIndex);
        }

        #endregion

        #region Validation And Input

        /// <summary>Assigns actions before a runtime change enables this card.</summary>
        /// <param name="start">Default activation Button.</param>
        /// <param name="advance">Page advance Button.</param>
        internal void BindActions(InputActionReference start, InputActionReference advance)
        {
            startAction = start;
            advanceAction = advance;
        }

        /// <summary>Checks changed settings and keeps the current page when it uses the same tree.</summary>
        internal void RefreshRuntime()
        {
            DialogueTree next = settings?.ResolveTree(SpawnIndex);
            bool valid = TryValidate(out string warning);
            if (next != content)
            {
                Interrupt();
                content = next;
                session = null;
                available = false;
                armed = true;
            }
            Ready = valid;
            if (Ready)
                session ??= new DialogueSession(content, Item, contact);
            // Refresh block settings even if the current page can stay open.
            policies.Configure(Ready ? content : null, settings);
            SetPresentation(policies.Resolve(session?.RequestBlock));
            if (!Ready)
                Debug.LogWarning(warning, this);
            consumption.Reset();
            contacts.Configure(Item, Ready && isActiveAndEnabled ? content : null);
            DialogueRegistry.Invalidate();
        }

        /// <summary>Checks the saved tree settings and buttons for this object.</summary>
        /// <param name="warning">First setting to fix, or an empty string when valid.</param>
        /// <returns>True if the observer can use the card.</returns>
        public override bool TryValidate(out string warning)
        {
            return TryValidate(settings, startAction, advanceAction, out warning);
        }

        /// <summary>Checks the draft's tree and buttons before Apply or a runtime change.</summary>
        /// <param name="configuration">Trees and settings to check.</param>
        /// <param name="start">Default trigger action.</param>
        /// <param name="advance">Page advance action.</param>
        /// <param name="warning">First invalid tree or missing action.</param>
        /// <returns>True if every tree can run with these buttons.</returns>
        public bool TryValidate(DialogueSettings configuration, InputActionReference start, InputActionReference advance, out string warning)
        {
            return DialogueInputBindings.Validate(gameObject, configuration, start, advance, arrivalOnly, out warning);
        }

        /// <summary>Binds the active tree's start actions when the driver's input changes.</summary>
        /// <param name="router">Observer's input router.</param>
        /// <param name="buttons">Lookup to fill with this dialogue's buttons.</param>
        internal void BindStarts(InteractionInputRouter router, Dictionary<InputActionReference, InteractionButton> buttons)
        {
            DialogueInputBindings.Bind(content, startAction, router, buttons);
        }

        #endregion

        #region Eligibility

        /// <summary>Finds the rows that can open a page for the current event.</summary>
        /// <param name="player">Player used for the range check.</param>
        /// <param name="buttons">Start buttons bound for this tree.</param>
        /// <param name="input">Router that checks button and tool input.</param>
        /// <param name="observer">Observer used for sight checks on routes, when supplied.</param>
        /// <param name="visibility">Observer's saved sight results.</param>
        /// <returns>True if there is a row this card can open.</returns>
        internal bool CanStart(Transform player, Dictionary<InputActionReference, InteractionButton> buttons, InteractionInputRouter input,
            HoverObserver observer = null, DialogueVisibility visibility = null)
        {
            if (!Ready || session == null || IsSpeaking || !Available(InteractionChannels.Dialogue)
                || arrivalOnly && !arrivalSession && !arrivalPending)
                return false;
            // Leaving the range releases proximity triggers for the next visit.
            float distance = (transform.position - player.position).sqrMagnitude;
            if (distance > Presentation.ExitDistanceSquared())
            {
                session.ProximityUsed.Clear();
                if (Presentation.ReplayOnReturn)
                    armed = true;
            }
            eligible.Clear();
            consumption.Refresh(content, Item, contact, orders);
            session.Route = null;
            session.RouteRow = null;
            if (FindInterruption(distance, buttons, input, observer, visibility))
            {
                SetPresentation(InterruptionPresentation);
                return true;
            }
            DialogueNode block = session.RequestBlock;
            bool routed = block.Type == DialogueBlockType.Routing && !available;
            if (routed && !SelectRoute(block, distance, buttons, input, observer, visibility))
                return false;
            block = session.RequestBlock;
            SetPresentation(policies.Resolve(block));
            // A routed block picks its own row after the route has accepted the event.
            for (int index = 0; index < block.Entries.Length; index++)
                if ((session.Row == null || block.Entries[index] == session.Row)
                    && (block.Selection != DialogueSelection.WeightedRandom || block.Entries[index].Weight > 0f)
                    && Matches(block.Entries[index], Presentation, distance, buttons, input, !routed))
                    eligible.Add(index);
            return eligible.Count > 0;
        }

        /// <summary>Checks linked interruptions while a page owns the HUD.</summary>
        /// <param name="player">Player used for the range check.</param>
        /// <param name="buttons">Start buttons bound for this tree.</param>
        /// <param name="input">Router that checks button and tool input.</param>
        /// <param name="observer">Observer used for the candidate's sight check.</param>
        /// <param name="visibility">Shared sight cache.</param>
        /// <returns>True if an interruption can replace the visible page.</returns>
        internal bool CanInterrupt(Transform player, Dictionary<InputActionReference, InteractionButton> buttons,
            InteractionInputRouter input, HoverObserver observer, DialogueVisibility visibility)
        {
            if (session.Block.Interruptions is not { Length: > 0 } && policies.AlwaysInterruptions.Count == 0)
                return false;
            eligible.Clear();
            consumption.Refresh(content, Item, contact, orders);
            return FindInterruption((transform.position - player.position).sqrMagnitude, buttons, input, observer, visibility);
        }

        /// <summary>Finds the highest-priority linked or tree-wide interruption with a matching trigger.</summary>
        /// <param name="distance">Squared player distance.</param>
        /// <param name="buttons">Start buttons bound for this tree.</param>
        /// <param name="input">Router that checks button and tool input.</param>
        /// <param name="observer">Observer used for the candidate's sight check.</param>
        /// <param name="visibility">Shared sight cache.</param>
        /// <returns>True if the session can change to an interruption block.</returns>
        private bool FindInterruption(float distance, Dictionary<InputActionReference, InteractionButton> buttons,
            InteractionInputRouter input, HoverObserver observer, DialogueVisibility visibility)
        {
            interruptionTarget = null;
            if (session.Completed)
                return false;
            int priority = int.MinValue;
            if (session.Block.Interruptions != null)
                foreach (DialogueInterruptionLink link in session.Block.Interruptions)
                {
                    DialogueNode target = session.Find(link.Target);
                    if (!target.IsGlobalInterruption)
                        ConsiderInterruption(target, distance, buttons, input, observer, visibility, ref priority);
                }
            // Explicit links win ties. Tree-wide interruptions follow their saved block order.
            IReadOnlyList<DialogueNode> always = policies.AlwaysInterruptions;
            for (int index = 0; index < always.Count; index++)
            {
                DialogueNode target = always[index];
                if (target != session.Block)
                    ConsiderInterruption(target, distance, buttons, input, observer, visibility, ref priority);
            }
            return interruptionTarget != null;
        }

        /// <summary>Replaces the current candidate if this interruption is eligible and has a higher priority.</summary>
        /// <param name="target">Interruption being checked.</param>
        /// <param name="distance">Squared player distance.</param>
        /// <param name="buttons">Start buttons bound for this tree.</param>
        /// <param name="input">Router that checks button and tool input.</param>
        /// <param name="observer">Observer used for the candidate's sight check.</param>
        /// <param name="visibility">Shared sight cache.</param>
        /// <param name="priority">Priority of the current best candidate.</param>
        private void ConsiderInterruption(DialogueNode target, float distance, Dictionary<InputActionReference, InteractionButton> buttons,
            InteractionInputRouter input, HoverObserver observer, DialogueVisibility visibility, ref int priority)
        {
            DialoguePolicy policy = policies.Resolve(target);
            if (interruptionTarget != null && policy.Priority <= priority
                || !session.Interruptions.CanStart(session.Block, target, policy, Time.timeAsDouble))
                return;
            interruptionEligible.Clear();
            for (int index = 0; index < target.Entries.Length; index++)
                if ((target.Selection != DialogueSelection.WeightedRandom || target.Entries[index].Weight > 0f)
                    && Matches(target.Entries[index], policy, distance, buttons, input, false, target))
                    interruptionEligible.Add(index);
            if (interruptionEligible.Count == 0 || observer != null && (InteractionProjectileInput.CursorUse
                || !InteractionProjectileInput.PhysicalImpact && policy.RequireSightToStart)
                && !visibility.HasSight(observer, this, policy.ObstacleMask))
                return;
            interruptionTarget = target;
            priority = policy.Priority;
            eligible.Clear();
            eligible.AddRange(interruptionEligible);
        }

        /// <summary>Chooses a matching route by destination priority before showing a page.</summary>
        /// <param name="router">Block with the trigger links to check.</param>
        /// <param name="distance">Squared player distance.</param>
        /// <param name="buttons">Resolved activation buttons.</param>
        /// <param name="input">Router that checks button and tool input.</param>
        /// <param name="observer">Current view, when supplied by the dialogue driver.</param>
        /// <param name="visibility">Shared visibility cache.</param>
        /// <returns>True if a route leads to an eligible block.</returns>
        private bool SelectRoute(DialogueNode router, float distance, Dictionary<InputActionReference, InteractionButton> buttons,
            InteractionInputRouter input, HoverObserver observer, DialogueVisibility visibility)
        {
            DialoguePolicy selected = null;
            DialogueNode selectedBlock = null;
            DialogueRow selectedRow = null;
            // The first eligible link wins when two destinations share a priority.
            foreach (DialogueRow route in router.Entries)
            {
                DialogueNode target = session.Find(route.Next);
                DialoguePolicy policy = policies.Resolve(target);
                session.Route = target;
                if (selected != null && selected.Priority >= policy.Priority || !Matches(route, policy, distance, buttons, input, true))
                    continue;
                SetPresentation(policy);
                if (observer != null && !CanPresent(observer, visibility, false))
                    continue;
                selected = policy;
                selectedBlock = target;
                selectedRow = route;
            }
            session.Route = selectedBlock;
            session.RouteRow = selectedRow;
            SetPresentation(selected ?? settings);
            return selected != null;
        }

        /// <summary>Switches block settings and clears the old sight requirement when they change.</summary>
        /// <param name="policy">Settings for the current block.</param>
        private void SetPresentation(DialoguePolicy policy)
        {
            if (presentation != policy)
                awaitingSight = false;
            presentation = policy;
        }

        /// <summary>Checks if the current range, event and replay state allow this row.</summary>
        /// <param name="row">Entry or routing link to check.</param>
        /// <param name="policy">Settings for the block this row opens.</param>
        /// <param name="distance">Squared player distance.</param>
        /// <param name="buttons">Resolved input buttons.</param>
        /// <param name="input">Router that checks if a button was pressed.</param>
        /// <param name="replay">True to check whether the tree is allowed to start again.</param>
        /// <param name="interruption">Interruption block checking for its own event, if present.</param>
        /// <returns>True when this row can accept the current event.</returns>
        private bool Matches(DialogueRow row, DialoguePolicy policy, float distance,
            Dictionary<InputActionReference, InteractionButton> buttons, InteractionInputRouter input, bool replay, DialogueNode interruption = null)
        {
            DialogueTriggerPreset trigger = row.Trigger;
            if (InteractionProjectileInput.Active && (replay || interruption != null) && trigger.Type != DialogueTrigger.InputAction)
                return false;
            if (distance > policy.ExitDistanceSquared(trigger))
                session.ProximityUsed.Remove(row.Id);
            bool arrival = interruption == null ? ArrivalContext : trigger.Type == DialogueTrigger.SpawnArrival
                && (session.ArrivalInterruptions || arrivalPending && !arrivalInterruptionUsed
                    && session.Block.Type != DialogueBlockType.Interruption);
            if (!arrival && !InteractionProjectileInput.IgnoreRange && distance > policy.StartDistanceSquared(trigger))
                return false;
            // Arrivals and resumed pages can reuse a row without a fresh trigger.
            bool matches = interruption == null && (available && row == session.Row
                || arrivalPending && arrival && trigger.Type is not (DialogueTrigger.Ejection or DialogueTrigger.Contact))
                || (trigger.Type switch
            {
                DialogueTrigger.InputAction => DialogueInputBindings.Resolve(trigger, startAction) is InputActionReference action
                    && buttons.TryGetValue(action, out InteractionButton button) && input.Read(this, button) != null,
                DialogueTrigger.Proximity => !session.ProximityUsed.Contains(row.Id),
                DialogueTrigger.Consumption => consumption.Contains(trigger) && session.HasConsumption(trigger.Consumption, Item, contact, orders,
                    session.Completed && armed && policy.ReplayOnReturn),
                DialogueTrigger.Ejection => session.HasEjection(Item),
                DialogueTrigger.Contact => contacts.Has(trigger, interruption != null),
                DialogueTrigger.SpawnArrival => interruption != null && arrival && interruption != session.Block,
                DialogueTrigger.OnEnter => interruption == null || session.EnterInterruptions && interruption != session.Block,
                _ => false
            });
            return matches && (!replay || !session.Completed || armed
                || trigger.Type is DialogueTrigger.Consumption or DialogueTrigger.Ejection or DialogueTrigger.Contact
                || policy.ReplayOnInput && trigger.Type == DialogueTrigger.InputAction);
        }
        /// <summary>Checks that the player is still in range and the card still owns a usable HUD.</summary>
        /// <param name="player">Player used for the exit distance.</param>
        /// <returns>True if the page can stay open.</returns>
        internal bool CanContinue(Transform player)
        {
            return Available(InteractionChannels.Dialogue) && hud != null && hud.Ready
                && (ArrivalContext || session.IgnoreExitRange
                    || (transform.position - player.position).sqrMagnitude <= Presentation.ExitDistanceSquared(session.Row.Trigger));
        }

        /// <summary>Checks cursor sight before opening or keeping a page on screen.</summary>
        /// <param name="observer">Current player and camera context.</param>
        /// <param name="visibility">Observer-owned sight cache.</param>
        /// <param name="continuing">Whether a page is already visible.</param>
        /// <returns>True if this page can be shown under the current sight rules.</returns>
        internal bool CanPresent(HoverObserver observer, DialogueVisibility visibility, bool continuing)
        {
            if (!continuing && interruptionTarget != null)
                return true; // FindInterruption checked the candidate's sight before selecting it.
            if (InteractionProjectileInput.CursorUse)
                return visibility.HasSight(observer, this, Presentation.ObstacleMask);
            // Arrival and physical impacts can open pages without a centered cursor hit.
            if (ArrivalContext || InteractionProjectileInput.PhysicalImpact || continuing && session.ProjectileStarted
                || (continuing ? !Presentation.HideWhenSightLost : !Presentation.RequireSightToStart && !awaitingSight))
                return true;
            bool visible = visibility.HasSight(observer, this, Presentation.ObstacleMask);
            if (visible || continuing)
                awaitingSight = !visible;
            return visible;
        }

        /// <summary>Checks any extra sight requirement for the advance button.</summary>
        /// <param name="observer">Current player and camera.</param>
        /// <param name="visibility">Shared sight query cache.</param>
        /// <returns>True when the advance press is accepted.</returns>
        internal bool CanAdvance(HoverObserver observer, DialogueVisibility visibility)
        {
            return ArrivalContext || InteractionProjectileInput.Active || !Presentation.RequireSightToContinue
                || visibility.HasSight(observer, this, Presentation.ObstacleMask);
        }

        #endregion

        #region Flow

        /// <summary>Sets the voice count for a new, resumed or instantly revealed page.</summary>
        /// <param name="characters">Characters already printed without requesting new speech.</param>
        internal void ResetCharacterVoice(int characters)
        {
            audio.ResetCharacters(characters);
        }

        /// <summary>Updates speech for the page and tells the HUD if Talk should play.</summary>
        /// <param name="visible">True while the dialogue box can be seen.</param>
        /// <param name="characters">Visible text characters revealed on this page.</param>
        /// <param name="printing">True while the page is still typing.</param>
        /// <returns>True while the current voice mode calls for the Talk animation.</returns>
        internal bool UpdateTalking(bool visible, int characters, bool printing)
        {
            // Share the latest reveal count between the voice and Talk animation.
            if (IsSpeaking && visible && Time.timeScale > 0f)
                audio.Tick(Presentation.Audio, transform, characters);
            return IsSpeaking && (Presentation.Audio.Mode == DialogueAudioMode.Characters
                ? visible && printing || audio.IsPlaying : visible);
        }

        /// <summary>Makes this visitor wait for its Day Flow arrival before opening a page.</summary>
        internal void ConfigureArrival()
        {
            arrivalOnly = true;
        }

        /// <summary>Lets this visitor request the shared HUD after it arrives.</summary>
        internal void RequestArrival()
        {
            arrivalPending = true;
            arrivalInterruptionUsed = false;
        }

        /// <summary>Chooses the row to start or resume after the driver picks this dialogue.</summary>
        internal void PrepareRequest()
        {
            pending = interruptionTarget == null && session.Row != null
                ? System.Array.IndexOf(session.Block.Entries, session.Row) : session.Choose(eligible, interruptionTarget);
        }

        /// <summary>Opens the selected row or resumes its saved page time.</summary>
        /// <param name="presentation">Dialogue panel provided by the observer.</param>
        /// <returns>True if the dialogue used the request to open a page.</returns>
        internal bool Begin(DialogueHud presentation)
        {
            if (pending < 0 || presentation == null || !presentation.Ready)
                return false;
            hud = presentation;
            bool interrupting = interruptionTarget != null;
            bool usesFreshEvent = interrupting || session.Row == null || session.WaitForReturnTrigger;
            if (interrupting)
            {
                session.Interruptions.Start(interruptionTarget, session, Time.timeAsDouble);
                bool self = session.Block == interruptionTarget;
                session.EnterInterruptions = session.ArrivalInterruptions = false;
                SetPresentation(InterruptionPresentation);
                session.Begin(pending, interruptionTarget);
                arrivalInterruptionUsed |= session.ActivationTrigger.Type == DialogueTrigger.SpawnArrival;
                session.EnterInterruptions = !self;
                interruptionTarget = null;
                session.AcceptEvents(Item, contact, orders);
            }
            else if (session.Row == null)
            {
                session.Begin(pending);
                session.AcceptEvents(Item, contact, orders);
            }
            else if (session.WaitForReturnTrigger)
                session.AcceptEvents(Item, contact, orders, session.Row.Trigger);
            if (usesFreshEvent && (session.ActivationTrigger.Type == DialogueTrigger.Contact || session.Row.Trigger.Type == DialogueTrigger.Contact))
                contacts.Accept(interrupting ? session.ActivationTrigger : null);
            session.WaitForReturnTrigger = false;
            available = false;
            armed = false;
            if (!interrupting && session.Block.Type != DialogueBlockType.Interruption)
                AcceptArrival();
            if (session.ActivationTrigger.Type == DialogueTrigger.Proximity)
                session.ProximityUsed.Add(session.ActivationId);
            session.ProjectileStarted = InteractionProjectileInput.PhysicalImpact;
            session.IgnoreExitRange = InteractionProjectileInput.IgnoreRange;
            ShowPage();
            if (!session.Started)
            {
                session.Started = true;
                Signal(InteractionMoment.Started);
            }
            if (!Available(InteractionChannels.Dialogue))
                Interrupt();
            return true;
        }

        /// <summary>Consumes the pending arrival when the normal dialogue opens or the tree ends.</summary>
        private void AcceptArrival()
        {
            arrivalSession |= arrivalPending;
            session.ArrivalInterruptions |= arrivalPending && !arrivalInterruptionUsed;
            arrivalPending = false;
        }

        /// <summary>Displays the session's current page and starts its voice.</summary>
        private void ShowPage()
        {
            IsSpeaking = true;
            audio.StartPage();
            hud.Show(this, session.Line, session.Row.Entry.TextEffects, Presentation.Box, session.PageTime);
        }

        /// <summary>Opens a return block on the click that closed the interruption.</summary>
        /// <returns>True if a saved page or a new entry can be shown immediately.</returns>
        private bool ShowReturn()
        {
            if (session.Row == null)
            {
                eligible.Clear();
                for (int index = 0; index < session.Block.Entries.Length; index++)
                    if (session.Block.Selection != DialogueSelection.WeightedRandom || session.Block.Entries[index].Weight > 0f)
                        eligible.Add(index);
                int indexToOpen = session.Choose(eligible);
                if (indexToOpen < 0)
                    return false;
                // This advance press opens the block without consuming any of its start events.
                session.Begin(indexToOpen);
            }
            SetPresentation(policies.Resolve(session.Block));
            if (session.Block.Type != DialogueBlockType.Interruption)
                AcceptArrival();
            ShowPage();
            return true;
        }

        /// <summary>Finishes typing, turns the page or follows the completed row's connection.</summary>
        internal void Advance()
        {
            if (!IsSpeaking)
                return;
            if (hud.RevealPage())
                return;
            // A row can span several pages before advancing to the next block.
            if (!session.Advance())
            {
                ShowPage();
                return;
            }
            CompletedBlock = session.Block.Id;
            CompletedEntry = session.Row.Id;
            DialogueSession completed = session;
            bool immediate = session.Follow();
            // Close the page while keeping deliveries received during it available to later rows.
            IsSpeaking = false;
            available = false;
            audio.Stop();
            hud.Hide();
            // Report the finished row separately from reaching an End block.
            Signal(InteractionMoment.Progressed);
            CompletedBlock = CompletedEntry = string.Empty;
            if (session == completed && immediate && !session.Completed && !IsSpeaking
                && Available(InteractionChannels.Dialogue) && hud != null && hud.Ready)
                ShowReturn();
            if (session == completed && session.Completed)
            {
                AcceptArrival();
                audio.Finish(Presentation.Audio, transform);
                Signal(InteractionMoment.Completed);
            }
        }

        /// <summary>Closes this page and saves or resets progress according to the replay settings.</summary>
        internal void Interrupt()
        {
            if (!IsSpeaking)
                return;
            session.PageTime = hud != null ? hud.PageTime : session.PageTime;
            IsSpeaking = false;
            audio.Stop();
            if (hud != null)
                hud.Hide();
            // Restart can keep the row while restarting its first page.
            available = Presentation.Interruption != DialogueInterruption.RestartTree;
            if (Presentation.Interruption == DialogueInterruption.Restart)
            {
                session.Page = 0;
                session.PageTime = 0f;
            }
            else if (!available)
            {
                session.Restart(false);
                session.ResetConsumption();
            }
        }

        /// <summary>Saves dialogue progress before a container stores this object.</summary>
        /// <returns>State to restore after storage, or null if the dialogue has yet to initialize.</returns>
        internal StoredProgress? CaptureStoredProgress()
        {
            // A staged clone can be stored before its first dialogue session starts.
            if (session == null)
                return null;
            Interrupt();
            return new StoredProgress(this);
        }

        /// <summary>Restores the saved progress for the next time this dialogue opens.</summary>
        /// <param name="progress">Snapshot captured before inventory storage.</param>
        internal void RestoreStoredProgress(StoredProgress progress)
        {
            session = progress.Session;
            armed = progress.Armed;
            available = progress.Available;
            presentation = progress.Presentation;
            consumption.Reset();
        }

        #endregion

        #endregion
    }
}
