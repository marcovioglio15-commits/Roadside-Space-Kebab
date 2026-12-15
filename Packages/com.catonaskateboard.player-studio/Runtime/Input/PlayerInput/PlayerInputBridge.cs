using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Passes movement, jump and crouch from the assigned PlayerInput to the motor.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Player Studio/Player Input Bridge")]
    public sealed class PlayerInputBridge : MonoBehaviour
    {
        #region Serialized Fields

        [Header("Connection")]
        [Tooltip("Player Host whose master preset selects the movement, jump and crouch actions. Reconnect if the host changes during Play.")]
        [SerializeField]
        private PlayerHost host;

        [Tooltip("PlayerInput that runs the actions for this player. Set Behavior to Invoke C Sharp Events.")]
        [SerializeField]
        private PlayerInput playerInput;

        #endregion

        #region Runtime State

        private readonly PlayerButtonBinding crouchBinding = new PlayerButtonBinding();
        private readonly PlayerButtonBinding jumpBinding = new PlayerButtonBinding();
        private InputAction movementAction;
        private Vector2 movement;
        private bool hasStarted;
        private string connectionWarning = string.Empty;

        #endregion

        #region Properties

        /// <summary>Assigned player. The motor checks that it belongs to the same host.</summary>
        public PlayerHost Host => host;

        /// <summary>Latest movement input. Returns zero if the bridge or action is inactive.</summary>
        public Vector2 Movement => IsConnected && movementAction.enabled ? movement : Vector2.zero;

        /// <summary>Whether the bridge still listens to the current PlayerInput action asset.</summary>
        public bool IsConnected => isActiveAndEnabled && playerInput != null && playerInput.isActiveAndEnabled
            && movementAction != null && movementAction.actionMap.asset == playerInput.actions;

        /// <summary>Last connection error for runtime inspection.</summary>
        public string ConnectionWarning => connectionWarning;

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Waits until enabled PlayerInput components have initialized their action instances.</summary>
        private void Start()
        {
            hasStarted = true;
            ConnectAndReport();
        }

        /// <summary>Restores subscriptions when an already started bridge is enabled again.</summary>
        private void OnEnable()
        {
            // Start handles the first connection after PlayerInput has initialized.
            if (hasStarted)
                ConnectAndReport();
        }

        /// <summary>Stops listening and clears cached input when the bridge is disabled.</summary>
        private void OnDisable()
        {
            Disconnect();
        }

        #endregion

        #region Connection

        /// <summary>Connects on start or re-enable and logs any setup problem.</summary>
        private void ConnectAndReport()
        {
            if (!TryConnect(out string warning))
                Debug.LogWarning(warning, this);
        }

        /// <summary>Connects to the assigned actions. Call again after changing the setup in Play mode.</summary>
        /// <param name="warning">First missing or invalid part of the setup.</param>
        /// <returns>True if movement and any assigned buttons are connected.</returns>
        public bool TryConnect(out string warning)
        {
            // Unhook the old actions before looking up the current ones.
            Disconnect();
            if (!TryResolve(out movementAction, out warning) || !host.MasterPreset.InputPreset.TryGetJumpId(out System.Guid jumpId, out warning)
                || !TryResolveButton(jumpId, out InputAction jumpAction, out warning)
                || !host.MasterPreset.InputPreset.TryGetCrouchId(out System.Guid crouchId, out warning)
                || !TryResolveButton(crouchId, out InputAction crouchAction, out warning))
            {
                Disconnect();
                connectionWarning = warning;
                return false;
            }

            // Cache movement when it changes or is canceled.
            jumpBinding.Bind(jumpAction);
            crouchBinding.Bind(crouchAction);
            movementAction.performed += ReadMovement;
            movementAction.canceled += ReadMovement;
            movement = movementAction.enabled ? movementAction.ReadValue<Vector2>() : Vector2.zero;
            connectionWarning = string.Empty;
            return true;
        }

        /// <summary>Finds movement by ID in the action asset used by this PlayerInput.</summary>
        /// <param name="action">Movement action for the assigned player.</param>
        /// <param name="warning">First setup issue that prevents movement input.</param>
        /// <returns>True if the action is a Value action that reads a Vector2 in Play mode.</returns>
        private bool TryResolve(out InputAction action, out string warning)
        {
            action = null;
            warning = string.Empty;
            if (!Application.isPlaying || !isActiveAndEnabled || playerInput == null || !playerInput.isActiveAndEnabled
                || playerInput.actions == null || host == null || host.MasterPreset == null || host.MasterPreset.InputPreset == null)
            {
                warning = "Connect an active PlayerInput and a Player Host with an Input preset during Play.";
                return false;
            }

            if (playerInput.notificationBehavior != PlayerNotifications.InvokeCSharpEvents)
            {
                warning = "Set PlayerInput Behavior to Invoke C Sharp Events to avoid name-based message dispatch.";
                return false;
            }

            if (!host.MasterPreset.InputPreset.TryGetMovementId(out System.Guid actionId, out warning))
                return false;

            // The action ID stays the same when the action or its map is renamed.
            InputAction candidate = playerInput.actions.FindAction(actionId);
            if (candidate == null || candidate.type != InputActionType.Value || candidate.expectedControlType != "Vector2")
            {
                warning = "The assigned PlayerInput must contain the preset's Value / Vector2 movement action ID.";
                return false;
            }

            action = candidate;
            return true;
        }

        /// <summary>Finds the assigned Jump or Crouch button in the player's action asset.</summary>
        /// <param name="actionId">Button ID from the preset. An empty ID leaves the button unassigned.</param>
        /// <param name="action">Matching Button action, or null if unassigned.</param>
        /// <param name="warning">Message if the assigned action is missing or has the wrong type.</param>
        /// <returns>True if the ID is empty or points to a Button action.</returns>
        private bool TryResolveButton(System.Guid actionId, out InputAction action, out string warning)
        {
            action = null;
            warning = string.Empty;
            if (actionId == System.Guid.Empty)
                return true;

            action = playerInput.actions.FindAction(actionId);
            if (action != null && action.type == InputActionType.Button)
                return true;

            warning = "The assigned PlayerInput must contain the preset's assigned Button action ID.";
            return false;
        }

        /// <summary>Gives the motor the jump changes since its last read and clears those changes.</summary>
        /// <returns>Pending press and release, plus whether jump is held.</returns>
        public PlayerButtonSignal ConsumeJump()
        {
            return jumpBinding.Consume(IsConnected, playerInput != null ? playerInput.actions : null);
        }

        /// <summary>Gives the motor the crouch changes since its last read and clears those changes.</summary>
        /// <returns>Pending press and release, plus whether crouch is held.</returns>
        public PlayerButtonSignal ConsumeCrouch()
        {
            return crouchBinding.Consume(IsConnected, playerInput != null ? playerInput.actions : null);
        }

        /// <summary>Removes the bridge callbacks and clears cached input. PlayerInput still owns the actions.</summary>
        private void Disconnect()
        {
            // Unhook the cached action even if PlayerInput has switched assets.
            if (movementAction != null)
            {
                movementAction.performed -= ReadMovement;
                movementAction.canceled -= ReadMovement;
            }

            jumpBinding.Bind(null);
            crouchBinding.Bind(null);
            movementAction = null;
            movement = Vector2.zero;
        }

        #endregion

        #region Input Capture

        /// <summary>Saves the latest movement value and clears it when the action is canceled.</summary>
        /// <param name="context">Movement callback from this PlayerInput.</param>
        private void ReadMovement(InputAction.CallbackContext context)
        {
            movement = context.canceled ? Vector2.zero : context.ReadValue<Vector2>();
        }

        #endregion

        #endregion
    }
}
