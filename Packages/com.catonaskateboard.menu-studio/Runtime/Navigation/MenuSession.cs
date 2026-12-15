using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.MenuStudio
{
    /// <summary>Shares the cursor and pause state across open menus.</summary>
    internal static class MenuSession
    {
        #region Fields
        private static readonly HashSet<MenuHost> owners = new HashSet<MenuHost>();
        private static readonly HashSet<MenuHost> paused = new HashSet<MenuHost>();
        private static float previousScale;
        private static CursorLockMode previousLock;
        private static bool previousVisible;
        #endregion

        #region Methods
        #region Ownership
        /// <summary>Forgets menus from the previous Play session when domain reload is disabled.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            owners.Clear();
            paused.Clear();
        }

        /// <summary>Shows the cursor for a menu and freezes time if it is a pause menu.</summary>
        /// <param name="owner">Menu opening a visible panel.</param>
        internal static void Acquire(MenuHost owner)
        {
            // Save the cursor state only for the first open menu.
            if (!owners.Add(owner))
                return;
            MenuGameplayGate.Acquire(owner);
            if (owners.Count == 1)
            {
                previousLock = Cursor.lockState;
                previousVisible = Cursor.visible;
            }
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (owner.Kind != MenuKind.Pause || !paused.Add(owner))
                return;
            if (paused.Count == 1)
                previousScale = Time.timeScale;
            Time.timeScale = 0f;
        }

        /// <summary>Restores time after the last pause menu closes and the cursor after the last menu closes.</summary>
        /// <param name="owner">Menu being closed, disabled or destroyed.</param>
        internal static void Release(MenuHost owner)
        {
            if (paused.Remove(owner) && paused.Count == 0)
                Time.timeScale = previousScale;
            MenuGameplayGate.Release(owner);
            if (!owners.Remove(owner) || owners.Count > 0)
                return;
            Cursor.lockState = previousLock;
            Cursor.visible = previousVisible;
        }
        #endregion
        #endregion
    }
}
