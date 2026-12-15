using System;
using System.Collections.Generic;
using System.Linq;
using CatOnASkateboard.MenuStudio;
using CatOnASkateboard.ObjectsLogicStudio;
using CatOnASkateboard.PlayerStudio;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RoadsideSpaceKebab.Editor
{
    /// <summary>Connects the main gameplay scene to menus, day plans, audio, and Build Settings.</summary>
    public static class ProjectSceneSetup
    {
        #region Properties

        /// <summary>Menu preset that stores the project's main gameplay scene.</summary>
        public static MenuPreset Menu => AssetDatabase.LoadAssetAtPath<MenuPreset>("Assets/ScriptableObjects/Presets_Modules/Menu/SO_MenuPreset.asset");

        #endregion

        #region Methods

        #region Applying

        /// <summary>Validates and saves the chosen scene setup, then updates its project references.</summary>
        /// <param name="path">Path of the saved gameplay scene.</param>
        public static void Apply(string path)
        {
            // Check the gameplay and menu scenes before changing any references.
            if (EditorApplication.isPlayingOrWillChangePlaymode || Menu == null || AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null)
                throw new InvalidOperationException("Choose a saved gameplay scene outside Play Mode.");
            if (path == Menu.MainMenuScene || path == Menu.PauseScene)
                throw new InvalidOperationException("The gameplay scene must differ from Main Menu and Pause Menu.");
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Menu.MainMenuScene) == null
                || !string.IsNullOrEmpty(Menu.PauseScene) && AssetDatabase.LoadAssetAtPath<SceneAsset>(Menu.PauseScene) == null)
                throw new InvalidOperationException("Assign existing Main Menu and Pause scenes in MenuPreset first.");
            Scene scene = SceneManager.GetSceneByPath(path);
            if (scene.IsValid() && scene.isDirty)
                throw new InvalidOperationException("Save the selected gameplay scene before applying its project links.");
            bool opened = !scene.isLoaded;
            if (opened)
                scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                // Audio and the pause overlay both need the scene's active player.
                PlayerHost[] players = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlayerHost>(true)).ToArray();
                if (players.Length != 1 || !players[0].gameObject.activeInHierarchy)
                    throw new InvalidOperationException("The main scene needs one active Player Studio host before audio can be connected.");
                ProjectAudioSetup.ValidatePlayer(players[0]);
                string previous = Menu.GameplayScene;
                ProjectAudioSetup.ConfigurePlayerPrefab();
                ProjectAudioSetup.ConfigureScene(scene, players[0]);
                MenuSceneOverlay overlay = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MenuSceneOverlay>(true)).FirstOrDefault();
                if (overlay == null)
                    overlay = Undo.AddComponent<MenuSceneOverlay>(players[0].gameObject);
                Undo.RecordObject(overlay, "Connect pause menu");
                overlay.Preset = Menu;
                PrefabUtility.RecordPrefabInstancePropertyModifications(overlay);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene))
                    throw new InvalidOperationException("Unity could not save the selected gameplay scene.");

                // Point every menu preset to the new gameplay scene.
                foreach (MenuPreset preset in Assets<MenuPreset>())
                {
                    Undo.RecordObject(preset, "Change main gameplay scene");
                    preset.GameplayScene = path;
                    EditorUtility.SetDirty(preset);
                    AssetDatabase.SaveAssetIfDirty(preset);
                }
                // Keep day-specific scenes. Update only days that used the previous main scene.
                foreach (SpawnFlowPlan plan in Assets<SpawnFlowPlan>())
                {
                    Undo.RecordObject(plan, "Reconnect day scenes");
                    foreach (SpawnFlowDay day in plan.Days)
                        if (day != null && day.Scene == previous)
                            day.Scene = path;
                    EditorUtility.SetDirty(plan);
                    AssetDatabase.SaveAssetIfDirty(plan);
                }
                BuildScenes(path, previous);
            }
            finally
            {
                // Close the gameplay scene only if this command opened it.
                if (opened)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        /// <summary>Lists the Main Menu first, gameplay second, and the other referenced scenes after them.</summary>
        /// <param name="gameplay">New main gameplay scene.</param>
        /// <param name="previous">Old main scene. Keep it only if a current flow still references it.</param>
        private static void BuildScenes(string gameplay, string previous)
        {
            List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>();
            HashSet<string> included = new HashSet<string>();
            AddScene(Menu.MainMenuScene, scenes, included);
            AddScene(gameplay, scenes, included);
            AddScene(Menu.PauseScene, scenes, included);
            foreach (SpawnFlowPlan plan in Assets<SpawnFlowPlan>())
            {
                foreach (SpawnFlowDay day in plan.Days)
                    if (day != null)
                        AddScene(day.Scene, scenes, included);
                AddScene(plan.PauseScene, scenes, included);
                if (!plan.Loop)
                    AddScene(plan.MainMenu, scenes, included);
            }
            // Keep unrelated build entries and skip paths already in the list.
            foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
                if (scene.path != previous && included.Add(scene.path))
                    scenes.Add(scene);
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        /// <summary>Adds a saved scene once to the build list.</summary>
        /// <param name="path">Optional existing scene asset path.</param>
        /// <param name="scenes">Ordered build entries.</param>
        /// <param name="included">Paths already added.</param>
        private static void AddScene(string path, List<EditorBuildSettingsScene> scenes, HashSet<string> included)
        {
            if (!string.IsNullOrEmpty(path) && AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null && included.Add(path))
                scenes.Add(new EditorBuildSettingsScene(path, true));
        }

        /// <summary>Finds project settings assets under Assets for the scene update.</summary>
        /// <typeparam name="T">Configuration asset type.</typeparam>
        /// <returns>Existing project assets of the requested type.</returns>
        private static IEnumerable<T> Assets<T>() where T : UnityEngine.Object
        {
            foreach (string guid in AssetDatabase.FindAssets("t:" + typeof(T).Name, new[] { "Assets" }))
                yield return AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));
        }

        #endregion

        #endregion
    }
}
