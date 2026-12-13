using UnityEditor;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Updates Player Studio's footer warning and action buttons after settings change.</summary>
    internal static class PlayerStudioStatus
    {
        #region Methods

        #region Footer

        /// <summary>Checks draft settings and updates Apply, Discard and Quick Play.</summary>
        /// <param name="state">Current module and scene drafts.</param>
        /// <param name="workspace">Player Studio layout, or null before the controls are ready.</param>
        /// <param name="blocked">Whether recovery needs to finish before changes can be saved.</param>
        /// <param name="operationWarning">Warning from the last command, if any.</param>
        internal static void Update(PlayerStudioState state, PlayerStudioWorkspace workspace, bool blocked,
            string operationWarning)
        {
            // Wait for the controls before refreshing their state.
            if (workspace == null)
                return;
            bool isPlaying = EditorApplication.isPlayingOrWillChangePlaymode;
            bool isAssigning = state.Selection.MasterSession.HasChanges;
            workspace.UpdateQuickPlay(state.Selection.Master != null && !blocked);
            bool isValid = TryGetPreviewSettings(state, out _, out string warning);
            if (isValid && (state.Transform.HasChanges && !state.Transform.TryValidateNumbers(out warning)
                || state.Locomotion.HasChanges && !state.Locomotion.TryValidate(out warning)
                || state.Input.HasChanges && !state.Input.TryValidate(out warning, PlayerToolsAuthoring.AllowsSwitching(state))
                || state.Camera.HasChanges && !state.Camera.TryValidate(out warning)
                || state.Tools.HasChanges && !state.Tools.TryValidate(out warning)))
                isValid = false;
            string targetWarning = "The master is unavailable. Discard before choosing another source.";
            bool hasTarget = isAssigning
                ? state.Selection.Master != null && state.Selection.MasterSession.Source == state.Selection.Master
                : state.Selection.TryValidateTarget(state.Body, out targetWarning);

            // Show one warning. Apply checks how all the modules work together.
            if (isPlaying)
                warning = "Preset editing is paused during Play. The draft is available.";
            else if (operationWarning.Length > 0)
                warning = operationWarning;
            else if (!hasTarget)
                warning = state.Body.Source != null || state.Selection.HasChanges(state.Body) ? targetWarning : string.Empty;
            workspace.UpdateActions(!blocked && !isPlaying && state.HasChanges && isValid && hasTarget,
                !blocked && !isPlaying && (state.Body.Source != null || state.Selection.Master != null || state.HasChanges),
                warning);
        }

        #endregion

        #region Preview

        /// <summary>Gets the Body dimensions for framing and the capsule outline.</summary>
        /// <param name="state">Player Studio session with slot and Body drafts.</param>
        /// <param name="settings">Receives the checked capsule dimensions.</param>
        /// <param name="warning">Receives the reason the Body is missing or invalid.</param>
        /// <returns>True when the capsule can be shown.</returns>
        internal static bool TryGetPreviewSettings(PlayerStudioState state, out PlayerBodySettings settings, out string warning)
        {
            // Preview the draft dimensions unless a new Body was selected in the master draft.
            return state.Selection.MasterSession.HasChanges && state.Selection.MasterSession.BodyPreset != state.Body.Source
                ? state.Selection.MasterSession.TryGetSettings(out settings, out warning)
                : state.Body.TryGetSettings(out settings, out warning);
        }

        #endregion

        #endregion
    }
}
