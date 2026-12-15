using UnityEditor;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Shows Player Studio's camera controls on the saved preset asset.</summary>
    [CustomEditor(typeof(PlayerCameraPreset))]
    internal sealed class PlayerCameraPresetEditor : UnityEditor.Editor
    {
        #region State

        private readonly PlayerStudioSections sections = new PlayerStudioSections();

        #endregion

        #region Methods

        #region Inspector

        /// <summary>Edits the saved camera preset and shows its current validation warning.</summary>
        public override void OnInspectorGUI()
        {
            // Write edits to the asset when using the Inspector. The Studio window has its own draft.
            serializedObject.Update();
            PlayerCameraControls.Draw(serializedObject, sections);
            serializedObject.ApplyModifiedProperties();
            if (!((PlayerCameraPreset)target).TryGetSettings(out _, out string warning))
                EditorGUILayout.HelpBox(warning, MessageType.Warning);
        }

        #endregion

        #endregion
    }
}
