using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Lets the weapon rack check the carried object's pose and clearance near obstacles.</summary>
    public interface IPlayerAdditionalWeaponClearance
    {
        #region Methods

        /// <summary>Aims the weapon before checking whether the slot fits.</summary>
        /// <param name="pose">Unobstructed position and rotation of this slot.</param>
        /// <returns>Slot pose with the weapon's aim applied.</returns>
        Pose PrepareRackPose(Pose pose);

        /// <summary>Measures how far this weapon can move forward from its pulled-back pose.</summary>
        /// <param name="start">Retracted pose of this slot.</param>
        /// <param name="forward">Normalized direction of extension.</param>
        /// <param name="distance">Maximum extension in metres.</param>
        /// <returns>Clear travel in metres, or a negative value when the starting pose overlaps.</returns>
        float RackTravel(Pose start, Vector3 forward, float distance);

        #endregion
    }
}
