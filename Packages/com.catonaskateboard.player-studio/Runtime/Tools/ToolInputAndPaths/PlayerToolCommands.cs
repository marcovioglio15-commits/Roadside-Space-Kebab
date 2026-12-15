using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Listens to the player's actions and passes them to tool selection, use, and reload.</summary>
    internal sealed class PlayerToolCommands : IDisposable
    {
        #region State

        private readonly PlayerTools owner;
        private readonly PlayerInput input;
        private readonly PlayerToolInputSettings settings;
        private readonly bool switching;
        private InputActionAsset bound;
        private InputAction[] selection = Array.Empty<InputAction>();
        private InputAction activate;
        private InputAction reload;

        #endregion

        #region Methods

        #region Binding

        /// <summary>Connects the tool roles to this player's input asset.</summary>
        /// <param name="tools">Runtime module receiving commands.</param>
        /// <param name="playerInput">PlayerInput that owns the active action instances.</param>
        /// <param name="roles">Optional input preset roles.</param>
        /// <param name="allowSwitching">False for single-tool players.</param>
        internal PlayerToolCommands(PlayerTools tools, PlayerInput playerInput, PlayerToolInputSettings roles, bool allowSwitching)
        {
            owner = tools;
            input = playerInput;
            settings = roles;
            switching = allowSwitching;
            Refresh();
        }

        /// <summary>Moves subscriptions when PlayerInput changes or stops using its active asset.</summary>
        internal void Refresh()
        {
            InputActionAsset asset = input != null && input.isActiveAndEnabled && input.inputIsActive ? input.actions : null;
            if (asset == bound)
                return;
            Dispose();
            bound = asset;
            if (asset == null || settings == null)
                return;
            // A single-tool player needs only the use and reload actions.
            selection = switching ? new InputAction[settings.Mode == PlayerToolInputMode.SharedCycle ? 1 : settings.Bindings.Length]
                : Array.Empty<InputAction>();
            for (int index = 0; index < selection.Length; index++)
                selection[index] = Subscribe(settings.Mode == PlayerToolInputMode.SharedCycle ? settings.UseTool : settings.Bindings[index].Action);
            activate = Subscribe(settings.Activate);
            reload = Subscribe(settings.Reload);
        }

        /// <summary>Removes the tool's callbacks from the current input asset.</summary>
        public void Dispose()
        {
            foreach (InputAction action in selection)
                if (action != null)
                    action.performed -= Performed;
            if (activate != null)
                activate.performed -= Performed;
            if (reload != null)
                reload.performed -= Performed;
            selection = Array.Empty<InputAction>();
            activate = reload = null;
            bound = null;
        }

        /// <summary>Subscribes to the player's copy of an action using its saved ID.</summary>
        /// <param name="reference">Optional imported Button role.</param>
        /// <returns>Action being watched, or null if it is unassigned or missing.</returns>
        private InputAction Subscribe(InputActionReference reference)
        {
            InputAction action = reference != null ? bound.FindAction(reference.action.id) : null;
            if (action != null)
                action.performed += Performed;
            return action;
        }

        #endregion

        #region Routing

        /// <summary>Runs a tool command when the player can accept input.</summary>
        /// <param name="context">Button callback from the active input asset.</param>
        private void Performed(InputAction.CallbackContext context)
        {
            if (!owner.IsReady || !owner.isActiveAndEnabled || Time.timeScale <= 0f || !Application.isFocused
                || input == null || !input.isActiveAndEnabled || !input.inputIsActive || input.actions != bound)
                return;
            // Route use and reload first, then cycle or resolve the selected tool binding.
            if (context.action == activate)
                owner.Use();
            else if (context.action == reload)
                owner.Reload();
            else if (settings.Mode == PlayerToolInputMode.SharedCycle)
                owner.Cycle();
            else
                for (int index = 0; index < selection.Length; index++)
                    if (selection[index] == context.action)
                    {
                        owner.Select(settings.Bindings[index].Tool);
                        break;
                    }
        }

        #endregion

        #endregion
    }
}
