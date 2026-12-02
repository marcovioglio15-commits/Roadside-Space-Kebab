using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Edits one tool through its own recoverable Apply/Discard transaction.</summary>
    internal sealed class PlayerToolWindow : PlayerToolAssetWindow
    {
        #region Fields

        private static readonly string[] pages = { "Tool" };

        #endregion

        #region Properties

        /// <summary>Restricts the asset selector to tool identities.</summary>
        protected override Type PresetType => typeof(PlayerTool);
        /// <summary>Names the tool's single settings page.</summary>
        protected override string[] Tabs => pages;
        /// <summary>Current detached tool used by the muzzle preview while this transaction remains open.</summary>
        internal PlayerTool EditingTool => Draft as PlayerTool;
        /// <summary>Persistent tool used if its separate muzzle preview outlives this window.</summary>
        internal PlayerTool AppliedTool => Source as PlayerTool;

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Focuses this tool's window without replacing another tool's pending draft.</summary>
        /// <param name="source">Persistent tool to configure.</param>
        /// <param name="root">Current Tools hierarchy root.</param>
        /// <param name="allowSwitching">Whether switch clips apply to this player.</param>
        /// <param name="carried">Whether the tool uses the held object as its weapon.</param>
        internal static void Open(PlayerTool source, Transform root, bool allowSwitching, bool carried)
        {
            // Reopening a tool retains its existing proposal and hierarchy context.
            ShowAsset<PlayerToolWindow>(source, root, allowSwitching, carried ? "Additional Weapon" : "Player Tool", carried);
        }

        #endregion

        #region Validation

        /// <summary>Rejects invalid enabled tool behavior before committing this window's draft.</summary>
        /// <param name="messages">Receives an actionable validation warning.</param>
        protected override void Validate(List<string> messages)
        {
            // Switch validation follows the player mode used to open this window.
            PlayerTool tool = (PlayerTool)Draft;
            bool valid = Additional ? tool.TryValidateAdditional(out string warning) : tool.TryValidate(Switching, out warning);
            if (!valid)
                messages.Add(warning);
        }

        #endregion

        #endregion
    }
}
