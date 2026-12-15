using static CatOnASkateboard.ObjectsLogicStudio.PickupPriority;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Routes the player's button presses and tracks the selected carry slot for the observer.</summary>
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

        /// <summary>Current held object, if it still owns the slot.</summary>
        internal ObjectGrab Held => held != null && held.IsHeld ? held : null;
        /// <summary>Button already used by assembly and unavailable to dialogue.</summary>
        internal InteractionButton AssemblyButton => assembly.BlockedButton;

        #endregion

        #region Methods

        #region Ownership

        /// <summary>Replaces a held slice source with its prepared group in the same slot.</summary>
        /// <param name="observer">Observer that tracks the current carry.</param>
        /// <param name="source">Held item the cut is about to replace.</param>
        /// <param name="replacement">Prepared Grab group containing the pieces.</param>
        /// <returns>True if the group took the slot.</returns>
        internal bool ReplaceHeld(HoverObserver observer, ObjectGrab source, ObjectGrab replacement)
        {
            if (held != source || source == null || !source.IsHeld || replacement == null)
                return false;
            source.Cancel();
            if (replacement.Begin(observer))
            {
                held = replacement;
                return true;
            }
            // Return the source to the hand if the group cannot take its place.
            source.Begin(observer);
            return false;
        }

        /// <summary>Stops held interactions and removes input bindings when the observer loses its player.</summary>
        internal void Reset()
        {
            assembly.Reset();
            retrieval.Clear();
            if (spraying != null)
                spraying.StopEmission();
            spraying = null;
            dispensing = null;
            scoopReceiver = null;
            // Release carry physics and close any slots owned by this player.
            if (held != null)
                held.Cancel();
            held = null;
            if (player != null && HoverObserver.ActiveTools is CatOnASkateboard.PlayerStudio.PlayerTools tools && tools.transform.IsChildOf(player))
                tools.ClearAdditionalWeapons();
            ClearBindings();
            player = null;
            input.Reset();
            inputRevision = -1;
            missingInputReported = false;
        }

        /// <summary>Clears the button subscriptions before the next binding rebuild.</summary>
        private void ClearBindings()
        {
            input.ClearBindings();
            bindings.Clear();
            revision = sliceRevision = requestRevision = -1;
        }

        /// <summary>Rebuilds buttons when the player, input asset or registered cards change.</summary>
        /// <param name="observer">Observer that found the current player.</param>
        private void Bind(HoverObserver observer)
        {
            // A respawn can replace the player and its private input asset together.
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

            // Resolve IDs in Player Input's copy for each group of registered cards.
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

        /// <summary>Checks an enabled card and connects its action to a shared button.</summary>
        /// <param name="feature">Interaction that can take a press.</param>
        /// <param name="action">Saved button reference to resolve in the player's input asset.</param>
        private void BindFeature(ObjectInteraction feature, InputActionReference action)
        {
            if (feature == null || !feature.isActiveAndEnabled)
                return;
            string warning = string.Empty;
            // Each card checks its own dependencies before it can take a press.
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

        /// <summary>Reads queued presses and claims assembly input before dialogue can use it.</summary>
        /// <param name="observer">Observer providing the player and camera.</param>
        /// <param name="advanceProcesses">True for the normal frame pass that advances held actions.</param>
        internal void Prepare(HoverObserver observer, bool advanceProcesses = true)
        {
            Bind(observer);
            input.PrepareToolAction();
            performed = false;
            input.Consume(AssemblyInteractionRegistry.Consumed);
            foreach (Guid action in InteractionUnlockRegistry.Consumed)
                input.Consume(action);
            if (HoverObserver.ActiveTools != null && HoverObserver.ActiveTools.SelectedAdditionalObject is Transform selected
                && selected.TryGetComponent(out ObjectGrab equipped))
                held = equipped;
            if (held != null && !held.IsHeld)
                held = null;
            // Assembly can finish and place a product in the hand before another action runs.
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

        /// <summary>Offers a dialogue press to the allowed interactions first.</summary>
        /// <param name="observer">Observer providing aim and carry state.</param>
        /// <param name="requested">Dialogue button and the device control that triggered it.</param>
        /// <param name="allowed">Card types allowed to take the press.</param>
        /// <returns>True if an interaction handled the press before dialogue did.</returns>
        internal bool TryPrioritize(HoverObserver observer, InteractionButton requested, DialogueActionPriority allowed)
        {
            // A press must still be pending before another card can claim its device control.
            if (performed || !input.Usable || Time.timeScale <= 0f || requested == null || !requested.Pending)
                return false;
            Physics.SyncTransforms();
            performed = Execute(observer, requested, allowed);
            return performed;
        }

        /// <summary>Claims the dialogue press and stops a dispenser hold using that same control.</summary>
        /// <param name="consumed">Button used by dialogue this pass.</param>
        internal void Suppress(InteractionButton consumed)
        {
            input.Consume(consumed);
            if (dispensing != null && input.Find(dispenseAction) is InteractionButton button && button.SharesPress(consumed))
                dispensing = null;
        }

        /// <summary>Advances held actions and runs one remaining input after dialogue.</summary>
        /// <param name="observer">Observer providing the player and camera.</param>
        /// <param name="consumed">Action ID already used by dialogue, if any.</param>
        internal void Tick(HoverObserver observer, Guid consumed = default)
        {
            input.Consume(consumed);
            // Weapon spray uses its own input. World spray stops if the player lets go, pauses or loses aim.
            if (spraying != null && spraying.IsWeaponControlled)
                spraying = null;
            if (!InteractionProjectileInput.Active && spraying != null && (!input.Usable || Time.timeScale <= 0f || !spraying.CanContinue()
                || !bindings.ContainsKey(spraying) || input.Find(sprayAction) is not { Held: true }
                || consumed == sprayAction || !targeting.Command(observer, spraying, held, out _)))
            {
                spraying.StopEmission();
                spraying = null;
            }
            AdvanceDispenser(observer, consumed);
            if (!performed && input.Usable && Time.timeScale > 0f)
            {
                // Update collider positions only once a button is ready to act.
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

        /// <summary>Tries the same action order for ordinary presses and presses offered by dialogue.</summary>
        /// <param name="observer">Observer providing targeting and carry state.</param>
        /// <param name="requested">Button to match, or null for any pending button.</param>
        /// <param name="allowed">Card types allowed to run, or All for ordinary input.</param>
        /// <returns>True if one interaction claimed the press.</returns>
        private bool Execute(HoverObserver observer, InteractionButton requested, DialogueActionPriority allowed = DialogueActionPriority.All)
        {
            return Scoop(observer, requested, allowed) || Command(observer, requested, allowed) || Slice(observer, requested, allowed)
                || Grab(observer, requested, allowed) || held != null && Release(observer, requested, allowed);
        }

        /// <summary>Gives a held scoop priority over dispenser output or release.</summary>
        /// <param name="observer">Observer testing which dispenser is in reach.</param>
        /// <param name="requested">Button to match when dialogue offers the press.</param>
        /// <param name="allowed">Card types allowed to take the press.</param>
        /// <returns>True if a scoop source claimed the press, even if the container was full or busy.</returns>
        private bool Scoop(HoverObserver observer, InteractionButton requested, DialogueActionPriority allowed)
        {
            if (held == null || held.CarryContainers == null || held.CarryContainers.Length == 0)
                return false;
            ObjectContainer receiver = null;
            ObjectDispenser selected = null;
            InteractionButton selectedButton = null;
            float distance = float.PositiveInfinity;
            // Look for the closest compatible dispenser for any container on the held item.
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
                        || !targeting.Eligible(observer, source, out float score) || !Nearer(source, selected, score, distance))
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
            // A shot can scoop once. Only a direct button press can start repeat scoops.
            if (InteractionProjectileInput.Active)
                return true;
            scoopReceiver = selected.Settings.Mode == DispenseMode.ContinuousOutput ? receiver : null;
            dispensing = scoopReceiver != null ? selected : null;
            dispenseAction = selectedButton.Id;
            nextDispense = Time.time + selected.Settings.Interval;
            return true;
        }

        /// <summary>Gets the press or tool action that can drive this card.</summary>
        /// <param name="pair">Card and its bound button.</param>
        /// <param name="requested">Button to match, or null for ordinary input.</param>
        /// <param name="allowed">Card types allowed in this pass.</param>
        /// <returns>Usable button for this card, or null if the press cannot reach it.</returns>
        private InteractionButton Pending(KeyValuePair<ObjectInteraction, InteractionButton> pair, InteractionButton requested, DialogueActionPriority allowed)
        {
            InteractionButton button = input.Read(pair.Key, pair.Value, requested,
                pair.Key is ObjectAssemblyProduct);
            return button != null && DialogueActionRules.Allows(pair.Key, allowed) ? button : null;
        }

        /// <summary>Runs a cut step before pickup or release when an eligible Slice has input.</summary>
        /// <param name="observer">Observer providing reach and aim.</param>
        /// <param name="requested">Button to match when dialogue offers the press.</param>
        /// <param name="allowed">Card types allowed to take the press.</param>
        /// <returns>True if the selected Slice advanced a step.</returns>
        private bool Slice(HoverObserver observer, InteractionButton requested, DialogueActionPriority allowed)
        {
            // Test aim only for unfinished sequences with a pending press.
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

        /// <summary>Selects a targeted command, then checks whether release or a nearer pickup wins over dispenser output.</summary>
        /// <param name="observer">Observer providing reach, aim and carry state.</param>
        /// <param name="requested">Button to match when dialogue offers the press.</param>
        /// <param name="allowed">Card types allowed to take the press.</param>
        /// <returns>True if the selected interaction ran or accepted a request.</returns>
        private bool Command(HoverObserver observer, InteractionButton requested, DialogueActionPriority allowed)
        {
            // Find the closest available command that the player can target.
            ObjectInteraction selected = null;
            InteractionButton selectedButton = null;
            float distance = float.PositiveInfinity;
            foreach (KeyValuePair<ObjectInteraction, InteractionButton> pair in bindings)
                if (Pending(pair, requested, allowed) is InteractionButton button && CanCommand(pair.Key, button)
                    && !pair.Key.transform.IsChildOf(observer.Player) && targeting.Command(observer, pair.Key, held, out float score)
                    && Nearer(pair.Key, selected, score, distance))
                {
                    selected = pair.Key;
                    selectedButton = button;
                    distance = score;
                }
            // A world dispenser yields to release or a closer Grab on the same press.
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

        /// <summary>Checks whether the command accepts input before testing reach and aim.</summary>
        /// <param name="feature">Card with a pending press.</param>
        /// <param name="button">Button that would drive the card.</param>
        /// <returns>True if the interaction can run, accept a request or supply an item to the world.</returns>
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

        /// <summary>Starts the selected spray and tracks it if it needs the button to stay held.</summary>
        /// <param name="spray">Emitter selected for this press.</param>
        /// <param name="button">Button that started the spray.</param>
        /// <returns>True if the emitter accepted the request.</returns>
        private bool StartSpray(ObjectSpraySauce spray, InteractionButton button)
        {
            if (!spray.Request(button))
                return false;
            if (spraying != null && spraying != spray)
                spraying.StopEmission();
            // Timed bursts finish on their own when the player releases the button or looks away.
            spraying = spray.Settings.Emission == SprayEmissionMode.Hold ? spray : null;
            sprayAction = button.Id;
            return true;
        }

        /// <summary>Withdraws one world output and tracks it if the button can repeat.</summary>
        /// <param name="observer">Observer that targeted the dispenser.</param>
        /// <param name="dispenser">Supply selected for this press.</param>
        /// <param name="button">Button that selects the output mode.</param>
        /// <returns>True if at least one item was withdrawn.</returns>
        private bool StartDispenser(HoverObserver observer, ObjectDispenser dispenser, InteractionButton button)
        {
            // A weapon impact requests one batch. It cannot start a held output.
            DispenseMode mode = dispenser.OutputMode(button.Id);
            if (InteractionProjectileInput.Active)
                return dispenser.TryTakeShot(observer, mode, InteractionProjectileInput.Tool, InteractionProjectileInput.Velocity);
            if (!dispenser.TryTake(observer, mode, out _))
                return false;
            // Start the repeat timer only for continuous output.
            scoopReceiver = null;
            dispensing = dispenser != null && mode == DispenseMode.ContinuousOutput ? dispenser : null;
            dispenseAction = button.Id;
            if (dispensing != null)
                nextDispense = Time.time + dispensing.Settings.Interval;
            return true;
        }

        /// <summary>Repeats dispenser output while the button stays held and the source stays in reach.</summary>
        /// <param name="observer">Observer providing the player and camera for the reach check.</param>
        /// <param name="consumed">Action ID already used by dialogue this pass.</param>
        private void AdvanceDispenser(HoverObserver observer, Guid consumed)
        {
            if (InteractionProjectileInput.Active || dispensing == null)
                return;
            // A new press must choose a target again, even if the player tapped between frames.
            if (!input.Usable || Time.timeScale <= 0f || dispensing.OutputMode(dispenseAction) != DispenseMode.ContinuousOutput
                || !bindings.ContainsKey(dispensing) || input.Find(dispenseAction) is not { Held: true, Pending: false }
                || consumed == dispenseAction || !targeting.Eligible(observer, dispensing, out _))
            {
                dispensing = null;
                scoopReceiver = null;
                return;
            }
            if (scoopReceiver != null && scoopReceiver.IsScooping)
                return;
            // Take one output this pass. Read the next interval before callbacks can clear the dispenser.
            if (performed || Time.time < nextDispense)
                return;
            nextDispense = Time.time + dispensing.Settings.Interval;
            performed = scoopReceiver != null ? held != null && scoopReceiver.TryScoop(dispensing, held)
                : dispensing.TryTake(observer, DispenseMode.ContinuousOutput, out _);
            if (!performed)
                dispensing = null;
        }

        /// <summary>Tries a deposit, then Throw or Drop for the held object.</summary>
        /// <param name="observer">Camera defining the release aim.</param>
        /// <param name="requested">Button to match when the caller provides one.</param>
        /// <param name="allowed">Card types allowed to take the press.</param>
        /// <param name="allowDeposit">Whether a container may claim the release before Throw or Drop.</param>
        /// <returns>True if the press triggered a deposit or release.</returns>
        private bool Release(HoverObserver observer, InteractionButton requested, DialogueActionPriority allowed, bool allowDeposit = true)
        {
            // A deposit wins when it shares the release button and can accept the item.
            ObjectContainer container = null;
            SliceCarryGroup group = held.GetComponent<SliceCarryGroup>();
            float distance = float.PositiveInfinity;
            if (allowDeposit && group == null)
                foreach (KeyValuePair<ObjectInteraction, InteractionButton> pair in bindings)
                    if (pair.Key is ObjectContainer candidate && Pending(pair, requested, allowed) != null && candidate.CanStore(held)
                        && targeting.Eligible(observer, candidate, out float score) && Nearer(candidate, container, score, distance))
                    {
                        container = candidate;
                        distance = score;
                    }
            if (container != null && container.Store(held))
            {
                held = null;
                return true;
            }
            // Throw wins when both release actions are pressed. Grab and Drop can share a button.
            ObjectRelease selected = null;
            foreach (KeyValuePair<ObjectInteraction, InteractionButton> pair in bindings)
                if (pair.Key is ObjectRelease release && Pending(pair, requested, allowed) != null && release.Available(InteractionChannels.Release)
                    && release.Grab == held && (selected == null || release.Kind == SingleInteractionKind.Throw))
                    selected = release;
            if (selected == null)
                return false;
            selected.Signal(InteractionMoment.Started);
            selected.Execute(observer.View.transform);
            // Keep the slot while a sequential throw leaves other slices in the hand.
            bool stillHeld = selected.Grab != null && selected.Grab.IsHeld;
            if (!stillHeld)
                group?.ReleaseMembers(selected.PhysicsSettings);
            selected.Signal(InteractionMoment.Completed);
            if (!stillHeld)
                held = null;
            return true;
        }

        /// <summary>Finds the best pickup for the press and tries to take it.</summary>
        /// <param name="observer">Observer providing reach, aim and carry state.</param>
        /// <param name="requested">Button to match when dialogue offers the press.</param>
        /// <param name="allowed">Card types allowed to take the press.</param>
        /// <returns>True if a pickup started.</returns>
        private bool Grab(HoverObserver observer, InteractionButton requested, DialogueActionPriority allowed)
        {
            ObjectInteraction selected = FindPickup(observer, requested, allowed, out InteractionButton button);
            return TakePickup(observer, selected, button);
        }

        /// <summary>Finds the preferred pickup, or a nearer Grab sharing the press with world output.</summary>
        /// <param name="observer">Observer providing reach, aim and carry state.</param>
        /// <param name="requested">Button to match when dialogue offers the press.</param>
        /// <param name="allowed">Card types allowed to claim the press.</param>
        /// <param name="selectedButton">Button used by the winning pickup.</param>
        /// <param name="competing">Dispenser button the pickup must share, or null for ordinary selection.</param>
        /// <param name="maximumDistance">Squared distance the candidate must be below.</param>
        /// <returns>Preferred pickup, or null if none can take the press.</returns>
        private ObjectInteraction FindPickup(HoverObserver observer, InteractionButton requested, DialogueActionPriority allowed,
            out InteractionButton selectedButton, InteractionButton competing = null, float maximumDistance = float.PositiveInfinity)
        {
            ObjectInteraction selected = null;
            selectedButton = null;
            float distance = float.PositiveInfinity;
            foreach (KeyValuePair<ObjectInteraction, InteractionButton> pair in bindings)
            {
                if (Pending(pair, requested, allowed) is not InteractionButton button || pair.Key.transform.IsChildOf(observer.Player)
                    || competing != null && (pair.Key is not ObjectGrab || !button.SharesPress(competing)))
                    continue;
                // An occupied slot permits only objects that fit another slot on the weapon wheel.
                float score = float.PositiveInfinity;
                if (held != null && !held.CanRack(pair.Key switch
                    {
                        ObjectGrab other when !other.IsHeld => other.gameObject,
                        ObjectDispenser supply => supply.Settings.Prefab,
                        _ => null
                    }))
                    continue;
                bool eligible = pair.Key switch
                {
                    ObjectGrab grab => retrieval.Contains(grab) ? retrieval.Eligible(grab, observer, targeting, out score)
                        : grab.Available(InteractionChannels.Grab) && !grab.IsHeld && targeting.Eligible(observer, grab, retrieval, out score),
                    ObjectDispenser dispenser => dispenser.OutputMode(button.Id) == DispenseMode.ToHand && dispenser.CanTake() && targeting.Eligible(observer, dispenser, out score),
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

        /// <summary>Hands the winning pickup to the interaction that can add it to the carry slot.</summary>
        /// <param name="observer">Observer whose player receives the object.</param>
        /// <param name="selected">Selected Grab, assembly product or dispenser.</param>
        /// <param name="button">Button that selected the pickup.</param>
        /// <returns>True if the slot was filled or the assembly hold began.</returns>
        private bool TakePickup(HoverObserver observer, ObjectInteraction selected, InteractionButton button)
        {
            // An assembly may charge first. Other pickups can fill the slot immediately.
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

        #endregion

        #endregion
    }
}
