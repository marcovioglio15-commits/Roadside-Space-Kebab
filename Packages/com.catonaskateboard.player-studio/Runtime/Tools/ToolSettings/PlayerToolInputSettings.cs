using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Chooses between cycling tools and selecting each tool with its own button.</summary>
    public enum PlayerToolInputMode { SharedCycle, Independent }

    /// <summary>Pairs a tool with the Button action that selects it.</summary>
    [Serializable]
    public sealed class PlayerToolInputBinding
    {
        #region Fields

        [Header("Tool Selection")]
        [Tooltip("Tool to equip when the selection action fires.")]
        public PlayerTool Tool;
        [Tooltip("Button for selecting this tool. PlayerInput finds the action by ID.")]
        public InputActionReference Action;

        #endregion
    }

    /// <summary>Sets the player's buttons for selecting, using and reloading tools.</summary>
    [Serializable]
    public sealed class PlayerToolInputSettings
    {
        #region Fields

        [Header("Tool Selection")]
        [Tooltip("Use one button to cycle through tools, or give each tool its own button.")]
        [InspectorName("Selection Mode")]
        public PlayerToolInputMode Mode;
        [Tooltip("Button that equips the next tool in Shared Cycle mode. Leave empty to select tools from code.")]
        [InspectorName("Cycle Tool")]
        public InputActionReference UseTool;
        [Tooltip("Tool and button pairs for Independent mode. List each tool and button only once.")]
        public PlayerToolInputBinding[] Bindings = Array.Empty<PlayerToolInputBinding>();
        [Header("Tool Actions")]
        [Tooltip("Button that uses the equipped tool or fires its weapon. Leave empty to disable input for this action.")]
        [InspectorName("Use Tool")]
        public InputActionReference Activate;
        [Tooltip("Button that runs the equipped tool's reload combo if it has one enabled.")]
        public InputActionReference Reload;

        #endregion

        #region Methods

        #region Validation

        /// <summary>Checks that configured roles use Button actions and that no two roles share a button.</summary>
        /// <param name="warning">Message if a binding is missing, invalid or repeated.</param>
        /// <param name="switching">Whether to check the bindings for switching tools.</param>
        /// <returns>True if the actions required by the current mode are valid.</returns>
        public bool TryValidate(out string warning, bool switching = true)
        {
            warning = "Assign distinct Button actions to use, reload and tool selection roles.";
            if (Activate != null && !IsButton(Activate) || Reload != null && !IsButton(Reload))
                return false;
            HashSet<Guid> actions = new HashSet<Guid>();
            if (Activate != null)
                actions.Add(Activate.action.id);
            if (Reload != null && !actions.Add(Reload.action.id))
                return false;
            // Single-tool setups only need the Use and Reload bindings checked.
            if (!switching)
            {
                warning = string.Empty;
                return true;
            }
            if (Mode is not (PlayerToolInputMode.SharedCycle or PlayerToolInputMode.Independent))
                return false;
            if (Mode == PlayerToolInputMode.SharedCycle)
            {
                if (UseTool != null && (!IsButton(UseTool) || !actions.Add(UseTool.action.id)))
                    return false;
            }
            else
            {
                if (Bindings == null)
                    return false;
                HashSet<PlayerTool> tools = new HashSet<PlayerTool>();
                foreach (PlayerToolInputBinding binding in Bindings)
                    if (binding == null || binding.Tool == null || !tools.Add(binding.Tool) || !IsButton(binding.Action)
                        || !actions.Add(binding.Action.action.id))
                        return false;
            }
            warning = string.Empty;
            return true;
        }

        /// <summary>Checks the action asset for a Button. It can be disabled at setup.</summary>
        /// <param name="reference">Selected imported action.</param>
        /// <returns>True for a valid Button action.</returns>
        private static bool IsButton(InputActionReference reference)
        {
            return reference != null && reference.action != null && reference.action.type == InputActionType.Button;
        }

        #endregion

        #endregion
    }
}
