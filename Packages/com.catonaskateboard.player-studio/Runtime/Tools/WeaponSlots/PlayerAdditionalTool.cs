using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Sets the arm, input, and carry slots for objects used as additional tools.</summary>
    [Serializable]
    public sealed class PlayerAdditionalTool
    {
        #region Fields

        [Header("Additional Weapon")]
        [Tooltip("Tool asset used for interaction checks and the arm's use animation.")]
        public PlayerTool Tool;

        [Tooltip("Path from the player to a separate arm outside the main tool branch.")]
        public string ArmPath = string.Empty;

        [Tooltip("Held object's position relative to the arm, in metres.")]
        public Vector3 Position;

        [Tooltip("Held object's rotation relative to the arm, in degrees.")]
        public Vector3 Rotation;

        [Tooltip("Fire button from the player's input actions.")]
        public InputActionReference Fire;

        [Tooltip("Aim at the target along the center of the gameplay view.")]
        public bool AutoAim = true;

        [Tooltip("Maximum reach of the aim ray in metres.")]
        [Range(0.5f, 150f)]
        public float AimDistance = 35f;

        [Header("Secondary Arm")]
        [Tooltip("Optional prefab or model shown at the arm origin.")]
        public GameObject ArmModel;

        [Tooltip("Carry several objects with this tool and switch which one is active.")]
        public bool WeaponRotation;

        [Tooltip("Button for next, or an Axis that switches in either direction.")]
        public InputActionReference SwitchWeapon;

        [Tooltip("Use saved parked offsets in place of the wheel layout.")]
        public bool FixedSlots;

        [Tooltip("Parked slot positions in metres, relative to the active pose.")]
        public Vector3[] ParkedPositions = { Vector3.right * 0.12f };

        [Tooltip("Maximum number of carried objects, including the active one. Fixed slots also need a parked position for each extra object.")]
        [Range(2, 12)]
        public int Capacity = 4;

        [Tooltip("Distance from the active slot to the wheel center along the arm's X axis.")]
        [Range(0.01f, 1f)]
        public float Radius = 0.1f;

        [Tooltip("Seconds to move objects between slots.")]
        [Range(0.05f, 2f)]
        public float SwitchDuration = 0.22f;

        [Tooltip("Turn the secondary arm model around its local Z axis during a switch.")]
        public bool RotateArmModel;

        [Tooltip("Let the wheel lag behind view turns while keeping the slots together.")]
        public bool SmoothRotation;

        [Tooltip("How quickly the wheel follows aim and returns after clearing an obstacle.")]
        [Range(1f, 40f)]
        public float RotationResponse = 20f;

        [Tooltip("Maximum angular delay from the current view, in degrees.")]
        [Range(0.1f, 30f)]
        public float MaximumRotationLag = 5f;

        #endregion

        #region Methods

        #region Validation

        /// <summary>Checks the arm path, input, and any enabled carry slots before binding.</summary>
        /// <param name="warning">Explains the first problem with the setup.</param>
        /// <returns>True when the additional tool setup can be used.</returns>
        internal bool TryValidate(out string warning)
        {
            // The held object provides firing behavior. This entry supplies its arm, pose, and input.
            warning = "Assign an additional tool, an arm below the player, a Button action and a finite carry pose.";
            if (Tool == null || string.IsNullOrWhiteSpace(ArmPath)
                || Fire == null || Fire.action == null || Fire.action.type != InputActionType.Button
                || !float.IsFinite(Position.sqrMagnitude) || !float.IsFinite(Rotation.sqrMagnitude)
                || AutoAim && (!float.IsFinite(AimDistance) || AimDistance <= 0f))
                return false;
            if (WeaponRotation)
            {
                // Rotating several objects needs a separate switch action and a valid layout.
                warning = "Choose a separate switch Button or Axis and a positive switch duration.";
                if (SwitchWeapon == null || !SupportsSwitch(SwitchWeapon.action)
                    || SwitchWeapon.action.id == Fire.action.id || !float.IsFinite(SwitchDuration) || SwitchDuration <= 0f)
                    return false;
                if (Capacity < 2 || Capacity > 12)
                {
                    warning = "Capacity must be between 2 and 12, including the active weapon.";
                    return false;
                }
                if (FixedSlots)
                {
                    warning = "Parked Slots needs at least one position with finite offsets.";
                    if (ParkedPositions == null || ParkedPositions.Length == 0)
                        return false;
                    foreach (Vector3 position in ParkedPositions)
                        if (!float.IsFinite(position.sqrMagnitude))
                            return false;
                }
                else if (!float.IsFinite(Radius) || Radius <= 0f)
                {
                    warning = "Radius must be finite and greater than zero.";
                    return false;
                }
                warning = "Wheel smoothing needs a positive response and an angular delay up to 30 degrees.";
                if (SmoothRotation && !PlayerToolArmSettings.ValidRotation(RotationResponse, MaximumRotationLag))
                    return false;
            }
            return Tool.TryValidateAdditional(out warning);
        }

        /// <summary>Checks whether the action can switch carried objects.</summary>
        /// <param name="action">Switch action under consideration.</param>
        /// <returns>True for a Button or an action with an Axis value.</returns>
        public static bool SupportsSwitch(InputAction action) => action != null && (action.type == InputActionType.Button
            || action.expectedControlType == "Axis");

        #endregion

        #endregion
    }
}
