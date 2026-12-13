using System;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Prompts to apply saved presets when the scene uses different settings.</summary>
    internal sealed class PlayerSynchronizationPrompt : IDisposable
    {
        #region State

        private readonly UnityEngine.Object owner;
        private readonly Func<PlayerStudioState> state;
        private readonly Action apply;
        private readonly Action<string> report;
        private bool scheduled;

        #endregion

        #region Methods

        /// <summary>Connects the saved preset prompt to the window's current session.</summary>
        /// <param name="owner">Window to record for Undo when the settings enter the draft.</param>
        /// <param name="state">Returns the current session, including after Undo or Play Mode.</param>
        /// <param name="apply">Runs the window's Apply action when the prompt is accepted.</param>
        /// <param name="report">Shows warnings in the window footer.</param>
        internal PlayerSynchronizationPrompt(UnityEngine.Object owner, Func<PlayerStudioState> state, Action apply, Action<string> report)
        {
            this.owner = owner;
            this.state = state;
            this.apply = apply;
            this.report = report;
        }

        /// <summary>Queues one scene comparison after the current Editor event.</summary>
        internal void Schedule()
        {
            // Opening the window and changing selection can ask for the same check.
            if (scheduled)
                return;
            scheduled = true;
            EditorApplication.delayCall += Check;
        }

        /// <summary>Removes a queued comparison when the window closes or reloads.</summary>
        public void Dispose()
        {
            EditorApplication.delayCall -= Check;
            scheduled = false;
        }

        /// <summary>Loads the saved values into the draft. The user can review them before clicking Apply.</summary>
        internal void StagePresets()
        {
            PlayerSceneSynchronization.TryStage(state(), owner, out string warning);
            report(warning);
        }
        /// <summary>Offers to apply the presets or keep the current scene settings.</summary>
        private void Check()
        {
            // Compare only in an interactive Edit Mode window.
            scheduled = false;
            if (owner == null || EditorApplication.isPlayingOrWillChangePlaymode || Application.isBatchMode)
                return;
            bool differs = PlayerSceneSynchronization.TryCompare(state(), out string differences, out string warning);
            report(warning);
            if (!differs)
                return;
            // Stage and apply only after the user chooses the saved settings.
            if (EditorUtility.DisplayDialog("Choose Player Settings", "These parts differ from the saved setup. " + differences
                + ". Apply Saved Presets updates the player and its prefab.", "Apply Saved Presets", "Cancel"))
            {
                if (PlayerSceneSynchronization.TryStage(state(), owner, out warning))
                    apply();
                else
                    report(warning);
            }
        }

        #endregion
    }
}
