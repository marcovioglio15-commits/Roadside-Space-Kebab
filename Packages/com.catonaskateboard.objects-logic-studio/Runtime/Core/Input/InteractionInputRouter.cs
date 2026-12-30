using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Finds the observer's PlayerInput and shares one buffered button per action.</summary>
    internal sealed class InteractionInputRouter
    {
        #region State

        private readonly Dictionary<Guid, InteractionButton> buttons = new Dictionary<Guid, InteractionButton>();
        private PlayerInput input;
        private Transform player;
        private float nextSearch;
        private Guid toolActionId;
        private InteractionButton toolButton;

        #endregion

        #region Properties

        /// <summary>Action asset used by the current PlayerInput.</summary>
        internal InputActionAsset Asset { get; private set; }
        /// <summary>Changes when the player or runtime action asset changes.</summary>
        internal int Revision { get; private set; }
        /// <summary>Whether the current PlayerInput can send actions.</summary>
        internal bool Usable => input != null && input.isActiveAndEnabled && input.inputIsActive && Asset != null;

        #endregion

        #region Methods

        #region Context

        /// <summary>Checks the active player's actions and retries a missing PlayerInput once per second.</summary>
        /// <param name="root">Player root selected by the observer.</param>
        internal void Refresh(Transform root)
        {
            if (player != root)
            {
                Reset();
                player = root;
            }
            if (input == null && player != null && Time.unscaledTime >= nextSearch)
            {
                nextSearch = Time.unscaledTime + 1f;
                input = player.GetComponentInChildren<PlayerInput>();
            }
            InputActionAsset current = input != null && input.isActiveAndEnabled ? input.actions : null;
            if (Asset == current)
                return;
            ClearBindings();
            Asset = current;
            Revision++;
        }

        /// <summary>Clears the player and its action subscriptions before a new context is selected.</summary>
        internal void Reset()
        {
            ClearBindings();
            player = null;
            input = null;
            Asset = null;
            nextSearch = 0f;
            Revision++;
        }

        #endregion

        #region Buttons

        /// <summary>Uses the reference's action ID to bind the matching Button in the player's asset.</summary>
        /// <param name="reference">Configured Button action reference.</param>
        /// <returns>A shared buffered button, or null when the reference cannot be bound.</returns>
        internal InteractionButton Bind(InputActionReference reference)
        {
            return reference != null && reference.action != null ? Bind(reference.action.id) : null;
        }

        /// <summary>Finds or creates one buffered button for this action ID.</summary>
        /// <param name="identity">Stable ID from a configured action or captured tool contact.</param>
        /// <returns>Buffered button, or null if the current asset has no matching Button.</returns>
        private InteractionButton Bind(Guid identity)
        {
            if (Asset == null || identity == Guid.Empty)
                return null;
            if (Find(identity) is InteractionButton existing)
                return existing;
            InputAction action = Asset.FindAction(identity);
            if (action == null || action.type != InputActionType.Button)
                return null;
            InteractionButton button = new InteractionButton(action);
            buttons.Add(identity, button);
            return button;
        }

        /// <summary>Refreshes the Use Tool button when the current request uses a different action ID.</summary>
        internal void PrepareToolAction()
        {
            // A hit uses the action ID from launch, even if the player has changed tools.
            Guid identity = InteractionProjectileInput.Active ? InteractionProjectileInput.ActionId : HoverObserver.ActiveTools?.UseActionId ?? Guid.Empty;
            if (identity == toolActionId)
                return;
            toolActionId = identity;
            toolButton = Bind(identity);
        }

        /// <summary>Tries the interaction's own button first, then Use Tool if it lists allowed tools.</summary>
        /// <param name="feature">Interaction that can accept the current player or the captured hit.</param>
        /// <param name="targeting">Button resolved from this feature's configured action.</param>
        /// <param name="requested">Optional press that must share its action or physical control.</param>
        /// <param name="includePressed">True to allow the initial press before a configured Hold performs.</param>
        /// <returns>Button that supplied the request, or null if no route passed.</returns>
        internal InteractionButton Read(ObjectInteraction feature, InteractionButton targeting, InteractionButton requested = null, bool includePressed = false)
        {
            if (feature == null || targeting == null)
                return null;
            InteractionButton selected = targeting;
            if (!Matches(selected, requested, includePressed))
                selected = toolButton != targeting && Matches(toolButton, requested, includePressed)
                    && (feature.ToolRequirement is { HasExplicitTools: true }
                        || InteractionProjectileInput.Active && feature is ObjectSlice { Settings: { WeaponHitOnly: true } }) ? toolButton : null;
            return selected != null && InteractionProjectileInput.Allows(feature) ? selected : null;
        }

        /// <summary>Checks whether the main button or an allowed Use Tool button is enabled.</summary>
        /// <param name="feature">Interaction whose tool requirement enables the additional route.</param>
        /// <param name="targeting">Configured Button in the private action asset.</param>
        /// <returns>True when at least one route is enabled.</returns>
        internal bool HasEnabledAction(ObjectInteraction feature, InteractionButton targeting)
        {
            // A disabled targeting action can still have an enabled Use Tool route.
            return targeting is { Enabled: true } || targeting != null && toolButton is { Enabled: true }
                && feature.ToolRequirement is { HasExplicitTools: true } && feature.RequestToolAllowed;
        }

        /// <summary>Checks whether this button came from the current Use Tool route.</summary>
        /// <param name="button">Button that supplied the selected press.</param>
        /// <returns>True when it matches the current tool route.</returns>
        internal bool IsToolAction(InteractionButton button) => button == toolButton;

        /// <summary>Checks whether the button has an eligible press and matches any requested control.</summary>
        /// <param name="button">Candidate input route.</param>
        /// <param name="requested">Optional action or physical control to match.</param>
        /// <param name="includePressed">Whether initial actuation can start a hold.</param>
        /// <returns>True when the button has an eligible signal.</returns>
        private static bool Matches(InteractionButton button, InteractionButton requested, bool includePressed)
        {
            return button != null && (button.Pending || includePressed && button.Pressed)
                && (requested == null || button.SharesPress(requested));
        }

        /// <summary>Clears the one action ID an earlier driver consumed.</summary>
        /// <param name="identity">Resolved action ID, or an empty ID when no input was consumed.</param>
        internal void Consume(Guid identity)
        {
            if (identity != Guid.Empty)
                Find(identity)?.Clear();
        }

        /// <summary>Clears all requests that used the same action or physical button.</summary>
        /// <param name="consumed">Button already assigned to a dialogue or prioritized action.</param>
        internal void Consume(InteractionButton consumed)
        {
            if (consumed == null)
                return;
            foreach (InteractionButton button in buttons.Values)
                if ((button.Pending || button.Pressed) && button.SharesPress(consumed))
                    button.Clear();
        }

        /// <summary>Finds an already buffered action without subscribing to a new input.</summary>
        /// <param name="identity">Stable ID of the action selected during arbitration.</param>
        /// <returns>The existing button, or null when no interaction uses this action.</returns>
        internal InteractionButton Find(Guid identity)
        {
            return buttons.TryGetValue(identity, out InteractionButton button) ? button : null;
        }

        /// <summary>Finds the cached button for a configured action without subscribing to it.</summary>
        /// <param name="reference">Imported action reference.</param>
        /// <returns>The cached button, or null when the reference is unresolved.</returns>
        internal InteractionButton Find(InputActionReference reference)
        {
            return reference != null && reference.action != null ? Find(reference.action.id) : null;
        }

        /// <summary>Discards all buffered presses after one arbitration pass.</summary>
        internal void ClearSignals()
        {
            // A press that matched no target expires at the end of the pass.
            foreach (InteractionButton button in buttons.Values)
                button.Clear();
        }

        /// <summary>Unhooks the old action callbacks before the observer rebuilds its bindings.</summary>
        internal void ClearBindings()
        {
            foreach (InteractionButton button in buttons.Values)
                button.Dispose();
            buttons.Clear();
            toolActionId = Guid.Empty;
            toolButton = null;
        }

        #endregion

        #endregion
    }
}
