using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Starts Player Studio Quick Play and restores the Editor's Play settings when the test ends.</summary>
    [InitializeOnLoad]
    internal static class PlayerQuickPlay
    {
        #region State

        private const string manifestPath = "Library/PlayerStudioQuickPlay.json";
        private const string sessions = PlayerTestScene.Folder + "/Sessions";
        private static bool preparing;
        private static bool active = File.Exists(manifestPath);
        private static string scenePath = string.Empty;

        /// <summary>Records the test folder and Play settings for recovery after a reload or interruption.</summary>
        [Serializable]
        private sealed class RunRecord
        {
            [Tooltip("Folder that holds this run's test scene and prefab.")]
            public string Folder;
            [Tooltip("Play start scene to restore when the test ends.")]
            public string PreviousScene;
            [Tooltip("Whether Unity focused the Game view on Play before the test.")]
            public bool PreviousFocused;
        }

        /// <summary>Whether Quick Play has a run that still needs to finish or clean up.</summary>
        internal static bool IsActive => active;

        /// <summary>Test scene path used to find the Quick Play camera.</summary>
        internal static string ScenePath => scenePath;

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Hooks Play Mode callbacks and queues recovery for any unfinished test.</summary>
        static PlayerQuickPlay()
        {
            // Recover the test scene path after a script reload.
            if (active)
                try
                {
                    scenePath = ReadRecord().Folder + "/Test.unity";
                }
                catch (Exception exception)
                {
                    Debug.LogWarning("Player Studio Quick Play recovery: " + exception.Message);
                }
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            SceneManager.sceneLoaded += SpawnPlayer;
            EditorApplication.delayCall += Recover;
        }

        /// <summary>Builds a temporary test scene from the current drafts and requests Play Mode.</summary>
        /// <param name="state">Player Studio session whose drafts will be tested.</param>
        /// <param name="warning">Receives the reason Quick Play could not start.</param>
        /// <returns>True when the test scene is ready and Play Mode has been requested.</returns>
        internal static bool TryStart(PlayerStudioState state, out string warning)
        {
            // One test can own the Play settings at a time.
            warning = string.Empty;
            if (EditorApplication.isPlayingOrWillChangePlaymode || IsActive || preparing)
            {
                warning = "Finish the current Play session before starting another test.";
                return false;
            }
            preparing = true;
            try
            {
                if (PlayerDefaultAssets.Ensure() == null)
                    throw new InvalidOperationException("Wait for the default content import to finish.");
                if (!AssetDatabase.IsValidFolder(sessions))
                    AssetDatabase.CreateFolder(PlayerTestScene.Folder, "Sessions");
                string id = Guid.NewGuid().ToString("N");
                RunRecord record = new RunRecord
                {
                    Folder = sessions + "/" + id,
                    PreviousScene = AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene),
                    PreviousFocused = PlayModeWindow.GetPlayModeFocused()
                };
                // Save recovery data before creating the test files.
                File.WriteAllText(manifestPath, JsonUtility.ToJson(record));
                active = true;
                AssetDatabase.CreateFolder(sessions, id);
                EditorSceneManager.playModeStartScene = PlayerQuickPlayScene.Build(state, record.Folder);
                scenePath = record.Folder + "/Test.unity";
                PlayModeWindow.SetPlayModeFocused(true);
                EditorApplication.EnterPlaymode();
                return true;
            }
            catch (Exception exception)
            {
                warning = "Quick Play could not start: " + exception.Message;
                preparing = false;
                Recover();
                return false;
            }
            finally
            {
                preparing = false;
            }
        }

        /// <summary>Exits Play Mode if Player Studio started the current run.</summary>
        internal static void Stop()
        {
            if (IsActive && EditorApplication.isPlaying)
                EditorApplication.ExitPlaymode();
        }

        /// <summary>Queues cleanup after Unity has returned to Edit Mode.</summary>
        /// <param name="change">Play Mode transition reported by Unity.</param>
        private static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredEditMode)
                EditorApplication.delayCall += Recover;
        }

        /// <summary>Places the prepared player when Unity loads this run's test scene.</summary>
        /// <param name="scene">Scene Unity has just loaded during Play.</param>
        /// <param name="mode">Load mode reported by Unity.</param>
        private static void SpawnPlayer(Scene scene, LoadSceneMode mode)
        {
            // Match the exact temporary scene before touching its objects.
            if (!active || !Application.isPlaying || scene.path != scenePath)
                return;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                // Disable the copied scene's players, cameras and listeners.
                foreach (PlayerHost host in root.GetComponentsInChildren<PlayerHost>(true))
                    host.gameObject.SetActive(false);
                foreach (Camera camera in root.GetComponentsInChildren<Camera>(true))
                    camera.enabled = false;
                foreach (AudioListener listener in root.GetComponentsInChildren<AudioListener>(true))
                    listener.enabled = false;
            }
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Path.GetDirectoryName(scenePath) + "/PF_Player.prefab");
            if (prefab == null)
            {
                Debug.LogWarning("Quick Play could not load its prepared player prefab.");
                Stop();
                return;
            }
            // Add the prefab built from the current draft.
            GameObject player = UnityEngine.Object.Instantiate(prefab);
            SceneManager.MoveGameObjectToScene(player, scene);
        }

        /// <summary>Restores the Play settings and removes the recorded test folder.</summary>
        private static void Recover()
        {
            // Wait until Play and test preparation have both finished.
            if (!IsActive || preparing || EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            try
            {
                RunRecord record = ReadRecord();
                EditorSceneManager.playModeStartScene = string.IsNullOrEmpty(record.PreviousScene)
                    ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(record.PreviousScene);
                PlayModeWindow.SetPlayModeFocused(record.PreviousFocused);
                if (AssetDatabase.IsValidFolder(record.Folder) && !AssetDatabase.DeleteAsset(record.Folder))
                    throw new IOException("Unity could not remove the completed Quick Play assets.");
                File.Delete(manifestPath);
                active = false;
                scenePath = string.Empty;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Player Studio Quick Play cleanup: " + exception.Message);
            }
        }

        /// <summary>Reads the recovery file and checks that it points to a Quick Play session folder.</summary>
        /// <returns>The checked test folder and previous Play settings.</returns>
        private static RunRecord ReadRecord()
        {
            // Require a GUID-named folder directly under Sessions before cleanup can use the path.
            RunRecord record = JsonUtility.FromJson<RunRecord>(File.ReadAllText(manifestPath));
            if (record == null || string.IsNullOrEmpty(record.Folder)
                || !record.Folder.StartsWith(sessions + "/", StringComparison.Ordinal)
                || !Guid.TryParseExact(record.Folder.Substring(sessions.Length + 1), "N", out _))
                throw new IOException("The Quick Play recovery file has an invalid session path.");
            return record;
        }

        #endregion

        #endregion
    }
}
