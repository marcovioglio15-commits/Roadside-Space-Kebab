using StudioGUI = CatOnASkateboard.StudioColors.Editor.StudioFieldGUI;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Shows jump height and timing in the locomotion preset and draft.</summary>
    internal static class PlayerJumpControls
    {
        #region Labels

        private static readonly GUIContent enabledLabel = new GUIContent("Use Jump", "Enable jumping. Requires Use Gravity and a Jump Button action.");
        private static readonly GUIContent heightLabel = new GUIContent("Jump Height (m)", "Height above takeoff when nothing blocks the jump.");
        private static readonly GUIContent bufferLabel = new GUIContent("Input Buffer (s)", "How long an early Jump press waits for landing. Use 0 to turn off buffering.");
        private static readonly GUIContent coyoteLabel = new GUIContent("Coyote Time (s)", "How long the player can still jump after walking off an edge.");

        #endregion

        #region Methods

        #region Drawing

        /// <summary>Shows enabled jump controls and lets the user disable an invalid jump setup.</summary>
        /// <param name="gravityEnabled">Whether the associated gravity is active.</param>
        /// <param name="enabled">Jump toggle, updated by the control.</param>
        /// <param name="height">Proposed height in metres.</param>
        /// <param name="bufferTime">Time to keep a press made before landing.</param>
        /// <param name="coyoteTime">Time to allow jumping after leaving the ground.</param>
        public static void Draw(bool gravityEnabled, ref bool enabled, ref float height, ref float bufferTime, ref float coyoteTime)
        {
            // Leave Use Jump visible if already on so the user can turn it off with gravity disabled.
            if (!gravityEnabled && !enabled)
                return;
            enabled = StudioGUI.Toggle(enabledLabel, enabled);
            if (!enabled || !gravityEnabled)
                return;

            height = StudioGUI.FloatField<PlayerLocomotionPreset>(heightLabel, height, "jumpHeight");
            bufferTime = StudioGUI.FloatField<PlayerLocomotionPreset>(bufferLabel, bufferTime, "jumpBufferTime");
            coyoteTime = StudioGUI.FloatField<PlayerLocomotionPreset>(coyoteLabel, coyoteTime, "coyoteTime");
        }

        #endregion

        #endregion
    }
}
