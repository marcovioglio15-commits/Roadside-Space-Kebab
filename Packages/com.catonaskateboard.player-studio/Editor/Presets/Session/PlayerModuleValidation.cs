using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Shares validation between module drafts, Inspectors and player creation.</summary>
    internal static class PlayerModuleValidation
    {
        #region Methods

        #region Validation

        /// <summary>Checks an Input, Camera or Tools preset with its runtime rules.</summary>
        /// <param name="asset">Saved preset or temporary draft copy.</param>
        /// <param name="warning">Receives the first setting to fix.</param>
        /// <param name="toolSwitching">Whether Input needs actions for switching tools.</param>
        /// <returns>True when the preset's settings pass.</returns>
        public static bool TryValidate(ScriptableObject asset, out string warning, bool toolSwitching = true)
        {
            // Let each preset check its own settings.
            warning = string.Empty;
            switch (asset)
            {
                case PlayerToolsPreset tools:
                    return tools.TryValidate(out warning);
                case PlayerCameraPreset camera:
                    return camera.TryGetSettings(out _, out warning);
                case PlayerInputPreset input:
                    return input.TryGetMovementId(out _, out warning) && input.TryGetJumpId(out _, out warning) && input.TryGetCrouchId(out _, out warning)
                        && input.TryGetLookIds(out _, out _, out _, out warning) && input.Tools.TryValidate(out warning, toolSwitching);
                default:
                    warning = "Assign an Input, Camera or Tools preset.";
                    return false;
            }
        }

        #endregion

        #endregion
    }
}
