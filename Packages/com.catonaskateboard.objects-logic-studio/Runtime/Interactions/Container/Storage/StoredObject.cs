using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Keeps the original stored item and restores it when the dispenser takes it out.</summary>
    internal sealed class StoredObject
    {
        #region State

        private readonly SuspendedItemState state;

        #endregion

        #region Properties

        /// <summary>Grab component on the original stored object.</summary>
        internal ObjectGrab Grab { get; }
        /// <summary>Temporary weapon that was enabled when the item entered storage.</summary>
        internal ObjectTemporaryWeapon Weapon { get; }

        #endregion

        #region Methods

        #region Transfer

        /// <summary>Saves the item's physics and interactions after Grab releases it.</summary>
        /// <param name="grab">Deposited object, including any assembled ingredient hierarchy.</param>
        internal StoredObject(ObjectGrab grab)
        {
            // Keep the same snapshot if a failed withdrawal puts the item back.
            Grab = grab;
            if (grab.TryGetComponent(out ObjectTemporaryWeapon weapon) && weapon.enabled)
                Weapon = weapon;
            state = new SuspendedItemState(grab.gameObject);
        }

        /// <summary>Pauses the item and places it inside the container.</summary>
        /// <param name="container">Container keeping the original.</param>
        /// <param name="slot">Index used to space visible items.</param>
        internal void Suspend(ObjectContainer container, int slot)
        {
            // Suspend physics and interactions even when stored items stay visible.
            state.Suspend();
            Grab.transform.SetParent(container.transform, true);
            Grab.transform.localPosition = container.Settings.Position + container.Settings.Spacing * slot;
            Grab.transform.localRotation = Quaternion.Euler(container.Settings.Rotation);
            Grab.gameObject.SetActive(container.Settings.KeepVisible);
        }

        /// <summary>Detaches the original and restores it at the dispenser outlet or pickup pose.</summary>
        /// <param name="position">World output position.</param>
        /// <param name="rotation">World output orientation.</param>
        internal void Restore(Vector3 position, Quaternion rotation)
        {
            // Detach while inactive so Grab sees the item's own physics hierarchy on activation.
            Grab.gameObject.SetActive(false);
            Grab.transform.SetParent(null, true);
            Grab.transform.SetPositionAndRotation(position, rotation);
            state.Restore();
        }

        #endregion

        #endregion
    }
}
