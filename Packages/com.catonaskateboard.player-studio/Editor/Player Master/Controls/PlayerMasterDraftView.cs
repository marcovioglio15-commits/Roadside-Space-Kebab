using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Shows the master's preset slots and their Excel commands.</summary>
    internal static class PlayerMasterDraftView
    {
        #region Labels

        private static readonly GUIContent bodyLabel = new GUIContent("Body Slot", "Required preset for the player's capsule dimensions.");
        private static readonly GUIContent inputLabel = new GUIContent("Input Slot", "Optional preset that selects actions from an Input Actions asset.");
        private static readonly GUIContent locomotionLabel = new GUIContent("Locomotion Slot", "Optional preset for movement, gravity, jump and crouch.");

        #endregion

        #region Methods

        #region Drawing

        /// <summary>Shows the slot pickers and records any draft changes for Undo.</summary>
        /// <param name="session">Master draft with the pending slot assignments.</param>
        /// <param name="undoTarget">Window to record for Undo.</param>
        /// <returns>True when a slot choice changes.</returns>
        public static bool Draw(PlayerMasterEditSession session, Object undoTarget)
        {
            // Show Excel commands beside each preset selected in the draft.
            EditorGUI.BeginChangeCheck();
            PlayerStudioWindow window = undoTarget as PlayerStudioWindow;
            PlayerBodyPreset body = PlayerPresetPicker.Draw(bodyLabel, session.BodyPreset);
            window?.DrawExcel(body, 0);
            PlayerInputPreset input = PlayerPresetPicker.Draw(inputLabel, session.InputPreset);
            window?.DrawExcel(input, 2);
            PlayerLocomotionPreset locomotion = PlayerPresetPicker.Draw(locomotionLabel, session.LocomotionPreset);
            window?.DrawExcel(locomotion, 1);
            PlayerCameraPreset camera = PlayerPresetPicker.Draw(new GUIContent("Camera Slot", "Optional preset for the player's view and camera movement."), session.CameraPreset);
            window?.DrawExcel(camera, 3);
            PlayerToolsPreset tools = PlayerPresetPicker.Draw(new GUIContent("Tools Slot", "Optional preset for tools the player can equip and switch between."), session.ToolsPreset);
            window?.DrawExcel(tools, 4);
            if (!EditorGUI.EndChangeCheck())
                return false;

            // Store the new references in the window until Apply.
            Undo.RecordObject(undoTarget, "Edit Preset Assignments");
            session.SetDraft(body, input, locomotion, camera, tools);
            return true;
        }

        #endregion

        #endregion
    }
}
