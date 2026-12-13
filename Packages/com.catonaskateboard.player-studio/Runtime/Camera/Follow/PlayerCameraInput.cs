using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Reads pointer, stick and cursor actions from the PlayerInput assigned to the camera.</summary>
    internal sealed class PlayerCameraInput : IDisposable
    {
        #region State

        private readonly PlayerButtonBinding cursor = new PlayerButtonBinding();
        private PlayerInput owner;
        private InputAction delta;
        private InputAction rate;
        private Vector2 pendingDelta;
        private Vector2 currentRate;
        private bool interrupted;

        #endregion

        #region Methods

        #region Connection

        /// <summary>Finds the preset's action IDs in the current player's input asset and starts listening.</summary>
        /// <param name="input">Existing input owner initialized by Unity.</param>
        /// <param name="preset">Input role references for this player.</param>
        /// <param name="warning">Receives a missing owner or action warning.</param>
        /// <returns>True when at least one configured look action is available.</returns>
        public bool Connect(PlayerInput input, PlayerInputPreset preset, out string warning)
        {
            // Unhook the old input before connecting the new asset.
            Dispose();
            warning = "Camera look needs an active PlayerInput and Input preset.";
            if (input == null || !input.isActiveAndEnabled || input.actions == null || preset == null)
                return false;
            if (!preset.TryGetLookIds(out Guid deltaId, out Guid rateId, out Guid toggleId, out warning))
                return false;
            delta = deltaId != Guid.Empty ? input.actions.FindAction(deltaId) : null;
            rate = rateId != Guid.Empty ? input.actions.FindAction(rateId) : null;
            InputAction toggle = toggleId != Guid.Empty ? input.actions.FindAction(toggleId) : null;
            if ((deltaId != Guid.Empty && delta == null) || (rateId != Guid.Empty && rate == null)
                || (toggleId != Guid.Empty && toggle == null) || (delta == null && rate == null))
            {
                warning = "Assign at least one Look action whose ID exists in this player's action asset.";
                return false;
            }
            if (delta != null && !PlayerLookActionCompatibility.IsCompatible(delta, true)
                || rate != null && !PlayerLookActionCompatibility.IsCompatible(rate, false)
                || toggle != null && toggle.type != InputActionType.Button)
            {
                warning = "PlayerInput Look Delta needs displacement, Look Rate needs continuous Vector2 values, and Cursor must be a Button.";
                Dispose();
                return false;
            }
            owner = input;
            cursor.Bind(toggle);
            InputSystem.onAfterUpdate += Capture;
            InputSystem.onActionChange += HandleActionChange;
            warning = string.Empty;
            return true;
        }

        /// <summary>Stops listening and clears any unread look input.</summary>
        public void Dispose()
        {
            InputSystem.onAfterUpdate -= Capture;
            InputSystem.onActionChange -= HandleActionChange;
            cursor.Bind(null);
            DiscardPending();
            owner = null;
            delta = null;
            rate = null;
        }

        #endregion

        #region Consumption

        /// <summary>Reads pointer motion once and adds the turn from the held stick over this frame.</summary>
        /// <param name="settings">Validated sensitivities and inversion.</param>
        /// <param name="duration">Elapsed frame duration used only for rate input.</param>
        /// <param name="toggle">Whether the cursor toggle was pressed.</param>
        /// <param name="wasInterrupted">Whether input was dropped or disabled since the last read.</param>
        /// <returns>Yaw and pitch displacement in degrees, or zero while input is inactive.</returns>
        public Vector2 Read(in PlayerCameraSettings settings, float duration, out bool toggle, out bool wasInterrupted)
        {
            // Clear the accumulated pointer motion after reading so a camera frame cannot use it twice.
            bool active = owner != null && owner.isActiveAndEnabled && owner.inputIsActive;
            bool deltaActive = active && IsAvailable(delta);
            bool rateActive = active && IsAvailable(rate);
            toggle = cursor.Consume(active, owner != null ? owner.actions : null).Pressed;
            if (!deltaActive && !rateActive)
                DiscardPending();
            wasInterrupted = interrupted;
            interrupted = false;
            Vector2 command = Scale(deltaActive ? pendingDelta : Vector2.zero,
                rateActive ? currentRate : Vector2.zero, settings, duration);
            pendingDelta = Vector2.zero;
            return command;
        }

        /// <summary>Converts mouse displacement and stick turn rate to degrees of rotation.</summary>
        /// <param name="delta">Accumulated pointer displacement since the previous simulation step.</param>
        /// <param name="rate">Current stick deflection, limited to the unit circle.</param>
        /// <param name="settings">Sensitivity and inversion settings.</param>
        /// <param name="duration">Elapsed simulation seconds, applied only to rate input.</param>
        /// <returns>Yaw and pitch displacement in degrees.</returns>
        internal static Vector2 Scale(Vector2 delta, Vector2 rate, in PlayerCameraSettings settings, float duration)
        {
            // Apply frame time to the stick rate only. Pointer input is already a distance.
            Vector2 change = Vector2.Scale(delta, settings.DeltaSensitivity)
                + Vector2.Scale(Vector2.ClampMagnitude(rate, 1f), settings.RateSensitivity) * duration;
            change.y *= settings.InvertY ? 1f : -1f;
            return change;
        }

        /// <summary>Drops unread look input when capture is lost, the game pauses or the action is disabled.</summary>
        public void DiscardPending()
        {
            // The next input update can read a held stick again. Old pointer movement is discarded.
            pendingDelta = currentRate = Vector2.zero;
            interrupted = true;
        }

        /// <summary>Checks that the action is enabled and still belongs to this PlayerInput asset.</summary>
        /// <param name="action">Optional role resolved during connection.</param>
        /// <returns>True when the role still belongs to the validated active owner.</returns>
        private bool IsAvailable(InputAction action)
        {
            return action != null && action.enabled && action.actionMap.asset == owner.actions;
        }

        #endregion

        #region Input Updates

        /// <summary>Collects the final delta and rate once per gameplay input update.</summary>
        private void Capture()
        {
            // BeforeRender can hold the previous delta, so skip it to avoid turning twice.
            if ((InputState.currentUpdateType & (InputUpdateType.Dynamic | InputUpdateType.Fixed | InputUpdateType.Manual)) == 0)
                return;
            if (owner == null || !owner.isActiveAndEnabled || !owner.inputIsActive)
            {
                DiscardPending();
                return;
            }

            // The Input System already adds pointer events within this update. Read the total once.
            pendingDelta = IsAvailable(delta) ? pendingDelta + delta.ReadValue<Vector2>() : Vector2.zero;
            currentRate = IsAvailable(rate) ? rate.ReadValue<Vector2>() : Vector2.zero;
        }

        /// <summary>Clears pending motion when an action or map is disabled, even between camera frames.</summary>
        /// <param name="changed">Action or map named by the event.</param>
        /// <param name="change">Input System action lifecycle notification.</param>
        private void HandleActionChange(object changed, InputActionChange change)
        {
            switch (change)
            {
                case InputActionChange.ActionDisabled:
                    if (changed == delta || changed == rate)
                        DiscardPending();
                    break;
                case InputActionChange.ActionMapDisabled:
                    if (changed == delta?.actionMap || changed == rate?.actionMap)
                        DiscardPending();
                    break;
            }
        }

        #endregion

        #endregion
    }
}
