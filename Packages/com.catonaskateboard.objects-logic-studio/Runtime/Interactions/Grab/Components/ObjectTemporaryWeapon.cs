using System;
using CatOnASkateboard.PlayerStudio;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Connects a carried object to an additional weapon entry in Player Studio.</summary>
    [Serializable]
    public sealed class TemporaryWeaponSettings
    {
        #region Fields

        [Header("Additional Weapon")]
        [Tooltip("Tool identity configured under Additional Weapons in the player's Tools preset.")]
        public PlayerTool Tool;

        #endregion
    }

    /// <summary>Equips the object itself as the weapon and forwards fire input to its spray interaction.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(ObjectGrab))]
    [AddComponentMenu("Objects Logic Studio/Temporary Weapon")]
    public sealed class ObjectTemporaryWeapon : ObjectExtendedInteraction, IPlayerAdditionalWeapon, IPlayerAdditionalWeaponClearance
    {
        #region Fields

        [Header("Temporary Weapon")]
        [Tooltip("Additional player weapon this object uses during Grab.")]
        [SerializeField]
        private TemporaryWeaponSettings settings = new TemporaryWeaponSettings();

        #endregion
        #region State

        private ObjectGrab grab;
        private ObjectSpraySauce spray;
        private PlayerTools player;
        private double pressedAt;
        private bool waiting;
        private bool continuous;
        private bool rotating;

        #endregion
        #region Properties

        /// <summary>Tool binding saved on this object's interaction.</summary>
        public TemporaryWeaponSettings Settings => settings;

        /// <summary>Identifies this card in Object Logic Studio.</summary>
        public override ExtendedInteractionKind Kind => ExtendedInteractionKind.TemporaryWeapon;

        /// <summary>Whether the current grab still allows this card to own the weapon.</summary>
        public bool IsEquipped => player != null && grab != null && grab.IsHeld
            && Available(InteractionChannels.Continuous, settings.Tool);

        /// <summary>Whether the rack owns world clearance for this grab.</summary>
        internal bool UsesRackClearance => rotating && IsEquipped;

        /// <summary>Keeps the card's start effect active only while this weapon is equipped.</summary>
        internal override bool VfxRunning => IsEquipped;

        #endregion
        #region Methods
        #region Equip And Release

        /// <summary>Claims the additional arm after Grab acquires its body.</summary>
        /// <param name="owner">Grab currently holding the object.</param>
        /// <param name="tools">Tools belonging to the grabbing player.</param>
        /// <returns>True when this object is equipped as an additional weapon.</returns>
        internal bool Equip(ObjectGrab owner, PlayerTools tools)
        {
            // Resolve the payload once per pickup. A weapon can be equipped without a projectile interaction.
            if (tools == null || settings?.Tool == null || !Available(InteractionChannels.Continuous, settings.Tool)
                || !tools.EquipAdditionalWeapon(settings.Tool, transform, this))
                return false;
            grab = owner;
            player = tools;
            rotating = tools.RotatingAdditionalArm;
            TryGetComponent(out spray);
            if (spray != null)
                spray.SetWeapon(player, settings.Tool);
            Signal(InteractionMoment.Started);
            return player != null;
        }

        /// <summary>Restores ordinary interactions before Grab changes the body state.</summary>
        internal void Release()
        {
            // The player calls StopFire while withdrawing the slot and restoring its arm.
            PlayerTools previous = player;
            if (previous != null)
                previous.ReleaseAdditionalWeapon(transform);
            // The player normally calls Unequipped. A destroyed player can no longer do so.
            if (grab != null)
                Unequipped();
        }

        /// <summary>Aligns the carried spray nozzle with the same trajectory used by its droplets.</summary>
        /// <param name="pose">Position and rotation of the independent arm.</param>
        /// <returns>Carry pose used by the normal Grab collision solver.</returns>
        internal Pose PointOutlet(Pose pose)
        {
            return spray != null ? spray.PointOutlet(pose) : pose;
        }

        /// <summary>Shares the nozzle rotation with the rack before its world sweep.</summary>
        /// <param name="pose">Unobstructed position and rotation of this slot.</param>
        /// <returns>Pose with the nozzle pointing along the launch.</returns>
        Pose IPlayerAdditionalWeaponClearance.PrepareRackPose(Pose pose) => PointOutlet(pose);

        /// <summary>Uses the carried object's cached shapes while the rack finds a common retraction.</summary>
        /// <param name="start">Slot pose at the rack's retracted origin.</param>
        /// <param name="forward">Normalized direction of extension.</param>
        /// <param name="distance">Maximum travel shared by the remaining slots.</param>
        /// <returns>Allowed travel, or a negative value when the starting pose overlaps.</returns>
        float IPlayerAdditionalWeaponClearance.RackTravel(Pose start, Vector3 forward, float distance)
        {
            return grab != null ? grab.RackTravel(start, forward, distance) : distance;
        }

        /// <summary>Withdraws the weapon's input and restores spray interaction when its slot closes.</summary>
        public void Unequipped()
        {
            // Clear state before notifying listeners that may disable or release the object.
            ObjectGrab previous = grab;
            player = null;
            grab = null;
            waiting = continuous = false;
            ObjectSpraySauce payload = spray;
            spray = null;
            if (payload != null)
                payload.SetWeapon(null, null);
            if (rotating && previous != null && previous.IsHeld)
                previous.Cancel();
            Signal(InteractionMoment.Completed);
        }

        /// <summary>Releases the arm if the weapon card is disabled during Grab.</summary>
        private void OnDisable()
        {
            Release();
        }

        #endregion
        #region Firing

        /// <summary>Distinguishes a brief tap from a hold using scaled gameplay time.</summary>
        /// <param name="action">Resolved private action for the additional weapon.</param>
        /// <returns>True when a burst or continuous stream started.</returns>
        public bool UpdateFire(InputAction action)
        {
            // An equipped object without a payload still carries the tool identity.
            if (spray == null || !IsEquipped || !spray.CanContinue())
            {
                StopFire();
                return false;
            }
            SprayWeaponFire fire = spray.Settings.WeaponFire;
            if (continuous && !action.IsPressed())
            {
                continuous = false;
                spray.StopEmission();
            }
            if (action.WasPressedThisFrame())
            {
                if (fire.Mode == SprayWeaponFireMode.Continuous)
                    return action.IsPressed() && StartContinuous(fire);
                pressedAt = Time.timeAsDouble;
                waiting = true;
            }
            if (!waiting)
                return false;
            bool exceeded = Time.timeAsDouble - pressedAt >= fire.HoldThreshold;
            // A release can be reported in the same frame as the initial press.
            if (!action.IsPressed())
            {
                waiting = false;
                return !exceeded && action.WasReleasedThisFrame() && spray.FireWeapon(fire.BurstDuration);
            }
            if (!exceeded)
                return false;
            waiting = false;
            return StartContinuous(fire);
        }

        /// <summary>Starts one continuous stream for this press.</summary>
        /// <param name="fire">Optional maximum emission time.</param>
        /// <returns>True when the equipped payload accepted fire.</returns>
        private bool StartContinuous(SprayWeaponFire fire)
        {
            continuous = spray.FireWeapon(fire.LimitContinuous ? fire.MaximumDuration : float.PositiveInfinity);
            return continuous;
        }

        /// <summary>Clears the weapon input without altering liquid already in flight.</summary>
        public void StopFire()
        {
            // Clearing the press also prevents a held button from resuming after input is re-enabled.
            waiting = continuous = false;
            if (spray != null)
                spray.StopEmission();
        }

        #endregion
        #region Validation

        /// <summary>Checks the applied tool binding and local Grab dependency.</summary>
        /// <param name="warning">Receives the first missing dependency.</param>
        /// <returns>True when the applied card can equip a configured player.</returns>
        public override bool TryValidate(out string warning)
        {
            return TryValidate(settings, out warning);
        }

        /// <summary>Validates an independent proposal against its prefab.</summary>
        /// <param name="proposal">Tool reference being applied.</param>
        /// <param name="warning">Receives the reason Apply cannot proceed.</param>
        /// <returns>True when Grab and the additional weapon identity are assigned.</returns>
        public bool TryValidate(TemporaryWeaponSettings proposal, out string warning)
        {
            warning = !TryGetComponent<ObjectGrab>(out _) ? "Add Grab before Temporary Weapon."
                : proposal?.Tool == null ? "Select an additional weapon from Player Studio." : string.Empty;
            return warning.Length == 0;
        }

        #endregion
        #endregion
    }
}

