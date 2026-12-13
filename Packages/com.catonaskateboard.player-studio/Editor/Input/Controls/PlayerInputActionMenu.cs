using System;
using UnityEditor;
using UnityEngine.InputSystem;
using CatOnASkateboard.StudioInput.Editor;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Filters the action picker by the type of player input being assigned.</summary>
    internal static class PlayerInputActionMenu
    {
        #region Filters

        private static readonly Func<InputAction, bool> buttons = action => IsCompatible(action, "jumpAction");
        private static readonly Func<InputAction, bool> movement = action => IsCompatible(action, "movementAction");
        private static readonly Func<InputAction, bool> delta = action => IsCompatible(action, "lookDeltaAction");
        private static readonly Func<InputAction, bool> rate = action => IsCompatible(action, "lookRateAction");

        #endregion

        #region Methods

        #region Controls

        /// <summary>Opens a picker showing actions that can fill this input field.</summary>
        /// <param name="serialized">Preset or draft containing the action field.</param>
        /// <param name="name">Serialized input field name.</param>
        internal static void Draw(SerializedObject serialized, string name)
        {
            StudioInputActionMenu.Draw(serialized, name, name, name switch
            {
                "jumpAction" or "crouchAction" or "cursorToggleAction" => buttons,
                "movementAction" => movement,
                "lookDeltaAction" => delta,
                _ => rate
            });
        }

        /// <summary>Checks the action type and whether Look uses delta or rate input.</summary>
        /// <param name="action">Imported action configuration.</param>
        /// <param name="role">Requested player input field.</param>
        /// <returns>True when the action can supply the input the field expects.</returns>
        private static bool IsCompatible(InputAction action, string role)
        {
            // Check saved bindings so a device can be assigned while disconnected.
            if (role is "jumpAction" or "crouchAction" or "cursorToggleAction")
                return action.type == InputActionType.Button;
            if (action.type == InputActionType.Button || action.expectedControlType != "Vector2"
                || role == "movementAction" && action.type != InputActionType.Value)
                return false;
            return role == "movementAction" || PlayerLookActionCompatibility.IsCompatible(action, role == "lookDeltaAction");
        }

        #endregion

        #endregion
    }
}
