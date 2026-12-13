using StudioGUI = CatOnASkateboard.StudioColors.Editor.StudioFieldGUI;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Shows the motor's setup and movement diagnostics during Play.</summary>
    [CustomEditor(typeof(PlayerCharacterControllerMotor))]
    internal sealed class PlayerCharacterControllerMotorEditor : UnityEditor.Editor
    {
        #region Labels

        private static readonly GUIContent requestedLabel = new GUIContent("Planar Velocity", "Requested horizontal speed and direction before collisions.");
        private static readonly GUIContent actualLabel = new GUIContent("Actual Velocity", "Velocity measured from the distance moved in the last update.");

        private static readonly GUIContent verticalLabel = new GUIContent("Vertical Velocity", "Positive while rising and negative while falling.");
        private static readonly GUIContent groundedLabel = new GUIContent("Grounded", "The last move hit below while the player was level or falling.");
        private static readonly GUIContent collisionLabel = new GUIContent("Collisions", "Contact directions from the last controller move.");

        #endregion

        #region Methods

        #region Inspector

        /// <summary>Shows setup fields and reads the motor's current values during Play.</summary>
        public override void OnInspectorGUI()
        {
            // Lock setup during Play because changes need the motor to initialize again.
            using (new EditorGUI.DisabledScope(Application.isPlaying))
                DrawDefaultInspector();
            if (!Application.isPlaying)
                return;

            PlayerCharacterControllerMotor motor = (PlayerCharacterControllerMotor)target;
            using (new EditorGUI.DisabledScope(true))
            {
                StudioGUI.Vector3Field(requestedLabel, motor.RequestedVelocity);
                StudioGUI.Vector3Field(actualLabel, motor.ActualVelocity);
                StudioGUI.FloatField(verticalLabel, motor.VerticalVelocity);
                StudioGUI.Toggle(groundedLabel, motor.IsGrounded);
                StudioGUI.EnumFlagsField(collisionLabel, motor.Collisions);
            }

            if (motor.InitializationWarning.Length > 0)
                EditorGUILayout.HelpBox(motor.InitializationWarning, MessageType.Warning);
        }

        /// <summary>Refreshes the live motor values while the game runs.</summary>
        /// <returns>True during Play.</returns>
        public override bool RequiresConstantRepaint()
        {
            return Application.isPlaying;
        }

        #endregion

        #endregion
    }
}
