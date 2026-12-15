using StudioGUI = CatOnASkateboard.StudioColors.Editor.StudioFieldGUI;
using System;
using CatOnASkateboard.MenuStudio;
using UnityEditor;
using UnityEngine;

namespace RoadsideSpaceKebab.Editor
{
    /// <summary>Lets the project set its main gameplay scene and repair its audio links.</summary>
    public sealed class MainSceneWindow : EditorWindow
    {
        #region State

        private SceneAsset selected;
        private string status = string.Empty;

        #endregion

        #region Methods

        #region Window

        /// <summary>Opens the project's Main Scene and Audio window.</summary>
        [MenuItem("Tools/Main Scene & Audio Validate")]
        public static void Open()
        {
            GetWindow<MainSceneWindow>("Main Scene & Audio Validate").Show();
        }

        /// <summary>Starts with the gameplay scene saved in the project menu preset.</summary>
        private void OnEnable()
        {
            MenuPreset menu = ProjectSceneSetup.Menu;
            selected = menu != null ? AssetDatabase.LoadAssetAtPath<SceneAsset>(menu.GameplayScene) : null;
        }

        /// <summary>Shows the saved scene and the commands for changing it or repairing audio.</summary>
        private void OnGUI()
        {
            MenuPreset menu = ProjectSceneSetup.Menu;
            if (menu == null)
            {
                EditorGUILayout.LabelField("Assign the project's MenuPreset asset before changing the main scene.", EditorStyles.wordWrappedLabel);
                return;
            }
            using (new EditorGUI.DisabledScope(true))
                StudioGUI.ObjectField(new GUIContent("Current Scene", "Gameplay scene opened by Play in the main menu."),
                    AssetDatabase.LoadAssetAtPath<SceneAsset>(menu.GameplayScene), typeof(SceneAsset), false);
            selected = (SceneAsset)StudioGUI.ObjectField(new GUIContent("New Scene", "Saved scene to use as the main gameplay scene."),
                selected, typeof(SceneAsset), false);
            using (new EditorGUI.DisabledScope(selected == null || EditorApplication.isPlayingOrWillChangePlaymode))
                if (GUILayout.Button(new GUIContent("Set Main Scene", "Connect the new scene and update menu links, matching days, audio, and Build Settings."), GUILayout.Width(150f)))
                    Run(() => ProjectSceneSetup.Apply(AssetDatabase.GetAssetPath(selected)));
            EditorGUILayout.Space();
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
                if (GUILayout.Button(new GUIContent("Repair Audio Links", "Run scene setup again to reconnect FMOD for the current gameplay scene."), GUILayout.Width(150f)))
                    Run(() => ProjectSceneSetup.Apply(menu.GameplayScene));
            if (!string.IsNullOrEmpty(status))
                EditorGUILayout.LabelField(status, EditorStyles.wordWrappedLabel);
        }

        /// <summary>Runs a setup command and displays its result in the window.</summary>
        /// <param name="operation">Command selected by the user.</param>
        private void Run(Action operation)
        {
            try
            {
                operation();
                status = "Main scene, menus, day plans, audio and Build Settings are connected.";
            }
            catch (Exception exception)
            {
                status = exception.Message;
                Debug.LogWarning(status);
            }
        }

        #endregion

        #endregion
    }
}
