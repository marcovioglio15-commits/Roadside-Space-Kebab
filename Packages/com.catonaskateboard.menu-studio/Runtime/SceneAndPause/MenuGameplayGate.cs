using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace CatOnASkateboard.MenuStudio
{
    /// <summary>Stops player action maps while a menu is open or a scene fades.</summary>
    internal static class MenuGameplayGate
    {
        #region State

        private static readonly HashSet<Object> owners = new HashSet<Object>();
        private static readonly List<(PlayerInput Player, InputActionMap Map)> maps = new List<(PlayerInput, InputActionMap)>();

        #endregion

        #region Methods
        #region Ownership

        /// <summary>Clears the previous Play session's input gate and reconnects scene loading.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            owners.Clear();
            maps.Clear();
            SceneManager.sceneLoaded -= Loaded;
            SceneManager.sceneLoaded += Loaded;
        }

        /// <summary>Blocks player action maps when the first menu or fade requests the gate.</summary>
        /// <param name="owner">Visible menu or active fade owning the gate.</param>
        internal static void Acquire(Object owner)
        {
            // Count open menus and fades so one closing cannot restore input while another is still open.
            if (owners.Add(owner) && owners.Count == 1)
                Capture();
        }

        /// <summary>Restores only maps disabled by this gate when the final owner closes.</summary>
        /// <param name="owner">Overlay releasing input ownership.</param>
        internal static void Release(Object owner)
        {
            if (!owners.Remove(owner) || owners.Count > 0)
                return;
            foreach ((PlayerInput player, InputActionMap map) in maps)
                if (player != null && player.isActiveAndEnabled)
                    map.Enable();
            maps.Clear();
        }

        /// <summary>Blocks gameplay maps in newly loaded scenes while the gate is active.</summary>
        /// <param name="scene">Newly loaded scene.</param>
        /// <param name="mode">Single or additive loading mode.</param>
        private static void Loaded(Scene scene, LoadSceneMode mode)
        {
            if (owners.Count > 0)
                Capture();
        }

        /// <summary>Disables the current map on each player and remembers it for release. UI and Menu stay available.</summary>
        private static void Capture()
        {
            // Remember only enabled maps so release preserves restrictions already in effect.
            foreach (PlayerInput player in Object.FindObjectsByType<PlayerInput>())
                if (player.currentActionMap is InputActionMap map && map.enabled && map.name != "UI" && map.name != "Menu")
                {
                    maps.Add((player, map));
                    map.Disable();
                }
        }

        #endregion
        #endregion
    }
}
