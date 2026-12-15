using System;
using CatOnASkateboard.PlayerStudio;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Limits an interaction to no tool, one tool, a selection, or unrestricted use.</summary>
    public enum InteractionToolMode { All, None, Specific, Selection }

    /// <summary>Checks the player or firing tool against the interaction's allowed tools.</summary>
    [Serializable]
    public sealed class InteractionToolRequirement
    {
        #region Fields

        [Header("Player Tool")]
        [Tooltip("All allows any tool. None requires empty tool slots. Specific and Selection allow the chosen tools and their Use Tool action.")]
        public InteractionToolMode Mode;
        [Tooltip("Tool that must be active for this interaction.")]
        public PlayerTool Tool;
        [Tooltip("Any one of these tools may activate this interaction.")]
        public PlayerTool[] Tools = Array.Empty<PlayerTool>();

        #endregion

        #region Properties

        /// <summary>Whether this mode can use the tool's own action as an extra input route.</summary>
        internal bool HasExplicitTools => Mode is InteractionToolMode.Specific or InteractionToolMode.Selection;

        #endregion

        #region Methods

        #region Availability

        /// <summary>Checks the active weapons and main tool once their selection is ready.</summary>
        /// <param name="player">Observed player's optional Tools component.</param>
        /// <param name="hasPlayer">Whether an active observer has resolved a player.</param>
        /// <returns>True when this tool restriction permits activation.</returns>
        public bool Allows(PlayerTools player, bool hasPlayer)
        {
            // Unrestricted interactions can run without an observer.
            if (Mode == InteractionToolMode.All)
                return true;
            if (!hasPlayer)
                return false;
            if (player == null || !player.isActiveAndEnabled)
                return Accepts(null);
            if (!player.IsReady)
                return false;
            // A carried weapon can qualify while the main tool is switching.
            PlayerTool additional = player.ActiveAdditionalWeapon;
            return additional != null && Accepts(additional)
                || !player.IsSwitching && (Mode != InteractionToolMode.None || additional == null) && Accepts(player.ActiveTool);
        }

        /// <summary>Checks one tool asset against the selected mode.</summary>
        /// <param name="active">Tool carried by a physical projectile or settled player selection.</param>
        /// <returns>True when the configured tool mode accepts this identity.</returns>
        public bool Accepts(PlayerTool active)
        {
            switch (Mode)
            {
                case InteractionToolMode.All:
                    return true;
                case InteractionToolMode.None:
                    return active == null;
                case InteractionToolMode.Specific:
                    return Tool != null && active == Tool;
                case InteractionToolMode.Selection:
                    if (active != null && Tools != null)
                        foreach (PlayerTool tool in Tools)
                            if (tool == active)
                                return true;
                    return false;
                default:
                    return false;
            }
        }

        #endregion

        #region Validation

        /// <summary>Checks that Specific and Selection have valid tool assets for their mode.</summary>
        /// <param name="warning">Receives a missing or duplicate selected tool.</param>
        /// <returns>True when the selected mode has all required identities.</returns>
        public bool TryValidate(out string warning)
        {
            warning = "Assign a tool for Specific, or a non-empty selection of unique tool assets.";
            switch (Mode)
            {
                case InteractionToolMode.All:
                case InteractionToolMode.None:
                    break;
                case InteractionToolMode.Specific:
                    if (Tool == null)
                        return false;
                    break;
                case InteractionToolMode.Selection:
                    if (Tools == null || Tools.Length == 0)
                        return false;
                    for (int index = 0; index < Tools.Length; index++)
                    {
                        if (Tools[index] == null)
                            return false;
                        for (int previous = 0; previous < index; previous++)
                            if (Tools[index] == Tools[previous])
                                return false;
                    }
                    break;
                default:
                    return false;
            }
            warning = string.Empty;
            return true;
        }

        #endregion

        #endregion
    }
}
