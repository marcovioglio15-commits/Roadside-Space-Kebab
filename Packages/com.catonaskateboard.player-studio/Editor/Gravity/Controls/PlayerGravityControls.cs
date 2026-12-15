using StudioGUI = CatOnASkateboard.StudioColors.Editor.StudioFieldGUI;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Shows fall and ground-contact settings in the locomotion preset and draft.</summary>
    internal static class PlayerGravityControls
    {
        #region Labels

        private static readonly GUIContent enabledLabel = new GUIContent("Use Gravity", "Apply gravity and keep checking the ground when idle.");
        private static readonly GUIContent accelerationLabel = new GUIContent("Gravity (m/s²)", "Downward acceleration while falling.");
        private static readonly GUIContent terminalLabel = new GUIContent("Terminal Speed (m/s)", "Top fall speed.");
        private static readonly GUIContent groundLabel = new GUIContent("Ground Speed (m/s)", "Downward speed used to check ground contact after landing.");

        #endregion

        #region Methods

        #region Drawing

        /// <summary>Shows the fall rates when Use Gravity is on.</summary>
        /// <param name="enabled">Gravity toggle, updated from the current GUI event.</param>
        /// <param name="acceleration">Downward acceleration, edited only when enabled.</param>
        /// <param name="terminalSpeed">Fall speed limit, edited only when enabled.</param>
        /// <param name="groundSpeed">Contact refresh speed, edited only when enabled.</param>
        public static void Draw(ref bool enabled, ref float acceleration, ref float terminalSpeed, ref float groundSpeed)
        {
            enabled = StudioGUI.Toggle(enabledLabel, enabled);
            if (!enabled)
                return;

            acceleration = StudioGUI.FloatField<PlayerLocomotionPreset>(accelerationLabel, acceleration, "gravityAcceleration");
            terminalSpeed = StudioGUI.FloatField<PlayerLocomotionPreset>(terminalLabel, terminalSpeed, "terminalSpeed");
            groundSpeed = StudioGUI.FloatField<PlayerLocomotionPreset>(groundLabel, groundSpeed, "groundSpeed");
        }

        #endregion

        #endregion
    }
}
