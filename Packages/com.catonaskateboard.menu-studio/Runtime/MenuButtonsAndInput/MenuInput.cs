using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.MenuStudio
{
    /// <summary>Routes pause, back and Settings tab buttons to the menu host.</summary>
    public sealed class MenuInput : MonoBehaviour
    {
        #region Fields
        [Header("Existing Actions")]
        [Tooltip("Menu host controlled by these actions.")]
        public MenuHost Host;
        [Tooltip("Open or close a gameplay pause menu.")]
        public InputActionReference Pause;
        [Tooltip("Go back one page, or close the pause menu from Home.")]
        public InputActionReference Cancel;
        [Tooltip("Select the previous settings tab.")]
        public InputActionReference PreviousTab;
        [Tooltip("Select the next settings tab.")]
        public InputActionReference NextTab;
        [Tooltip("Optional separate Credits close action.")]
        public InputActionReference CreditsClose;
        private readonly HashSet<InputAction> acquired = new HashSet<InputAction>();
        private static readonly Dictionary<InputAction, int> leases = new Dictionary<InputAction, int>();
        private static readonly HashSet<InputAction> enabledHere = new HashSet<InputAction>();
        #endregion

        #region Methods
        #region Lifecycle
        /// <summary>Clears shared action counts when a new Play session keeps the domain loaded.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetLeases()
        {
            leases.Clear();
            enabledHere.Clear();
        }

        /// <summary>Subscribes to each distinct action and enables it if needed.</summary>
        private void OnEnable()
        {
            // Count each action once per menu because several roles can point to it.
            foreach (InputActionReference reference in new[] { Pause, Cancel, PreviousTab, NextTab, CreditsClose })
                if (reference != null && reference.action != null && acquired.Add(reference.action))
                {
                    InputAction action = reference.action;
                    leases.TryGetValue(action, out int count);
                    leases[action] = count + 1;
                    if (count == 0 && !action.enabled)
                    {
                        enabledHere.Add(action);
                        action.Enable();
                    }
                    action.performed += Handle;
                }
        }

        /// <summary>Unhooks this menu and disables actions it enabled when the last menu releases them.</summary>
        private void OnDisable()
        {
            // Leave actions enabled if project input already owned them when the menu opened.
            foreach (InputAction action in acquired)
            {
                action.performed -= Handle;
                if (!leases.TryGetValue(action, out int count))
                    continue;
                if (count > 1)
                    leases[action] = count - 1;
                else
                {
                    leases.Remove(action);
                    if (enabledHere.Remove(action))
                        action.Disable();
                }
            }
            acquired.Clear();
        }
        #endregion

        #region Routing
        /// <summary>Handles the performed button when its menu page is available and the scene is idle.</summary>
        /// <param name="context">Input System callback for the pressed action.</param>
        private void Handle(InputAction.CallbackContext context)
        {
            // When one action has both roles, handle Pause before Cancel.
            if (Host == null || Host.Preset == null || MenuSceneTransition.IsBusy || !Host.Preset.Navigation.Enabled)
                return;
            if (Pause != null && context.action == Pause.action)
                Host.TogglePause();
            else if (Cancel != null && context.action == Cancel.action)
                Host.Back();
            else if (CreditsClose != null && context.action == CreditsClose.action && Host.CurrentPage == MenuPageKind.Credits)
                Host.Back();
            else if (Host.Visible && Host.CurrentPage == MenuPageKind.Settings && Host.Settings != null)
            {
                if (PreviousTab != null && context.action == PreviousTab.action)
                    Host.Settings.ChangeTab(-1);
                else if (NextTab != null && context.action == NextTab.action)
                    Host.Settings.ChangeTab(1);
            }
        }
        #endregion
        #endregion
    }
}
