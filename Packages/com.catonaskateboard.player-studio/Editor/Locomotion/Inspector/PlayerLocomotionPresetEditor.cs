using UnityEditor;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Shows movement, gravity, jump, crouch, and audio on the saved Locomotion preset.</summary>
    [CustomEditor(typeof(PlayerLocomotionPreset))]
    internal sealed class PlayerLocomotionPresetEditor : UnityEditor.Editor
    {
        #region Methods

        #region Drawing

        /// <summary>Edits the saved preset and shows only the active gravity and jump settings.</summary>
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            // Draw these settings through the same controls used by the Studio window.
            DrawPropertiesExcluding(serializedObject, "useGravity", "gravityAcceleration", "terminalSpeed", "groundSpeed",
                "useJump", "jumpHeight", "jumpBufferTime", "coyoteTime", "Crouch");
            bool enabled = serializedObject.FindProperty("useGravity").boolValue;
            float acceleration = serializedObject.FindProperty("gravityAcceleration").floatValue;
            float terminalSpeed = serializedObject.FindProperty("terminalSpeed").floatValue;
            float groundSpeed = serializedObject.FindProperty("groundSpeed").floatValue;
            PlayerGravityControls.Draw(ref enabled, ref acceleration, ref terminalSpeed, ref groundSpeed);

            bool useJump = serializedObject.FindProperty("useJump").boolValue;
            float height = serializedObject.FindProperty("jumpHeight").floatValue;
            float bufferTime = serializedObject.FindProperty("jumpBufferTime").floatValue;
            float coyoteTime = serializedObject.FindProperty("coyoteTime").floatValue;
            PlayerJumpControls.Draw(enabled, ref useJump, ref height, ref bufferTime, ref coyoteTime);

            // Write the edited values through serialized properties so Unity can Undo them.
            serializedObject.FindProperty("useGravity").boolValue = enabled;
            serializedObject.FindProperty("gravityAcceleration").floatValue = acceleration;
            serializedObject.FindProperty("terminalSpeed").floatValue = terminalSpeed;
            serializedObject.FindProperty("groundSpeed").floatValue = groundSpeed;
            serializedObject.FindProperty("useJump").boolValue = useJump;
            serializedObject.FindProperty("jumpHeight").floatValue = height;
            serializedObject.FindProperty("jumpBufferTime").floatValue = bufferTime;
            serializedObject.FindProperty("coyoteTime").floatValue = coyoteTime;
            PlayerCrouchControls.Draw(serializedObject.FindProperty("Crouch"));
            serializedObject.ApplyModifiedProperties();
        }

        #endregion

        #endregion
    }
}
