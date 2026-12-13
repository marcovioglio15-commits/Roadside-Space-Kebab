using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Loads the default preset choices for Player Studio.</summary>
    internal static class PlayerStudioCommands
    {
        #region Methods

        /// <summary>Opens the default master or copies its slots into the selected player's master draft.</summary>
        /// <param name="state">Current Player Studio session with an optional scene player.</param>
        /// <param name="owner">Window to record for Undo.</param>
        /// <param name="warning">Receives the reason defaults could not load.</param>
        /// <returns>True when the defaults are open or staged for Apply.</returns>
        internal static bool TryLoadDefaults(PlayerStudioState state, Object owner, out string warning)
        {
            // Wait for Edit Mode and a clean draft before loading defaults.
            warning = string.Empty;
            if (EditorApplication.isPlayingOrWillChangePlaymode || state.HasChanges)
            {
                warning = "Apply or discard the current session in Edit mode before loading defaults.";
                return false;
            }
            PlayerMasterPreset defaults = PlayerDefaultAssets.Ensure();
            if (defaults == null)
            {
                warning = "Default assets are still being prepared. Retry after package import completes.";
                return false;
            }
            if (state.PreviewHost == null)
                return state.Selection.TrySelect(PlayerStudioSourceMode.Master, defaults, null, state.Body, out warning);

            // Keep the player's master and queue the default slot choices for Apply.
            if (state.Selection.Master != state.PreviewHost.MasterPreset
                && !state.Selection.TrySelect(PlayerStudioSourceMode.Master, state.PreviewHost.MasterPreset, null, state.Body, out warning))
                return false;
            Undo.RecordObject(owner, "Load Player Defaults");
            state.Selection.MasterSession.SetDraft(defaults.BodyPreset, defaults.InputPreset, defaults.LocomotionPreset,
                defaults.CameraPreset, defaults.ToolsPreset);
            state.CameraScene.Refresh(state.PreviewHost);
            state.CameraScene.RequestSynchronization();
            return true;
        }

        #endregion
    }
}
