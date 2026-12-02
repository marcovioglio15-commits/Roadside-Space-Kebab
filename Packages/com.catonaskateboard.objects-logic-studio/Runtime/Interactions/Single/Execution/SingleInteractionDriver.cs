using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Arbitrates one held object and routes performed actions from the Observer player's private input asset.</summary>
    internal sealed class SingleInteractionDriver
    {
        #region State

        private readonly InteractionInputRouter input = new InteractionInputRouter();
        private readonly Dictionary<ObjectInteraction, InteractionButton> bindings = new Dictionary<ObjectInteraction, InteractionButton>();
        private readonly InteractionTargeting targeting = new InteractionTargeting();
        private Transform player;
        private ObjectGrab held;
        private int revision = -1;
        private int inputRevision = -1;
        private int sliceRevision = -1;
        private int requestRevision = -1;
        private bool missingInputReported;
        private bool performed;
        private ObjectSpraySauce spraying;
        private Guid sprayAction;
        private ObjectDispenser dispensing;
        private Guid dispenseAction;
        private ObjectContainer scoopReceiver;
        private float nextDispense;
        private readonly AssemblyChargeRun assembly = new AssemblyChargeRun();
        private readonly AssemblyIngredientRetrieval retrieval = new AssemblyIngredientRetrieval();

        #endregion

        #region Properties

        /// <summary>The occupied carry slot, cleared immediately when its object stops being held.</summary>
        internal ObjectGrab Held => held != null && held.IsHeld ? held : null;
        /// <summary>Assembly-owned physical input suppressed during dialogue arbitration.</summary>
        internal InteractionButton AssemblyButton => assembly.BlockedButton;

        #endregion

        #region Methods

        #region Ownership

        /// <summary>Transfers the occupied slot to a prepared replacement without dispatching another pickup input.</summary>
        /// <param name="observer">Observer already carrying the sliced source.</param>
        /// <param name="source">Current carried item being replaced by its outputs.</param>
        /// <param name="replacement">Activated temporary group with validated carry geometry.</param>
        /// <returns>True when the replacement now owns this same carry slot.</returns>
        internal bool ReplaceHeld(HoverObserver observer, ObjectGrab source, ObjectGrab replacement)
        {
            // Replacement is restricted to the item already owning this player's slot.
            if (held != source || source == null || !source.IsHeld || replacement == null)
                return false;
            source.Cancel();
            if (replacement.Begin(observer))
            {
                held = replacement;
                return true;
            }
            // A rejected replacement leaves the original carry available until the cut consumes it.
            source.Begin(observer);
            return false;
        }

        /// <summary>Releases all subscriptions and temporary carry ownership when observation stops.</summary>
        internal void Reset()
        {
            assembly.Reset();
            retrieval.Clear();
            if (spraying != null)
                spraying.StopEmission();
            spraying = null;
            dispensing = null;
            scoopReceiver = null;
            // Context loss cannot strand a body in its held physics state.
            if (held != null)
                held.Cancel();
            held = null;
            ClearBindings();
            player = null;
            input.Reset();
            inputRevision = -1;
            missingInputReported = false;
        }

        /// <summary>Detaches input subscriptions before rebuilding the registered feature associations.</summary>
        private void ClearBindings()
        {
            // Disposing signals never changes PlayerInput's maps or device pairing.
            input.ClearBindings();
            bindings.Clear();
            revision = sliceRevision = requestRevision = -1;
        }

        /// <summary>Resolves PlayerInput only when player ownership changes or a missing component is retried.</summary>
        /// <param name="observer">Scene context selected by the existing Observer.</param>
        private void Bind(HoverObserver observer)
        {
            // Player spawn and respawn use the same flagged-root selection as hover detection.
            if (player != observer.Player)
            {
                Reset();
                player = observer.Player;
            }
            input.Refresh(player);
            if (revision == SingleInteractionRegistry.Revision && sliceRevision == SliceRegistry.Revision
                && requestRevision == ObjectRequestedInteraction.Revision && inputRevision == input.Revision)
                return;
            ClearBindings();
            inputRevision = input.Revision;
            revision = SingleInteractionRegistry.Revision;
            sliceRevision = SliceRegistry.Revision;
            requestRevision = ObjectRequestedInteraction.Revision;
            if (input.Asset == null)
            {
                if (!missingInputReported && (SingleInteractionRegistry.Items.Count > 0 || SliceRegistry.Items.Count > 0
                    || ObjectRequestedInteraction.Registered.Count > 0))
                {
                    Debug.LogWarning("Input interactions need an active PlayerInput with an Input Actions asset under the Observer's player root.", observer);
                    missingInputReported = true;
                }
                return;
            }
            missingInputReported = false;

            // Bind by stable action ID against the private runtime asset, never the project asset's action instance.
            foreach (ObjectSingleInteraction feature in SingleInteractionRegistry.Items)
                if (feature.UsesInput)
                    BindFeature(feature, feature.Action);
            foreach (ObjectSlice feature in SliceRegistry.Items)
                BindFeature(feature, feature.Action);
            foreach (ObjectRequestedInteraction feature in ObjectRequestedInteraction.Registered)
                if (feature.UsesInput)
                    BindFeature(feature, feature.Action);
            foreach (AssemblyPickup pickup in AssemblyPickup.Registered)
                BindFeature(pickup.Owner, pickup.Action);
            assembly.BindDismantle(input);
            retrieval.Bind(input, bindings);
        }

        /// <summary>Registers a valid single action or Slice sequence in the shared input router.</summary>
        /// <param name="feature">Enabled interaction receiving performed presses.</param>
        /// <param name="action">Authored Button reference resolved against the player's private asset.</param>
        private void BindFeature(ObjectInteraction feature, InputActionReference action)
        {
            // One router arbitrates Slice and Grab so a shared press cannot perform both.
            if (feature == null || !feature.isActiveAndEnabled)
                return;
            string warning = string.Empty;
            bool valid = feature switch
            {
                ObjectSingleInteraction single => single.TryValidate(out warning),
                ObjectSlice slice => slice.TryValidate(out warning),
                ObjectRequestedInteraction request => request.TryValidate(out warning),
                ObjectAssemblyProduct product => product.TryValidate(out warning),
                _ => false
            };
            if (!valid)
            {
                Debug.LogWarning(feature.InteractionName + ": " + warning, feature);
                return;
            }
            InteractionButton button = input.Bind(action);
            if (button != null)
                bindings.Add(feature, button);
            else
                Debug.LogWarning(feature.InteractionName + " action is not a Button in the Observer player's Input Actions asset.", feature);
        }

        #endregion

        #region Dispatch

        /// <summary>Prepares buffered actions before dialogue chooses whether to yield its shared input.</summary>
        /// <param name="observer">Shared camera and player context.</param>
        /// <param name="advanceProcesses">Whether this is the normal frame pass that advances ongoing holds.</param>
        internal void Prepare(HoverObserver observer, bool advanceProcesses = true)
        {
            // Registry changes are resolved before either driver dispatches an action.
            Bind(observer);
            input.PrepareToolAction();
            performed = false;
            input.Consume(AssemblyInteractionRegistry.Consumed);
            foreach (Guid action in InteractionUnlockRegistry.Consumed)
                input.Consume(action);
            if (held != null && !held.IsHeld)
                held = null;
            // Held finalization owns its completion frame before dialogue or another pickup can dispatch.
            if (advanceProcesses)
            {
                performed = assembly.Tick(observer, targeting, input, out ObjectGrab assembled);
                if (assembled != null)
                    held = assembled;
            }
            input.Consume(assembly.BlockedButton);
            if (!input.Usable || Time.timeScale <= 0f)
                input.ClearSignals();
        }

        /// <summary>Gives one eligible Single the dialogue's shared press, retaining dialogue if nothing succeeds.</summary>
        /// <param name="observer">Current aiming and carrying context.</param>
        /// <param name="requested">Dialogue start or advance button retaining the performed device control.</param>
        /// <param name="allowed">Interaction types allowed to take priority.</param>
        /// <returns>True only after a Single has performed the requested action.</returns>
        internal bool TryPrioritize(HoverObserver observer, InteractionButton requested, DialogueActionPriority allowed)
        {
            // Match the triggering device control, not just the authored action ID.
            if (performed || !input.Usable || Time.timeScale <= 0f || requested == null || !requested.Pending)
                return false;
            Physics.SyncTransforms();
            performed = Execute(observer, requested, allowed);
            return performed;
        }

        /// <summary>Prevents a dialogue-owned press from also executing another action on the same key.</summary>
        /// <param name="consumed">Dialogue button selected during this observation pass.</param>
        internal void Suppress(InteractionButton consumed)
        {
            input.Consume(consumed);
            if (dispensing != null && input.Find(dispenseAction) is InteractionButton button && button.SharesPress(consumed))
                dispensing = null;
        }

        /// <summary>Processes remaining input after dialogue arbitration, allowing only one Single per pass.</summary>
        /// <param name="observer">Shared camera and player context.</param>
        /// <param name="consumed">ID of the action already used by dialogue, if any.</param>
        internal void Tick(HoverObserver observer, Guid consumed = default)
        {
            // A prioritized Single already owns this pass, including its carry-slot transition.
            input.Consume(consumed);
            if (spraying != null && spraying.IsWeaponControlled)
                spraying = null;
            if (!InteractionProjectileInput.Active && spraying != null && (!input.Usable || Time.timeScale <= 0f || !spraying.CanContinue()
                || !bindings.ContainsKey(spraying) || input.Find(sprayAction) is not { Held: true }
                || consumed == sprayAction || !CommandTarget(observer, spraying, out _)))
            {
                spraying.StopEmission();
                spraying = null;
            }
            AdvanceDispenser(observer, consumed);
            if (!performed && input.Usable && Time.timeScale > 0f)
            {
                foreach (KeyValuePair<ObjectInteraction, InteractionButton> pair in bindings)
                    if (Pending(pair, null, DialogueActionPriority.All) != null)
                    {
                        Physics.SyncTransforms();
                        Execute(observer, null);
                        break;
                    }
            }
            input.ClearSignals();
        }

        /// <summary>Uses the same selection rules for ordinary input and dialogue's optional priority handoff.</summary>
        /// <param name="observer">Current targeting context.</param>
        /// <param name="requested">Restrict execution to this button, or null for all pending buttons.</param>
        /// <param name="allowed">Priority type selection, or All for ordinary dispatch.</param>
        /// <returns>True when an interaction successfully consumes a press.</returns>
        private bool Execute(HoverObserver observer, InteractionButton requested, DialogueActionPriority allowed = DialogueActionPriority.All)
        {
            // Filtering changes eligibility, never the established command, slice and carry precedence.
            return Scoop(observer, requested, allowed) || Command(observer, requested, allowed) || Slice(observer, requested, allowed)
                || (held != null ? Release(observer, requested, allowed) : Grab(observer, requested, allowed));
        }

        /// <summary>Lets a compatible held container claim the dispenser press before release or physical output.</summary>
        /// <param name="observer">Current targeting context.</param>
        /// <param name="requested">Optional dialogue-owned button.</param>
        /// <param name="allowed">Interaction families eligible for this press.</param>
        /// <returns>True when a compatible scoop target owns the press, including a full or busy receiver.</returns>
        private bool Scoop(HoverObserver observer, InteractionButton requested, DialogueActionPriority allowed)
        {
            if (held == null || held.CarryContainers == null || held.CarryContainers.Length == 0)
                return false;
            ObjectContainer receiver = null;
            ObjectDispenser selected = null;
            InteractionButton selectedButton = null;
            float distance = float.PositiveInfinity;
            foreach (ObjectContainer candidate in held.CarryContainers)
            {
                if (candidate == null || !candidate.isActiveAndEnabled || candidate.IsLocked || !candidate.Settings.ScoopFromDispenser)
                    continue;
                InteractionButton scoopButton = bindings.TryGetValue(candidate, out InteractionButton bound)
                    ? Pending(new KeyValuePair<ObjectInteraction, InteractionButton>(candidate, bound), requested, allowed) : null;
                foreach (ObjectSingleInteraction feature in SingleInteractionRegistry.Items)
                {
                    if (feature is not ObjectDispenser source || !source.isActiveAndEnabled || source.gameObject == candidate.gameObject || source.IsLocked)
                        continue;
                    InteractionButton button = source.Settings.ScoopOnly ? scoopButton
                        : bindings.TryGetValue(source, out InteractionButton output)
                            ? Pending(new KeyValuePair<ObjectInteraction, InteractionButton>(source, output), requested, allowed) : null;
                    if (button == null || source.UsesSeparateOutput(button.Id) || !source.MatchesScoop(candidate)
                        || !Eligible(observer, source, out float score) || !Nearer(source, selected, score, distance))
                        continue;
                    receiver = candidate;
                    selected = source;
                    selectedButton = button;
                    distance = score;
                }
            }
            if (selected == null)
                return false;
            receiver.TryScoop(selected, held);
            // A shot claims one scoop without taking over a direct input hold.
            if (InteractionProjectileInput.Active)
                return true;
            scoopReceiver = selected.Settings.Mode == DispenseMode.ContinuousOutput ? receiver : null;
            dispensing = scoopReceiver != null ? selected : null;
            dispenseAction = selectedButton.Id;
            nextDispense = Time.time + selected.Settings.Interval;
            return true;
        }

        /// <summary>Shares pending-press and priority filtering across each input dispatch family.</summary>
        /// <param name="pair">Bound interaction and its buffered button.</param>
        /// <param name="requested">Competing dialogue button, or null for ordinary input.</param>
        /// <param name="allowed">Interaction types permitted for this pass.</param>
        /// <returns>The targeting or tool button that can dispatch this participant.</returns>
        private InteractionButton Pending(KeyValuePair<ObjectInteraction, InteractionButton> pair, InteractionButton requested, DialogueActionPriority allowed)
        {
            InteractionButton button = input.Read(pair.Key, pair.Value, requested,
                pair.Key is ObjectAssemblyProduct);
            return button != null && DialogueActionRules.Allows(pair.Key, allowed) ? button : null;
        }

        /// <summary>Advances the highest-priority visible Slice before considering pickup or release.</summary>
        /// <param name="observer">Player and camera supplying reach and visibility.</param>
        /// <param name="requested">Optional shared button restricting this arbitration pass.</param>
        /// <param name="allowed">Input types allowed to take this press.</param>
        /// <returns>True when one step consumed this frame's performed input.</returns>
        private bool Slice(HoverObserver observer, InteractionButton requested, DialogueActionPriority allowed)
        {
            // Restrict geometry queries to performed presses on eligible unfinished sequences.
            ObjectSlice selected = null;
            float distance = float.PositiveInfinity;
            foreach (KeyValuePair<ObjectInteraction, InteractionButton> pair in bindings)
            {
                if (pair.Key is not ObjectSlice candidate || Pending(pair, requested, allowed) == null || !candidate.CanAdvance()
                    || candidate.transform.IsChildOf(observer.Player))
                    continue;
                TransferTargetSettings target = candidate.Settings.Target;
                if (targeting.Eligible(observer, candidate.transform, candidate.Colliders, candidate.transform.TransformPoint(target.Offset),
                    target.Distance, target.Mode, target.Mode == HoverTargetMode.Cursor ? float.PositiveInfinity : target.CenterRadius,
                    target.ObstacleMask, target.SolidHitOnly, out float score)
                    && (selected == null || candidate.Settings.Priority > selected.Settings.Priority
                        || candidate.Settings.Priority == selected.Settings.Priority && Nearer(candidate, selected, score, distance)))
                {
                    selected = candidate;
                    distance = score;
                }
            }
            return selected != null && selected.Advance();
        }

        /// <summary>Routes one visible transform or eject action without requiring an empty carry slot.</summary>
        /// <param name="observer">Current camera and player supplying reach and aim.</param>
        /// <param name="requested">Optional shared button restricting this arbitration pass.</param>
        /// <param name="allowed">Input types allowed to take this press.</param>
        /// <returns>True when a targeted command performed a successful operation.</returns>
        private bool Command(HoverObserver observer, InteractionButton requested, DialogueActionPriority allowed)
        {
            // A shared press selects one nearest command before carry or inventory actions consume it.
            ObjectInteraction selected = null;
            InteractionButton selectedButton = null;
            float distance = float.PositiveInfinity;
            foreach (KeyValuePair<ObjectInteraction, InteractionButton> pair in bindings)
                if (Pending(pair, requested, allowed) is InteractionButton button && CanCommand(pair.Key, button)
                    && !pair.Key.transform.IsChildOf(observer.Player) && CommandTarget(observer, pair.Key, out float score)
                    && Nearer(pair.Key, selected, score, distance))
                {
                    selected = pair.Key;
                    selectedButton = button;
                    distance = score;
                }
            // Releasing the held item or picking up a nearer piece takes precedence over another world output.
            if (selected is ObjectDispenser)
            {
                if (held != null)
                {
                    if (Release(observer, selectedButton, allowed, false))
                        return true;
                }
                else
                {
                    ObjectInteraction pickup = FindPickup(observer, requested, allowed, out InteractionButton pickupButton, selectedButton, distance);
                    if (pickup != null)
                        return TakePickup(observer, pickup, pickupButton);
                }
            }
            return selected switch
            {
                ObjectCommandInteraction command => command.Execute(),
                ObjectSpraySauce spray => StartSpray(spray, selectedButton),
                ObjectDispenser dispenser => StartDispenser(observer, dispenser, selectedButton),
                ObjectRequestedInteraction process => process.Request(),
                _ => false
            };
        }

        /// <summary>Checks command eligibility without querying physics for inactive processes.</summary>
        /// <param name="feature">Interaction bound to a pending button.</param>
        /// <param name="button">Action selected for this interaction.</param>
        /// <returns>True for an executable command or a waiting process.</returns>
        private static bool CanCommand(ObjectInteraction feature, InteractionButton button)
        {
            return feature switch
            {
                ObjectCommandInteraction command => command.CanExecute(),
                ObjectRequestedInteraction process => process.CanRequest(),
                ObjectDispenser dispenser => DispenserSettings.UsesWorldOutput(dispenser.OutputMode(button.Id)) && dispenser.CanTake(),
                _ => false
            };
        }

        /// <summary>Uses the same geometry and obstruction checks for commands and process requests.</summary>
        /// <param name="observer">Current camera and player.</param>
        /// <param name="feature">Eligible command or waiting process.</param>
        /// <param name="score">Receives squared player distance.</param>
        /// <returns>True when the requested target is reachable.</returns>
        private bool CommandTarget(HoverObserver observer, ObjectInteraction feature, out float score)
        {
            if (feature is ObjectSpraySauce spray && spray.Settings.HeldOnly)
            {
                score = 0f;
                return held != null && held.Item == spray.Item;
            }
            if (feature is ObjectTargetedInteraction targeted)
                return Eligible(observer, targeted, out score);
            ObjectRequestedInteraction process = (ObjectRequestedInteraction)feature;
            TransferTargetSettings settings = process.Target;
            return targeting.Eligible(observer, process.transform, process.Colliders, process.transform.TransformPoint(settings.Offset),
                settings.Distance, settings.Mode, settings.Mode == HoverTargetMode.Cursor ? float.PositiveInfinity : settings.CenterRadius,
                settings.ObstacleMask, settings.SolidHitOnly, out score);
        }

        /// <summary>Starts one continuous source only while its selected action is still held.</summary>
        /// <param name="spray">Emitter selected by normal command arbitration.</param>
        /// <param name="button">Input route that started this spray.</param>
        /// <returns>True when the held request started emission.</returns>
        private bool StartSpray(ObjectSpraySauce spray, InteractionButton button)
        {
            if (!spray.Request(button))
                return false;
            if (spraying != null && spraying != spray)
                spraying.StopEmission();
            // Autonomous bursts retain their own timer after button release or a change of aim.
            spraying = spray.Settings.Emission == SprayEmissionMode.Hold ? spray : null;
            sprayAction = button.Id;
            return true;
        }

        /// <summary>Dispatches one weapon contact or starts a held world output request.</summary>
        /// <param name="observer">Player targeting this dispenser, possibly already carrying another item.</param>
        /// <param name="dispenser">Supply selected by normal command arbitration.</param>
        /// <param name="button">Input route that started this output.</param>
        /// <returns>True after at least one withdrawal succeeds.</returns>
        private bool StartDispenser(HoverObserver observer, ObjectDispenser dispenser, InteractionButton button)
        {
            // A contact is one pulse, even when it releases several items.
            DispenseMode mode = dispenser.OutputMode(button.Id);
            if (InteractionProjectileInput.Active)
                return dispenser.TryTakeShot(observer, mode, InteractionProjectileInput.Tool, InteractionProjectileInput.Velocity);
            if (!dispenser.TryTake(observer, mode, out _))
                return false;
            // A held action schedules one item per interval.
            scoopReceiver = null;
            dispensing = dispenser != null && mode == DispenseMode.ContinuousOutput ? dispenser : null;
            dispenseAction = button.Id;
            if (dispensing != null)
                nextDispense = Time.time + dispensing.Settings.Interval;
            return true;
        }

        /// <summary>Advances one held supply without catch-up bursts, and stops on release, pause, lost aim or stock exhaustion.</summary>
        /// <param name="observer">Current camera and player used for normal reach and obstruction checks.</param>
        /// <param name="consumed">ID of the action already owned by dialogue during this pass.</param>
        private void AdvanceDispenser(HoverObserver observer, Guid consumed)
        {
            if (InteractionProjectileInput.Active || dispensing == null)
                return;
            // A fresh press returns to selection even when release occurred between observer passes.
            if (!input.Usable || Time.timeScale <= 0f || dispensing.OutputMode(dispenseAction) != DispenseMode.ContinuousOutput
                || !bindings.ContainsKey(dispensing) || input.Find(dispenseAction) is not { Held: true, Pending: false }
                || consumed == dispenseAction || !Eligible(observer, dispensing, out _))
            {
                dispensing = null;
                scoopReceiver = null;
                return;
            }
            if (scoopReceiver != null && scoopReceiver.IsScooping)
                return;
            // At most one output per observation pass keeps long frames from allocating a burst of missed intervals.
            if (performed || Time.time < nextDispense)
                return;
            performed = scoopReceiver != null ? held != null && scoopReceiver.TryScoop(dispensing, held)
                : dispensing.TryTake(observer, DispenseMode.ContinuousOutput, out _);
            nextDispense = Time.time + dispensing.Settings.Interval;
            if (!performed)
                dispensing = null;
        }

        /// <summary>Chooses the highest-priority eligible release without grabbing again in the same event.</summary>
        /// <param name="observer">Camera defining the release aim.</param>
        /// <param name="requested">Optional shared button restricting this arbitration pass.</param>
        /// <param name="allowed">Input types allowed to take this press.</param>
        /// <param name="allowDeposit">Whether a container may claim the release before Throw or Drop.</param>
        /// <returns>True when the operation successfully consumes the input.</returns>
        private bool Release(HoverObserver observer, InteractionButton requested, DialogueActionPriority allowed, bool allowDeposit = true)
        {
            // A successful deposit consumes this event before a same-key Drop can release the item.
            ObjectContainer container = null;
            SliceCarryGroup group = held.GetComponent<SliceCarryGroup>();
            float distance = float.PositiveInfinity;
            if (allowDeposit && group == null)
                foreach (KeyValuePair<ObjectInteraction, InteractionButton> pair in bindings)
                    if (pair.Key is ObjectContainer candidate && Pending(pair, requested, allowed) != null && candidate.CanStore(held)
                        && Eligible(observer, candidate, out float score) && Nearer(candidate, container, score, distance))
                    {
                        container = candidate;
                        distance = score;
                    }
            if (container != null && container.Store(held))
            {
                held = null;
                return true;
            }
            // Throw wins simultaneous Drop/Throw requests; using one action for Grab and Drop provides a toggle.
            ObjectRelease selected = null;
            foreach (KeyValuePair<ObjectInteraction, InteractionButton> pair in bindings)
                if (pair.Key is ObjectRelease release && Pending(pair, requested, allowed) != null && release.Available(InteractionChannels.Release)
                    && release.Grab == held && (selected == null || release.Kind == SingleInteractionKind.Throw))
                    selected = release;
            if (selected == null)
                return false;
            selected.Signal(InteractionMoment.Started);
            selected.Execute(observer.View.transform);
            // A sequential Slice throw keeps the same grab and input bindings until the last piece leaves.
            bool stillHeld = selected.Grab != null && selected.Grab.IsHeld;
            if (!stillHeld)
                group?.ReleaseMembers(selected.PhysicsSettings);
            selected.Signal(InteractionMoment.Completed);
            if (!stillHeld)
                held = null;
            return true;
        }

        /// <summary>Selects one eligible pickup using hover priority and distance when competing with a dispenser.</summary>
        /// <param name="observer">Camera, player and visibility context.</param>
        /// <param name="requested">Optional shared button restricting this arbitration pass.</param>
        /// <param name="allowed">Input types allowed to take this press.</param>
        /// <returns>True when the operation successfully consumes the input.</returns>
        private bool Grab(HoverObserver observer, InteractionButton requested, DialogueActionPriority allowed)
        {
            // Selection and commitment are shared with the dispenser's nearer-pickup arbitration.
            ObjectInteraction selected = FindPickup(observer, requested, allowed, out InteractionButton button);
            return TakePickup(observer, selected, button);
        }

        /// <summary>Finds an eligible pickup, optionally restricting it to grabs nearer than a competing dispenser.</summary>
        /// <param name="observer">Player, camera and current targeting context.</param>
        /// <param name="requested">Optional dialogue button restricting this pass.</param>
        /// <param name="allowed">Interaction types permitted to claim the input.</param>
        /// <param name="selectedButton">Input route selected for the winning pickup.</param>
        /// <param name="competing">Dispenser button that must share the pickup's physical press, or null for ordinary selection.</param>
        /// <param name="maximumDistance">Exclusive squared distance limit supplied by the dispenser's visible surface.</param>
        /// <returns>The preferred eligible pickup, or null when none can claim this press.</returns>
        private ObjectInteraction FindPickup(HoverObserver observer, InteractionButton requested, DialogueActionPriority allowed,
            out InteractionButton selectedButton, InteractionButton competing = null, float maximumDistance = float.PositiveInfinity)
        {
            // Only one eligible feature can claim the empty carry slot for this input event.
            ObjectInteraction selected = null;
            selectedButton = null;
            float distance = float.PositiveInfinity;
            foreach (KeyValuePair<ObjectInteraction, InteractionButton> pair in bindings)
            {
                if (Pending(pair, requested, allowed) is not InteractionButton button || pair.Key.transform.IsChildOf(observer.Player)
                    || competing != null && (pair.Key is not ObjectGrab || !button.SharesPress(competing)))
                    continue;
                float score = float.PositiveInfinity;
                bool eligible = pair.Key switch
                {
                    ObjectGrab grab => retrieval.Contains(grab) ? retrieval.Eligible(grab, observer, targeting, out score)
                        : grab.Available(InteractionChannels.Grab) && !grab.IsHeld && Eligible(observer, grab, out score),
                    ObjectDispenser dispenser => dispenser.OutputMode(button.Id) == DispenseMode.ToHand && dispenser.CanTake() && Eligible(observer, dispenser, out score),
                    ObjectAssemblyProduct product => product.Pickup.Eligible(observer, targeting, out score),
                    _ => false
                };
                if (eligible && score < maximumDistance && PreferPickup(pair.Key, selected, score, distance))
                {
                    selected = pair.Key;
                    selectedButton = button;
                    distance = score;
                }
            }
            return selected;
        }

        /// <summary>Commits the selected pickup without rerunning geometry queries or changing its input priority.</summary>
        /// <param name="observer">Player receiving the selected object.</param>
        /// <param name="selected">Eligible grab, assembly product or direct-to-hand dispenser.</param>
        /// <param name="button">Input route selected for this pickup.</param>
        /// <returns>True when the carry slot or prolonged assembly request was acquired.</returns>
        private bool TakePickup(HoverObserver observer, ObjectInteraction selected, InteractionButton button)
        {
            // Each pickup family retains its own atomic ownership and rollback behavior.
            switch (selected)
            {
                case ObjectAssemblyProduct product:
                    return assembly.Begin(product.Pickup, button, observer);
                case ObjectGrab grab when retrieval.Release(grab) && grab.Begin(observer):
                    held = grab;
                    return true;
                case ObjectDispenser dispenser when dispenser.TryTake(observer, DispenseMode.ToHand, out ObjectGrab supplied):
                    held = supplied;
                    return true;
            }
            return false;
        }

        /// <summary>Uses distance between grabs and dispensers, retaining hover priority among other pickups.</summary>
        /// <param name="candidate">Eligible grab or dispenser.</param>
        /// <param name="selected">Current best eligible pickup.</param>
        /// <param name="score">Candidate distance score.</param>
        /// <param name="distance">Current best distance score.</param>
        /// <returns>True when this pickup should replace the current selection.</returns>
        private static bool PreferPickup(ObjectInteraction candidate, ObjectInteraction selected, float score, float distance)
        {
            // Hover affects priority only after the candidate passed its own Grab targeting and locks.
            if (selected == null)
                return true;
            if (candidate is ObjectGrab && selected is ObjectDispenser || candidate is ObjectDispenser && selected is ObjectGrab)
                return Nearer(candidate, selected, score, distance);
            bool hovered = HoverRegistry.IsHovered(candidate);
            return hovered != HoverRegistry.IsHovered(selected) ? hovered : Nearer(candidate, selected, score, distance);
        }

        /// <summary>Breaks equal-distance ties consistently without depending on registry enumeration order.</summary>
        /// <param name="candidate">Feature being considered.</param>
        /// <param name="selected">Previously selected feature, if any.</param>
        /// <param name="score">Candidate squared distance.</param>
        /// <param name="distance">Current best squared distance.</param>
        /// <returns>True when the candidate should replace the current selection.</returns>
        private static bool Nearer(ObjectInteraction candidate, ObjectInteraction selected, float score, float distance)
        {
            // Stable entity identity resolves overlapping eligible objects deterministically.
            return score < distance || score == distance && selected != null
                && EntityId.ToULong(candidate.GetEntityId()) < EntityId.ToULong(selected.GetEntityId());
        }

        #endregion

        #region Targeting

        /// <summary>Applies shared visible-surface targeting to a deposit or withdrawal.</summary>
        /// <param name="observer">Active camera and player.</param>
        /// <param name="target">Inventory interaction responding to an input event.</param>
        /// <param name="score">Receives squared player distance.</param>
        /// <returns>True when the target is reachable and unobstructed.</returns>
        private bool Eligible(HoverObserver observer, ObjectTargetedInteraction target, out float score)
        {
            // Transfer interactions have their own range and aim settings, independent of Grab.
            TransferTargetSettings settings = target.Target;
            ObjectDispenser dispenser = target as ObjectDispenser;
            return targeting.Eligible(observer, target.transform, dispenser != null ? dispenser.AimColliders : target.Colliders,
                target.transform.TransformPoint(settings.Offset), settings.Distance, settings.Mode,
                settings.Mode == HoverTargetMode.Cursor ? float.PositiveInfinity : settings.CenterRadius,
                settings.ObstacleMask, settings.SolidHitOnly, out score,
                target is ObjectTriggerAnimation animation && animation.Settings.Activation == TriggerAnimationActivation.CenterCollider,
                dispenser?.FloatingColliders);
        }

        /// <summary>Applies independent Grab targeting even when the object has no Hover feature.</summary>
        /// <param name="observer">Observer with valid camera and player.</param>
        /// <param name="target">Grab candidate bound to a performed action.</param>
        /// <param name="score">Receives distance from the player for deterministic nearest-target selection.</param>
        /// <returns>True when the candidate is in range, visible and unobstructed.</returns>
        private bool Eligible(HoverObserver observer, ObjectGrab target, out float score)
        {
            // A provisional stack selects its newest recoverable ingredient as a group.
            if (target.Dock != null)
                return retrieval.EligiblePending(target, observer, targeting, out score);
            GrabSettings settings = target.Settings;
            return targeting.Eligible(observer, target.transform, target.Colliders, target.WorldTarget, settings.Distance,
                settings.TargetMode, settings.TargetMode == HoverTargetMode.Cursor ? float.PositiveInfinity : settings.CenterRadius,
                settings.ObstacleMask, settings.SolidHitOnly, out score);
        }

        #endregion

        #endregion
    }
}
