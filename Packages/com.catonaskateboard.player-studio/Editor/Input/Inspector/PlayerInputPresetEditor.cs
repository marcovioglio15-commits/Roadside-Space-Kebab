using UnityEditor;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Shows movement, camera, and tool action pickers on the saved Input preset.</summary>
    [CustomEditor(typeof(PlayerInputPreset))]
    internal sealed class PlayerInputPresetEditor : UnityEditor.Editor
    {
        #region Methods

        #region Inspector

        /// <summary>Edits saved input actions and reports invalid assignments.</summary>
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            PlayerInputActionMenu.Draw(serializedObject, "movementAction");
            PlayerInputActionMenu.Draw(serializedObject, "jumpAction");
            PlayerInputActionMenu.Draw(serializedObject, "crouchAction");
            PlayerInputActionMenu.Draw(serializedObject, "lookDeltaAction");
            PlayerInputActionMenu.Draw(serializedObject, "lookRateAction");
            PlayerInputActionMenu.Draw(serializedObject, "cursorToggleAction");
            PlayerToolsControls.DrawInput(serializedObject);
            serializedObject.ApplyModifiedProperties();
            if (!PlayerModuleValidation.TryValidate((PlayerInputPreset)target, out string warning))
                EditorGUILayout.HelpBox(warning, MessageType.Warning);
        }

        #endregion

        #endregion
    }
}
