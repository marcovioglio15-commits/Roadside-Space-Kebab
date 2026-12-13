using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Chooses the actions the player uses for movement, camera and tools.</summary>
    [CreateAssetMenu(fileName = "PlayerInput", menuName = "Player Studio/Input Preset")]
    public sealed class PlayerInputPreset : ScriptableObject
    {
        #region Serialized Fields

        [Header("Movement")]
        [Tooltip("Vector2 Value action for movement. PlayerInput finds its copy by action ID.")]
        [SerializeField]
        private InputActionReference movementAction;

        [Header("Jump")]
        [Tooltip("Button for jump. Leave empty when the player does not jump.")]
        [SerializeField]
        private InputActionReference jumpAction;

        [Header("Crouch")]
        [Tooltip("Button for crouch. Set hold or toggle behavior in Locomotion.")]
        [SerializeField]
        private InputActionReference crouchAction;

        [Header("Camera")]
        [Tooltip("Vector2 action for pointer movement. Use delta bindings such as Mouse Delta.")]
        [SerializeField]
        private InputActionReference lookDeltaAction;

        [Tooltip("Vector2 action for continuous turning, such as a stick. Holding it keeps the view turning.")]
        [SerializeField]
        private InputActionReference lookRateAction;

        [Tooltip("Button to lock or release the camera cursor. Leave empty to skip this command.")]
        [SerializeField]
        private InputActionReference cursorToggleAction;

        [Header("Tools")]
        [Tooltip("Actions for using, reloading and selecting tools.")]
        [SerializeField]
        private PlayerToolInputSettings tools = new PlayerToolInputSettings();

        #endregion

        #region Properties

        /// <summary>Tool actions that PlayerTools looks up in the player's current action asset.</summary>
        public PlayerToolInputSettings Tools => tools;

        #endregion

        #region Methods

        #region Configuration

        /// <summary>Reads the saved movement action ID so the bridge can find the player's copy.</summary>
        /// <param name="actionId">Receives the stable action ID used to find the player's own instance.</param>
        /// <param name="warning">Receives a missing-reference or incompatible action-type warning.</param>
        /// <returns>True when the assigned action describes a continuous two-axis value.</returns>
        public bool TryGetMovementId(out Guid actionId, out string warning)
        {
            InputAction action = movementAction != null ? movementAction.action : null;
            actionId = Guid.Empty;
            warning = string.Empty;
            if (action == null || action.type != InputActionType.Value || action.expectedControlType != "Vector2")
            {
                warning = "Assign a movement action with Action Type Value and Control Type Vector2.";
                return false;
            }

            // Renaming an action or its map leaves its serialized ID unchanged.
            actionId = action.id;
            return true;
        }

        /// <summary>Checks the optional jump reference and reads its action ID.</summary>
        /// <param name="actionId">Receives the action ID, or Guid.Empty when no jump is assigned.</param>
        /// <param name="warning">Receives a warning for an assigned action with the wrong type.</param>
        /// <returns>True for an empty optional reference or a Button action.</returns>
        public bool TryGetJumpId(out Guid actionId, out string warning)
        {
            actionId = Guid.Empty;
            warning = string.Empty;
            if (jumpAction == null)
                return true;
            if (jumpAction.action == null || jumpAction.action.type != InputActionType.Button)
            {
                warning = "Assign a Jump action with Action Type Button, or leave the optional reference empty.";
                return false;
            }

            actionId = jumpAction.action.id;
            return true;
        }

        /// <summary>Checks the optional crouch reference and reads its action ID.</summary>
        /// <param name="actionId">Receives the configured Button ID or an empty optional role.</param>
        /// <param name="warning">Receives an incompatible action warning.</param>
        /// <returns>True when crouch is unassigned or uses a Button action.</returns>
        public bool TryGetCrouchId(out Guid actionId, out string warning)
        {
            return TryGetOptionalId(crouchAction, true, out actionId, out warning);
        }

        /// <summary>Checks the camera action assignments and reads the IDs the rig will resolve.</summary>
        /// <param name="delta">Receives the displacement action ID, or empty when unassigned.</param>
        /// <param name="rate">Receives the rate action ID, or empty when unassigned.</param>
        /// <param name="toggle">Receives the cursor Button ID, or empty when unassigned.</param>
        /// <param name="warning">Receives an incompatible assigned action warning.</param>
        /// <returns>True when all assigned camera roles use compatible controls.</returns>
        public bool TryGetLookIds(out Guid delta, out Guid rate, out Guid toggle, out string warning)
        {
            delta = Guid.Empty;
            rate = Guid.Empty;
            toggle = Guid.Empty;
            if (!TryGetOptionalId(lookDeltaAction, false, out delta, out warning)
                || !TryGetOptionalId(lookRateAction, false, out rate, out warning))
                return false;
            // Keep pointer delta and turn rate on separate actions because they use different units.
            if (lookDeltaAction != null && !PlayerLookActionCompatibility.IsCompatible(lookDeltaAction.action, true)
                || lookRateAction != null && !PlayerLookActionCompatibility.IsCompatible(lookRateAction.action, false)
                || delta != Guid.Empty && delta == rate)
            {
                warning = "Use separate Look Delta actions with pointer delta bindings and Look Rate actions with continuous bindings such as a stick.";
                return false;
            }
            return TryGetOptionalId(cursorToggleAction, true, out toggle, out warning);
        }

        /// <summary>Reads the ID of an optional button or Vector2 action after checking its type.</summary>
        /// <param name="reference">Reference configured in the Input preset.</param>
        /// <param name="button">True for a Button role. False for a Vector2 role.</param>
        /// <param name="id">Receives the configured ID or empty.</param>
        /// <param name="warning">Receives a missing or incompatible action warning.</param>
        /// <returns>True for an empty role or a compatible assigned action.</returns>
        private static bool TryGetOptionalId(InputActionReference reference, bool button, out Guid id, out string warning)
        {
            id = Guid.Empty;
            warning = string.Empty;
            if (reference == null)
                return true;
            InputAction action = reference.action;
            if (action == null || (button ? action.type != InputActionType.Button
                : action.type == InputActionType.Button || action.expectedControlType != "Vector2"))
            {
                warning = button ? "Optional button roles require a Button action." : "Look actions require a Vector2 Value or Pass Through action.";
                return false;
            }
            id = action.id;
            return true;
        }

        #endregion

        #endregion
    }
}
