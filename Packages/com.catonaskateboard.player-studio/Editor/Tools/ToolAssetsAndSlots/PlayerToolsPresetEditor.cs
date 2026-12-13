using StudioGUI = CatOnASkateboard.StudioColors.Editor.StudioFieldGUI;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Shows Player Studio's Tools controls on the saved preset Inspector.</summary>
    [CustomEditor(typeof(PlayerToolsPreset))]
    internal sealed class PlayerToolsPresetEditor : UnityEditor.Editor
    {
        #region Serialized Fields

        [Header("Preview Hierarchy")]
        [Tooltip("Player prefab or scene object used to browse target paths.")]
        [SerializeField]
        private GameObject hierarchySource;

        #endregion

        #region Methods

        #region Inspector

        /// <summary>Edits the saved Tools preset and shows the first setting to fix.</summary>
        public override void OnInspectorGUI()
        {
            // Use the same fields as the Player Studio Tools tab.
            serializedObject.Update();
            hierarchySource = (GameObject)StudioGUI.ObjectField(new GUIContent("Hierarchy Source",
                "Choose a player prefab or scene object to browse its children."), hierarchySource, typeof(GameObject), true);
            PlayerToolsControls.DrawSettings(serializedObject, hierarchySource != null ? hierarchySource.transform : null);
            serializedObject.ApplyModifiedProperties();
            if (!((PlayerToolsPreset)target).TryValidate(out string warning))
                EditorGUILayout.LabelField(warning, EditorStyles.wordWrappedMiniLabel);
        }

        #endregion

        #endregion
    }
}
