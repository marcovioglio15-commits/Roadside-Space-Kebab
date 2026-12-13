using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Lets a carried object fire from a weapon slot while the other tools keep their own input.</summary>
    public interface IPlayerAdditionalWeapon
    {
        #region Properties

        /// <summary>Whether the object still holds the weapon slot and can receive input.</summary>
        bool IsEquipped { get; }

        #endregion

        #region Methods

        #region Playback

        /// <summary>Reads the fire button to start, keep firing or stop.</summary>
        /// <param name="action">Fire action from the current PlayerInput.</param>
        /// <returns>True when a new shot started and should play the tool animation.</returns>
        bool UpdateFire(InputAction action);

        /// <summary>Cancels a waiting press and stops active emission immediately.</summary>
        void StopFire();

        /// <summary>Lets the object restore its usual behavior when it leaves the weapon slot.</summary>
        void Unequipped();

        #endregion

        #endregion
    }
}
