using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Guid = System.Guid;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Picks which dialogue uses the HUD and routes its start and advance buttons.</summary>
    internal sealed class DialogueDriver
    {
        #region Types

        /// <summary>Stores the start and advance buttons for one dialogue tree.</summary>
        private sealed class Buttons
        {
            internal readonly Dictionary<InputActionReference, InteractionButton> Starts = new Dictionary<InputActionReference, InteractionButton>();
            internal readonly InteractionButton Advance;

            /// <summary>Connects the selected tree's actions to the current player's input.</summary>
            /// <param name="dialogue">Dialogue with the tree and its trigger actions.</param>
            /// <param name="input">Input router owned by the observer.</param>
            internal Buttons(ObjectDialogue dialogue, InteractionInputRouter input)
            {
                Advance = input.Bind(dialogue.AdvanceAction);
                dialogue.BindStarts(input, Starts);
            }
        }

        #endregion

        #region State

        private readonly InteractionInputRouter input = new InteractionInputRouter();
        private readonly DialogueVisibility visibility = new DialogueVisibility();
        private readonly Dictionary<ObjectDialogue, Buttons> bindings = new Dictionary<ObjectDialogue, Buttons>();
        private ObjectDialogue active;
        private Transform player;
        private int revision = -1;
        private int inputRevision = -1;
        private bool missingHudReported;

        #endregion

        #region Methods

        #region Binding

        /// <summary>Closes the active dialogue and clears bindings when the observer or player changes.</summary>
        internal void Reset()
        {
            if (active != null)
                active.Interrupt();
            active = null;
            input.Reset();
            visibility.Reset();
            bindings.Clear();
            player = null;
            revision = inputRevision = -1;
            missingHudReported = false;
        }

        /// <summary>Refreshes dialogue bindings when the player, input or registered cards change.</summary>
        /// <param name="observer">Observer with the current player.</param>
        private void Bind(HoverObserver observer)
        {
            if (player != observer.Player)
            {
                Reset();
                player = observer.Player;
            }
            input.Refresh(player);
            if (revision == DialogueRegistry.Revision && inputRevision == input.Revision)
                return;
            input.ClearBindings();
            bindings.Clear();
            revision = DialogueRegistry.Revision;
            inputRevision = input.Revision;
            // Only ready dialogues with an advance button can take the HUD.
            foreach (ObjectDialogue dialogue in DialogueRegistry.Items)
                if (dialogue != null && dialogue.Ready)
                {
                    Buttons buttons = new Buttons(dialogue, input);
                    if (buttons.Advance != null)
                        bindings.Add(dialogue, buttons);
                    else
                        Debug.LogWarning("Dialogue advance must be a Button in the Observer player's Input Actions asset.", dialogue);
                }
        }

        #endregion

        #region Dialogue Selection

        /// <summary>Advances a visible page or gives the HUD to the highest-priority ready dialogue.</summary>
        /// <param name="observer">Observer with the current camera, player and HUD.</param>
        /// <param name="singles">Driver for single actions that share the same buttons.</param>
        /// <returns>ID of the button used this frame, or an empty ID if there was none.</returns>
        internal Guid Tick(HoverObserver observer, SingleInteractionDriver singles)
        {
            Bind(observer);
            if (InteractionProjectileInput.Active && active != null && !InteractionProjectileInput.Allows(active))
                return Guid.Empty;
            // Remove presses already used by assembly and unlock actions.
            input.PrepareToolAction();
            input.Consume(singles.AssemblyButton);
            input.Consume(AssemblyInteractionRegistry.Consumed);
            foreach (Guid action in InteractionUnlockRegistry.Consumed)
                input.Consume(action);
            bool ready = observer.DialogueHud != null && observer.DialogueHud.IsOwnedBy(observer);
            if (!ready && bindings.Count > 0 && !missingHudReported)
            {
                Debug.LogWarning("Assign an active saved Dialogue HUD in Objects Logic Studio > Scene Observer.", observer);
                missingHudReported = true;
            }
            if (ready)
                missingHudReported = false;
            if (!input.Usable || !ready || Time.timeScale <= 0f)
            {
                if (active != null && (!input.Usable || !ready))
                    active.Interrupt();
                input.ClearSignals();
                return Guid.Empty;
            }
            if (active != null && (!active.IsSpeaking || !active.CanContinue(player) || !active.CanPresent(observer, visibility, true)
                || !bindings.TryGetValue(active, out Buttons current) || !input.HasEnabledAction(active, current.Advance)))
            {
                active.Interrupt();
                active = null;
            }
            ObjectDialogue selected = null;
            // Keep checking replay ranges even while another dialogue has the HUD.
            foreach (KeyValuePair<ObjectDialogue, Buttons> pair in bindings)
                if (pair.Key != null && InteractionProjectileInput.Allows(pair.Key) && pair.Key.CanStart(player, pair.Value.Starts, input, observer, visibility)
                    && active == null && input.HasEnabledAction(pair.Key, pair.Value.Advance)
                    && (selected == null || pair.Key.Presentation.Priority > selected.Presentation.Priority
                        || pair.Key.Presentation.Priority == selected.Presentation.Priority
                        && EntityId.ToULong(pair.Key.GetEntityId()) < EntityId.ToULong(selected.GetEntityId()))
                    && pair.Key.CanPresent(observer, visibility, false))
                    selected = pair.Key;
            InteractionButton consumed = null;
            // Preferred single actions can take the shared press before this dialogue uses it.
            if (active != null && active.CanInterrupt(player, bindings[active].Starts, input, observer, visibility))
            {
                active.PrepareRequest();
                consumed = ReadStart(active);
                DialoguePolicy policy = active.InterruptionPresentation;
                if (consumed == null || !policy.PreferSingleActions || !singles.TryPrioritize(observer, consumed, policy.PreferredActions))
                {
                    if (consumed != null)
                        InteractionProjectileInput.Confirm(active);
                    active.Begin(observer.DialogueHud);
                }
            }
            else if (active != null && input.Read(active, bindings[active].Advance) is InteractionButton advance)
            {
                consumed = advance;
                if ((!active.Presentation.PreferSingleActions || !singles.TryPrioritize(observer, advance, active.Presentation.PreferredActions))
                    && active.CanAdvance(observer, visibility))
                {
                    InteractionProjectileInput.Confirm(active);
                    active.Advance();
                }
            }
            else if (active == null && selected != null)
            {
                selected.PrepareRequest();
                InteractionButton start = ReadStart(selected);
                bool preferred = start != null && selected.Presentation.PreferSingleActions
                    && singles.TryPrioritize(observer, start, selected.Presentation.PreferredActions);
                if (preferred)
                    consumed = start;
                else
                {
                    if (selected.Begin(observer.DialogueHud))
                        consumed = start;
                    if (selected.IsSpeaking)
                        active = selected;
                }
            }
            if (consumed != null)
                singles.Suppress(consumed);
            input.ClearSignals();
            return consumed?.Id ?? Guid.Empty;
        }

        /// <summary>Reads the button chosen by the starting entry or interruption.</summary>
        /// <param name="dialogue">Dialogue selected for the pending request.</param>
        /// <returns>Button used by the entry, or null for an automatic trigger.</returns>
        private InteractionButton ReadStart(ObjectDialogue dialogue)
        {
            InputActionReference requested = dialogue.RequestedAction;
            return requested != null && bindings[dialogue].Starts.TryGetValue(requested, out InteractionButton button)
                ? input.Read(dialogue, button) : null;
        }

        #endregion

        #endregion
    }
}
