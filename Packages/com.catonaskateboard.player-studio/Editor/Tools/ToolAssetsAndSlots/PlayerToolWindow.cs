using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Opens a standalone draft for a saved tool.</summary>
    internal sealed class PlayerToolWindow : PlayerToolAssetWindow
    {
        #region Fields

        private static readonly string[] pages = { "Tool" };

        #endregion

        #region Properties

        /// <summary>Asset type accepted by the window.</summary>
        protected override Type PresetType => typeof(PlayerTool);
        /// <summary>Page shown for the tool settings.</summary>
        protected override string[] Tabs => pages;
        /// <summary>Current tool draft used by the muzzle preview.</summary>
        internal PlayerTool EditingTool => Draft as PlayerTool;
        /// <summary>Saved tool the muzzle preview can use after this window closes.</summary>
        internal PlayerTool AppliedTool => Source as PlayerTool;

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Opens or focuses the window for this tool's draft.</summary>
        /// <param name="source">Saved tool to edit.</param>
        /// <param name="root">Current Tools hierarchy root.</param>
        /// <param name="allowSwitching">Whether switch clips apply to this player.</param>
        /// <param name="carried">Whether to show settings for an additional weapon.</param>
        internal static void Open(PlayerTool source, Transform root, bool allowSwitching, bool carried)
        {
            ShowAsset<PlayerToolWindow>(source, root, allowSwitching, carried ? "Additional Weapon" : "Player Tool", carried);
        }

        #endregion

        #region Validation

        /// <summary>Checks the settings that apply to the way this tool is used.</summary>
        /// <param name="messages">Receives the first setting to fix.</param>
        protected override void Validate(List<string> messages)
        {
            // Additional weapons use the held object and have different checks from slot tools.
            PlayerTool tool = (PlayerTool)Draft;
            bool valid = Additional ? tool.TryValidateAdditional(out string warning) : tool.TryValidate(Switching, out warning);
            if (!valid)
                messages.Add(warning);
        }

        #endregion

        #endregion
    }
}
