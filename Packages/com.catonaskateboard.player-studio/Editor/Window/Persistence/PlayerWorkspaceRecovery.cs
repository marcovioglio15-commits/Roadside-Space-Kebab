using CatOnASkateboard.StudioColors.Editor;
using System;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Restores the Player Studio workspace or asks you to resolve missing references.</summary>
    internal sealed class PlayerWorkspaceRecovery
    {
        #region State

        private PlayerWorkspaceStore.Snapshot available;
        private string warning = string.Empty;
        internal bool IsBlocked => warning.Length > 0;

        #endregion

        #region Methods

        /// <summary>Loads the saved workspace and restores the preview camera when all references resolve.</summary>
        /// <param name="window">Scene view to restore.</param>
        /// <param name="state">Receives the recovered session when the references are available.</param>
        internal void Load(SceneView window, ref PlayerStudioState state)
        {
            // Hold the saved file for Retry or Discard when recovery cannot finish.
            try
            {
                available = PlayerWorkspaceStore.Load();
                if (available == null)
                    return;
                PlayerStudioState restored = PlayerWorkspaceStore.Restore(available, out warning);
                if (IsBlocked)
                    return;
                state = restored;
                window.position = available.Position;
                window.LookAt(available.Pivot, available.Rotation, available.Size, available.Orthographic, true);
            }
            catch (Exception exception)
            {
                warning = "Workspace recovery failed: " + exception.Message;
            }
        }

        /// <summary>Restores the splitter size and scroll positions once the panels are ready.</summary>
        /// <param name="workspace">Player Studio layout to restore.</param>
        internal void RestoreLayout(PlayerStudioWorkspace workspace)
        {
            if (available != null && !IsBlocked)
                workspace.Restore(available);
        }

        /// <summary>Saves the draft and layout when the window closes in Edit Mode.</summary>
        /// <param name="state">Current Player Studio session.</param>
        /// <param name="window">Scene view that supplies the camera pose.</param>
        /// <param name="workspace">Layout with splitter and scroll positions, if built.</param>
        internal void Save(PlayerStudioState state, SceneView window, PlayerStudioWorkspace workspace)
        {
            // Keep the previous workspace during Play Mode or while recovery is blocked.
            if (IsBlocked || EditorApplication.isPlaying)
                return;
            try
            {
                available = PlayerWorkspaceStore.Capture(state, window);
                workspace?.Capture(available);
                PlayerWorkspaceStore.Save(available);
            }
            catch (Exception exception)
            {
                warning = "Workspace could not be saved: " + exception.Message;
                Debug.LogWarning(warning);
            }
        }

        /// <summary>Shows Retry and Discard while the saved workspace cannot load.</summary>
        /// <param name="window">Scene view to restore if Retry succeeds.</param>
        /// <param name="state">Receives the restored or cleared session.</param>
        /// <returns>True when the recovery controls were drawn.</returns>
        internal bool Draw(SceneView window, ref PlayerStudioState state)
        {
            if (!IsBlocked)
                return false;
            EditorGUILayout.HelpBox(warning, MessageType.Warning);
            if (StudioButton.Draw(new GUIContent("Retry Workspace Recovery", "Try again after loading the saved scenes or restoring missing assets.")))
                Load(window, ref state);
            if (StudioButton.Draw(new GUIContent("Discard Saved Workspace", "Drop the saved draft and start a fresh workspace.")))
            {
                warning = string.Empty;
                available = null;
                state = new PlayerStudioState();
                Save(state, window, null);
            }
            return true;
        }

        #endregion
    }
}
