using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Opens a standalone draft for a tool animation preset.</summary>
    internal sealed class PlayerToolAnimationWindow : PlayerToolAssetWindow
    {
        #region Fields

        private static readonly string[] pages = { "Animation" };

        #endregion

        #region Properties

        /// <summary>Preset type accepted by the window.</summary>
        protected override Type PresetType => typeof(PlayerToolAnimationPreset);
        /// <summary>Page shown for the animation controls.</summary>
        protected override string[] Tabs => pages;

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Opens the animation with a hierarchy to use for its track targets.</summary>
        /// <param name="source">Saved animation preset.</param>
        /// <param name="root">Tools root, or selected arm root for idle clips.</param>
        internal static void Open(PlayerToolAnimationPreset source, Transform root)
        {
            ShowAsset<PlayerToolAnimationWindow>(source, root, false, "Tool Animation");
        }

        #endregion

        #region Validation

        /// <summary>Checks the draft's timings and poses before Apply.</summary>
        /// <param name="messages">Receives the first setting to fix.</param>
        protected override void Validate(List<string> messages)
        {
            if (!((PlayerToolAnimationPreset)Draft).TryValidate(out string warning))
                messages.Add(warning);
        }

        #endregion

        #endregion
    }
}
