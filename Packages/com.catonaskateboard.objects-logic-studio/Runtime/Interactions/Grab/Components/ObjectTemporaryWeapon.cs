using System;
using CatOnASkateboard.PlayerStudio;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Chooses the Player Studio weapon slot used by a carried object.</summary>
    [Serializable]
    public sealed class TemporaryWeaponSettings
    {
        #region Fields

        [Header("Additional Weapon")]
        [Tooltip("Tool selected from Additional Weapons in the player's Tools preset.")]
        public PlayerTool Tool;

        #endregion
    }

    /// <summary>Equips the held object in a weapon slot and sends fire input to its spray, when present.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(ObjectGrab))]
    [AddComponentMenu("Objects Logic Studio/Temporary Weapon")]
    public sealed class ObjectTemporaryWeapon : ObjectExtendedInteraction, IPlayerAdditionalWeapon, IPlayerAdditionalWeaponClearance
    {
        #region Fields

        [Header("Temporary Weapon")]
        [Tooltip("Player Studio weapon slot to use while this object is held.")]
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

        /// <summary>Saved tool used when the object equips.</summary>
        public TemporaryWeaponSettings Settings => settings;

        /// <summary>Identifies the Temporary Weapon card in the interaction stack.</summary>
        public override ExtendedInteractionKind Kind => ExtendedInteractionKind.TemporaryWeapon;

        /// <summary>True while the player holds the item and its weapon action is available.</summary>
        public bool IsEquipped => player != null && grab != null && grab.IsHeld
            && Available(InteractionChannels.Continuous, settings.Tool);

        /// <summary>True when the weapon wheel checks obstacles for this held object.</summary>
        internal bool UsesRackClearance => rotating && IsEquipped;

        /// <summary>Keeps the looping effect active while the weapon is equipped.</summary>
        internal override bool VfxRunning => IsEquipped;

        #endregion
        #region Methods
        #region Equip And Release

        /// <summary>Asks Player Studio for a weapon slot after Grab picks up the body.</summary>
        /// <param name="owner">Grab holding the body.</param>
        /// <param name="tools">Tools component on the player who picked it up.</param>
        /// <returns>True if the weapon stayed equipped after the start signal.</returns>
        internal bool Equip(ObjectGrab owner, PlayerTools tools)
        {
            if (tools == null || settings?.Tool == null || !Available(InteractionChannels.Continuous, settings.Tool)
                || !tools.EquipAdditionalWeapon(settings.Tool, transform, this))
                return false;
            grab = owner;
            player = tools;
            rotating = tools.RotatingAdditionalArm;
            // A slot works without a spray. Only spray objects need fire input here.
            TryGetComponent(out spray);
            if (spray != null)
                spray.SetWeapon(player, settings.Tool);
            Signal(InteractionMoment.Started);
            return player != null;
        }

        /// <summary>Gives the weapon slot back before Grab releases the body.</summary>
        internal void Release()
        {
            // Player Tools stops fire and closes the slot.
            PlayerTools previous = player;
            if (previous != null)
                previous.ReleaseAdditionalWeapon(transform);
            // Clear the link here if the player is gone or could not close the slot.
            if (grab != null)
                Unequipped();
        }

        /// <summary>Aims the spray nozzle along the drop path before checking obstacles.</summary>
        /// <param name="pose">Position and rotation from the player's weapon arm.</param>
        /// <returns>Pose with a corrected spray aim, or the input pose for other objects.</returns>
        internal Pose PointOutlet(Pose pose)
        {
            return spray != null ? spray.PointOutlet(pose) : pose;
        }

        /// <summary>Aims the nozzle before the weapon wheel checks clearance.</summary>
        /// <param name="pose">Slot pose before obstacle checks.</param>
        /// <returns>Slot pose adjusted for spray aim.</returns>
        Pose IPlayerAdditionalWeaponClearance.PrepareRackPose(Pose pose) => PointOutlet(pose);

        /// <summary>Uses Grab's shape cache to check how far this wheel slot can extend.</summary>
        /// <param name="start">Slot pose with the wheel pulled back.</param>
        /// <param name="forward">Unit direction of extension.</param>
        /// <param name="distance">Travel already allowed by the other slots.</param>
        /// <returns>Allowed metres of travel, or a negative value if the starting pose overlaps.</returns>
        float IPlayerAdditionalWeaponClearance.RackTravel(Pose start, Vector3 forward, float distance)
        {
            return grab != null ? grab.RackTravel(start, forward, distance) : distance;
        }

        /// <summary>Disconnects weapon input and returns Spray Sauce to ordinary use when the slot closes.</summary>
        public void Unequipped()
        {
            // Drop the references first. Cancelling Grab can call this method again.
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

        /// <summary>Releases the slot if the weapon card is disabled while held.</summary>
        private void OnDisable()
        {
            Release();
        }

        #endregion
        #region Firing

        /// <summary>Starts a burst on a short tap or a stream on a long press, depending on fire mode.</summary>
        /// <param name="action">Fire action from the active Player Studio slot.</param>
        /// <returns>True if this update started an emission.</returns>
        public bool UpdateFire(InputAction action)
        {
            // A weapon can stay in its slot even when it cannot spray.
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
            // Handle a tap even if press and release happen in the same frame.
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

        /// <summary>Starts a stream with the configured time limit, if enabled.</summary>
        /// <param name="fire">Settings for the weapon's spray duration.</param>
        /// <returns>True if Spray Sauce accepted the request.</returns>
        private bool StartContinuous(SprayWeaponFire fire)
        {
            continuous = spray.FireWeapon(fire.LimitContinuous ? fire.MaximumDuration : float.PositiveInfinity);
            return continuous;
        }

        /// <summary>Stops new drops while emitted drops stay in flight.</summary>
        public void StopFire()
        {
            // Clear the press so turning input back on needs a new button press.
            waiting = continuous = false;
            if (spray != null)
                spray.StopEmission();
        }

        #endregion
        #region Validation

        /// <summary>Checks that the saved card has Grab and a tool.</summary>
        /// <param name="warning">First missing dependency.</param>
        /// <returns>True if the card can request a slot.</returns>
        public override bool TryValidate(out string warning)
        {
            return TryValidate(settings, out warning);
        }

        /// <summary>Checks that the draft can be applied to this object.</summary>
        /// <param name="proposal">Draft with the chosen tool.</param>
        /// <param name="warning">Missing Grab component or tool reference.</param>
        /// <returns>True if both Grab and a tool are present.</returns>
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

