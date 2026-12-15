using System;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Keeps press and performed signals until the observer chooses which interaction uses them.</summary>
    internal sealed class InteractionButton : IDisposable
    {
        #region State

        private readonly InputAction action;
        private bool pending;
        private bool pressed;
        private InputControl control;
        private int consumedPulse = -1;

        #endregion

        #region Properties

        /// <summary>Action ID used to find this binding again after a rebuild.</summary>
        internal Guid Id => action.id;
        /// <summary>Whether this action has a performed signal or an unconsumed projectile hit.</summary>
        internal bool Pending => InteractionProjectileInput.Active
            ? action.enabled && InteractionProjectileInput.Matches(action) && consumedPulse != InteractionProjectileInput.Serial
            : pending && action.enabled && !InteractionProjectileInput.Blocks(action);
        /// <summary>Whether the press started, even if a configured Hold has not performed yet.</summary>
        internal bool Pressed => InteractionProjectileInput.Active ? Pending : pressed && action.enabled && !InteractionProjectileInput.Blocks(action);
        /// <summary>Whether the owning PlayerInput currently enables this action.</summary>
        internal bool Enabled => action.enabled;
        /// <summary>Whether the player still holds the button or the current hit supplies its press.</summary>
        internal bool Held => InteractionProjectileInput.Active ? Pending : action.enabled && action.IsPressed() && !InteractionProjectileInput.Blocks(action);

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Listens to the Button action already owned by PlayerInput.</summary>
        /// <param name="action">Button from the current player's runtime action asset.</param>
        internal InteractionButton(InputAction action)
        {
            this.action = action;
            // Keep the held control after a rebuild so it remains reserved through release.
            control = action.activeControl;
            action.started += Started;
            action.performed += Performed;
            InputSystem.onActionChange += ActionChanged;
        }

        /// <summary>Detaches callbacks when input ownership or registered features change.</summary>
        public void Dispose()
        {
            action.performed -= Performed;
            action.started -= Started;
            InputSystem.onActionChange -= ActionChanged;
            pending = pressed = false;
        }

        #endregion

        #region Signals

        /// <summary>Records the start of the press before the Input System action performs.</summary>
        /// <param name="context">Input System callback identifying the actual device control.</param>
        private void Started(InputAction.CallbackContext context)
        {
            // Assembly can start its own hold timer as soon as the button is down.
            pressed = true;
            control = context.control;
        }

        /// <summary>Keeps a performed event for dispatch even if the player already released the button.</summary>
        /// <param name="context">Input System callback for this button.</param>
        private void Performed(InputAction.CallbackContext context)
        {
            pending = true;
            pressed = true;
            control = context.control;
        }

        /// <summary>Recognizes the same physical press even when two actions have different stable IDs.</summary>
        /// <param name="other">Pending button owned by the competing driver.</param>
        /// <returns>True for the same action or the same device control in this dispatch pass.</returns>
        internal bool SharesPress(InteractionButton other)
        {
            // While processing a projectile, match its action and ignore the last physical control.
            return other != null && (ReferenceEquals(action, other.action)
                || !InteractionProjectileInput.Active && (action.activeControl ?? control) != null
                    && ReferenceEquals(action.activeControl ?? control, other.action.activeControl ?? other.control));
        }

        /// <summary>Prevents a disabled and re-enabled map from replaying an old button event.</summary>
        /// <param name="changed">Action or map whose state changed.</param>
        /// <param name="change">Input System ownership notification.</param>
        private void ActionChanged(object changed, InputActionChange change)
        {
            // Clear on disable. A normal release can still leave a performed event for this pass.
            if ((change == InputActionChange.ActionDisabled && ReferenceEquals(changed, action))
                || (change == InputActionChange.ActionMapDisabled && ReferenceEquals(changed, action.actionMap)))
                pending = pressed = false;
        }

        /// <summary>Consumes the current virtual hit or clears the physical press for this pass.</summary>
        internal void Clear()
        {
            // Save the hit serial and keep any pending physical press for the normal input pass.
            if (InteractionProjectileInput.Active)
            {
                if (InteractionProjectileInput.Matches(action))
                    consumedPulse = InteractionProjectileInput.Serial;
                return;
            }
            pending = pressed = false;
        }

        #endregion

        #endregion
    }
}
