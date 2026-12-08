using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Binds a carried weapon to an independent arm and fire action.</summary>
    [Serializable]
    public sealed class PlayerAdditionalTool
    {
        #region Fields

        [Header("Additional Weapon")]
        [Tooltip("Tool identity exposed to interaction filters while its object is held. Use Animation plays relative to this arm.")]
        public PlayerTool Tool;

        [Tooltip("Existing arm relative to the player root. Keep it outside the main tool hierarchy.")]
        public string ArmPath = string.Empty;

        [Tooltip("Held object's position relative to the arm, in metres.")]
        public Vector3 Position;

        [Tooltip("Held object's rotation relative to the arm, in degrees.")]
        public Vector3 Rotation;

        [Tooltip("Button resolved in this player's active Input Actions asset.")]
        public InputActionReference Fire;

        [Tooltip("Aim each shot at the point under the gameplay cursor.")]
        public bool AutoAim = true;

        [Tooltip("Maximum distance in metres used by the cursor ray.")]
        [Range(0.5f, 150f)]
        public float AimDistance = 35f;

        [Header("Secondary Arm")]
        [Tooltip("Optional visual prefab or imported model placed at the arm origin.")]
        public GameObject ArmModel;

        [Tooltip("Carry several objects using this additional tool and cycle the active one.")]
        public bool WeaponRotation;

        [Tooltip("Button for next, or a signed Axis for switching in both directions.")]
        public InputActionReference SwitchWeapon;

        [Tooltip("Place parked objects at explicit arm-local offsets from the active pose.")]
        public bool FixedSlots;

        [Tooltip("Parked slot positions in metres, relative to the active pose.")]
        public Vector3[] ParkedPositions = { Vector3.right * 0.12f };

        [Tooltip("Maximum number of objects on the wheel, including the active one.")]
        [Range(2, 12)]
        public int Capacity = 4;

        [Tooltip("Distance from the active slot to the wheel centre in arm-local X.")]
        [Range(0.01f, 1f)]
        public float Radius = 0.1f;

        [Tooltip("Seconds to move objects between slots.")]
        [Range(0.05f, 2f)]
        public float SwitchDuration = 0.22f;

        [Tooltip("Turn the secondary arm model around its local Z axis during a switch.")]
        public bool RotateArmModel;

        [Tooltip("Let the wheel follow view turns with a small delay. All slots keep their spacing.")]
        public bool SmoothRotation;

        [Tooltip("How quickly the wheel follows turns, adjusts its aim and extends after an obstacle clears.")]
        [Range(1f, 40f)]
        public float RotationResponse = 20f;

        [Tooltip("Maximum angular delay from the current view, in degrees.")]
        [Range(0.1f, 30f)]
        public float MaximumRotationLag = 5f;

        #endregion

        #region Methods

        #region Validation

        /// <summary>Checks this entry before it can bind an independent arm.</summary>
        /// <param name="warning">Receives the first missing or invalid setting.</param>
        /// <returns>True when the arm, input and aiming settings are usable.</returns>
        internal bool TryValidate(out string warning)
        {
            // Projectile configuration belongs to the held object. Only use animation is shared.
            warning = "Assign an additional tool, an arm below the player, a Button action and a finite carry pose.";
            if (Tool == null || string.IsNullOrWhiteSpace(ArmPath)
                || Fire == null || Fire.action == null || Fire.action.type != InputActionType.Button
                || !float.IsFinite(Position.sqrMagnitude) || !float.IsFinite(Rotation.sqrMagnitude)
                || AutoAim && (!float.IsFinite(AimDistance) || AimDistance <= 0f))
                return false;
            if (WeaponRotation)
            {
                warning = "Choose a separate switch Button or Axis, valid slots and a positive switch duration.";
                if (SwitchWeapon == null || !SupportsSwitch(SwitchWeapon.action)
                    || SwitchWeapon.action.id == Fire.action.id || !float.IsFinite(SwitchDuration) || SwitchDuration <= 0f)
                    return false;
                if (FixedSlots)
                {
                    if (ParkedPositions == null || ParkedPositions.Length == 0)
                        return false;
                    foreach (Vector3 position in ParkedPositions)
                        if (!float.IsFinite(position.sqrMagnitude))
                            return false;
                }
                else if (Capacity < 2 || Capacity > 12 || !float.IsFinite(Radius) || Radius <= 0f)
                    return false;
                warning = "Wheel smoothing needs a positive response and an angular delay up to 30 degrees.";
                if (SmoothRotation && !PlayerToolArmSettings.ValidRotation(RotationResponse, MaximumRotationLag))
                    return false;
            }
            return Tool.TryValidateAdditional(out warning);
        }

        /// <summary>Accepts a next button or a signed axis from the player's action asset.</summary>
        /// <param name="action">Switch action under consideration.</param>
        /// <returns>True when the switch can read the action as a button or scalar.</returns>
        public static bool SupportsSwitch(InputAction action) => action != null && (action.type == InputActionType.Button
            || action.expectedControlType == "Axis");

        #endregion

        #endregion
    }

    /// <summary>Receives the independent weapon action while a carried object owns the slot.</summary>
    public interface IPlayerAdditionalWeapon
    {
        /// <summary>Whether the object still holds the weapon slot and can receive input.</summary>
        bool IsEquipped { get; }

        /// <summary>Advances the weapon's press, hold and release behavior.</summary>
        /// <param name="action">Resolved private player action.</param>
        /// <returns>True when a new shot started and should play the tool animation.</returns>
        bool UpdateFire(InputAction action);

        /// <summary>Cancels a waiting press and stops active emission immediately.</summary>
        void StopFire();

        /// <summary>Returns the object to its ordinary interactions after the player releases its slot.</summary>
        void Unequipped();
    }

    /// <summary>Supplies the held shape used to retract a rotating weapon rack as a unit.</summary>
    public interface IPlayerAdditionalWeaponClearance
    {
        #region Methods

        /// <summary>Resolves the weapon's presentation rotation before the rack checks its pose.</summary>
        /// <param name="pose">Unobstructed position and rotation of this slot.</param>
        /// <returns>Slot pose with the weapon's presentation rotation.</returns>
        Pose PrepareRackPose(Pose pose);

        /// <summary>Measures how far this weapon can extend from a common retracted position.</summary>
        /// <param name="start">Retracted pose of this slot.</param>
        /// <param name="forward">Normalized direction of extension.</param>
        /// <param name="distance">Maximum extension in metres.</param>
        /// <returns>Clear travel in metres, or a negative value when the starting pose overlaps.</returns>
        float RackTravel(Pose start, Vector3 forward, float distance);

        #endregion
    }
}

