using StudioGUI = CatOnASkateboard.StudioColors.Editor.StudioFieldGUI;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Edits player references and shows the capsule dimensions resolved by the host.</summary>
    [CustomEditor(typeof(PlayerHost))]
    internal sealed class PlayerHostEditor : UnityEditor.Editor
    {
        #region Labels

        private static readonly GUIContent radiusLabel = new GUIContent("Radius (m)", "Capsule radius. Edit it in the Body preset.");
        private static readonly GUIContent heightLabel = new GUIContent("Height (m)", "Full capsule height. Edit it in the Body preset.");

        #endregion

        #region Serialized Properties

        private SerializedProperty masterPreset;
        private SerializedProperty bodyBinding;
        private SerializedProperty bodyController;
        private SerializedProperty drawBodyGizmo;

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Finds the fields used for each draw of this Inspector.</summary>
        private void OnEnable()
        {
            masterPreset = serializedObject.FindProperty("masterPreset");
            bodyBinding = serializedObject.FindProperty("bodyBinding");
            bodyController = serializedObject.FindProperty("bodyController");
            drawBodyGizmo = serializedObject.FindProperty("drawBodyGizmo");
        }

        #endregion

        #region Inspector

        /// <summary>Shows the configured Body in Edit Mode and the captured Body in Play Mode.</summary>
        public override void OnInspectorGUI()
        {
            // Show the controller link only for the Character Controller binding.
            serializedObject.Update();
            StudioGUI.PropertyField(masterPreset);
            StudioGUI.PropertyField(bodyBinding);
            if (bodyBinding.intValue == (int)PlayerBodyBinding.CharacterController)
                StudioGUI.PropertyField(bodyController);

            StudioGUI.PropertyField(drawBodyGizmo);
            serializedObject.ApplyModifiedProperties();

            // Show a warning instead of dimensions when the host cannot resolve its Body.
            PlayerHost host = (PlayerHost)target;

            if (!host.TryGetBodySettings(out PlayerBodySettings settings, out string warning))
            {
                EditorGUILayout.HelpBox(warning, MessageType.Warning);
                return;
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField(Application.isPlaying ? "Captured Body" : "Configured Body", EditorStyles.boldLabel);

            // The Body preset is the place to edit these dimensions.
            using (new EditorGUI.DisabledScope(true))
            {
                StudioGUI.FloatField<PlayerBodyPreset>(radiusLabel, settings.Radius, "radius");
                StudioGUI.FloatField<PlayerBodyPreset>(heightLabel, settings.Height, "height");
            }
        }

        #endregion

        #endregion
    }
}
