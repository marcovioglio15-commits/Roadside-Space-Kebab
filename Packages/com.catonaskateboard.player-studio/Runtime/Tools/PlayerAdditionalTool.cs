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
            return Tool.TryValidateAdditional(out warning);
        }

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
}

