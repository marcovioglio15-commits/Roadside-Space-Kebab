using UnityEngine.InputSystem;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Records jump or crouch changes from the player's action until the motor reads them.</summary>
    internal sealed class PlayerButtonBinding
    {
        #region State

        private InputAction action;
        private bool pressed;
        private bool released;
        private bool held;
        private bool interrupted;

        #endregion

        #region Methods

        #region Connection

        /// <summary>Listens to the new button action and drops anything queued for the old one.</summary>
        /// <param name="source">The player's own optional Button action, or null to disconnect.</param>
        public void Bind(InputAction source)
        {
            // Remove callbacks from the old action before swapping references.
            if (action != null)
            {
                action.started -= Read;
                action.performed -= Read;
                action.canceled -= Read;
                InputSystem.onActionChange -= HandleActionChange;
            }
            action = source;
            Clear();
            if (action == null)
                return;

            // A button already held on reconnect only sets Held.
            held = action.enabled && action.IsPressed();
            action.started += Read;
            action.performed += Read;
            action.canceled += Read;
            InputSystem.onActionChange += HandleActionChange;
        }

        #endregion

        #region Consumption

        /// <summary>Returns press and release once, even if a tap begins and ends between motor updates.</summary>
        /// <param name="ownerActive">Whether the bridge and its PlayerInput still own an active connection.</param>
        /// <param name="asset">Current PlayerInput action asset used to check the binding.</param>
        /// <returns>Pending edges and held state, or an empty signal when the connection is inactive.</returns>
        public PlayerButtonSignal Consume(bool ownerActive, InputActionAsset asset)
        {
            // Drop old input if PlayerInput has changed assets or disabled the action.
            if (!ownerActive || action == null || !action.enabled || action.actionMap.asset != asset)
            {
                Clear();
                return default;
            }

            PlayerButtonSignal signal = new PlayerButtonSignal(pressed, released, held, interrupted);
            pressed = released = interrupted = false;
            return signal;
        }

        /// <summary>Clears the button and tells the motor to drop its buffered input on the next read.</summary>
        private void Clear()
        {
            pressed = released = held = false;
            interrupted = true;
        }

        #endregion

        #region Events

        /// <summary>Records when the action becomes pressed or released.</summary>
        /// <param name="context">Input callback used to read the current pressed state.</param>
        private void Read(InputAction.CallbackContext context)
        {
            // Started and Performed can arrive for the same press. Compare with Held to count it once.
            bool isPressed = !context.canceled && context.action.IsPressed();
            pressed |= isPressed && !held;
            released |= !isPressed && held;
            held = isPressed;
        }

        /// <summary>Clears a queued press even if a map is disabled and re-enabled between motor ticks.</summary>
        /// <param name="changed">Action or map whose enabled state changed.</param>
        /// <param name="change">Input System event describing the action change.</param>
        private void HandleActionChange(object changed, InputActionChange change)
        {
            // Disabling an action clears the whole request. An ordinary release still leaves a tap to read.
            if ((change == InputActionChange.ActionDisabled && changed == action)
                || (change == InputActionChange.ActionMapDisabled && changed == action.actionMap))
                Clear();
        }

        #endregion

        #endregion
    }
}
