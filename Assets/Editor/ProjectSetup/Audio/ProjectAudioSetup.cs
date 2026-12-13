using System;
using System.IO;
using System.Linq;
using CatOnASkateboard.AudioStudio;
using CatOnASkateboard.AudioStudio.Editor;
using CatOnASkateboard.ObjectsLogicStudio;
using CatOnASkateboard.MenuStudio;
using CatOnASkateboard.PlayerStudio;
using RoadsideSpaceKebab.Audio;
using RoadsideSpaceKebab.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RoadsideSpaceKebab.Editor
{
    /// <summary>Sets up FMOD banks, audio components, and listeners for the project scenes and prefabs.</summary>
    public static class ProjectAudioSetup
    {
        #region Properties

        /// <summary>Project audio preset edited in Audio Studio.</summary>
        public static AudioPreset Preset => AssetDatabase.LoadAssetAtPath<AudioPreset>("Assets/ScriptableObjects/Presets_Modules/Audio/SO_AudioPreset.asset");

        #endregion

        #region Methods
        #region Menu Setup

        /// <summary>Connects audio when the user selects Connect Audio Studio on a Menu Host.</summary>
        /// <param name="command">Context menu with the selected host.</param>
        [MenuItem("CONTEXT/MenuHost/Connect Audio Studio")]
        private static void ConnectMenu(UnityEditor.MenuCommand command)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("Connect menu audio outside Play Mode.");
                return;
            }
            ConfigureMenu(command.context as MenuHost);
        }

        /// <summary>Assigns audio routing and adds playback to the Main Menu.</summary>
        /// <param name="host">Main Menu or Pause Menu host to connect.</param>
        public static void ConfigureMenu(MenuHost host)
        {
            if (host == null || Preset == null)
                throw new InvalidOperationException("Select a menu host and an Audio Preset before connecting audio.");
            MenuAudioRouting routing = host.GetComponent<MenuAudioRouting>();
            if (routing == null)
                routing = Undo.AddComponent<MenuAudioRouting>(host.gameObject);
            using (SerializedObject data = new SerializedObject(routing))
            {
                data.FindProperty("preset").objectReferenceValue = Preset;
                data.ApplyModifiedProperties();
            }
            // The Pause Menu uses the player's playback component.
            if (host.Kind != MenuKind.Main)
                return;
            GameplayAudio audio = host.GetComponent<GameplayAudio>();
            if (audio == null)
                audio = Undo.AddComponent<GameplayAudio>(host.gameObject);
            using (SerializedObject data = new SerializedObject(audio))
            {
                data.FindProperty("preset").objectReferenceValue = Preset;
                data.FindProperty("music").stringValue = string.Empty;
                data.ApplyModifiedProperties();
            }
            PrefabUtility.RecordPrefabInstancePropertyModifications(routing);
            PrefabUtility.RecordPrefabInstancePropertyModifications(audio);
        }

        #endregion

        #region Player Setup

        /// <summary>Checks for the audio preset and a player camera before scene setup writes changes.</summary>
        /// <param name="player">Active player in the selected gameplay scene.</param>
        public static void ValidatePlayer(PlayerHost player)
        {
            if (Preset == null || CameraFor(player) == null)
                throw new InvalidOperationException("Assign AudioPreset and an enabled player camera before connecting gameplay audio.");
        }

        /// <summary>Connects the FMOD banks and saves audio setup in both player prefabs.</summary>
        public static void ConfigurePlayerPrefab()
        {
            ConnectBanks();
            ConfigurePrefab("Assets/Prefabs/PF_Player.prefab");
            ConfigurePrefab("Packages/com.catonaskateboard.player-studio.content/Players/PF_Player.prefab");
        }

        /// <summary>Opens one player prefab for editing and saves its audio components.</summary>
        /// <param name="path">Player prefab asset path.</param>
        private static void ConfigurePrefab(string path)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                PlayerHost player = root.GetComponent<PlayerHost>();
                ValidatePlayer(player);
                Configure(player);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>Configures FMOD from the audio preset and copies banks for the active build target.</summary>
        public static void ConnectBanks()
        {
            // Resolve the bank directory from the FMOD project or the preset's bank path.
            string bankPath = Preset.Connection.UseStudioProject
                ? FmodBankPaths.FromProject(Path.GetFullPath(Preset.Connection.ProjectPath))
                : Path.GetFullPath(Preset.Connection.BankPath);
            if (!Directory.Exists(bankPath))
                throw new InvalidOperationException("Build the FMOD banks in the project's configured output directory first.");
            string relative = FileUtil.GetProjectRelativePath(bankPath.Replace('\\', '/'));
            FMODUnity.Settings settings = FMODUnity.Settings.Instance;
            Undo.RecordObject(settings, "Connect gameplay FMOD banks");
            settings.HasSourceProject = Preset.Connection.UseStudioProject;
            settings.HasPlatforms = Preset.Connection.BanksHavePlatforms;
            settings.SourceProjectPath = Preset.Connection.ProjectPath;
            settings.SourceBankPath = string.IsNullOrEmpty(relative) ? bankPath.Replace('\\', '/') : relative;
            settings.BankLoadType = Preset.Connection.AutomaticBankLoading ? FMODUnity.BankLoadType.All : FMODUnity.BankLoadType.None;
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssetIfDirty(settings);
            // Refresh events before copying the banks used by the build.
            FMODUnity.EventManager.RefreshBanks();
            FMODUnity.EventManager.CopyToStreamingAssets(EditorUserBuildSettings.activeBuildTarget);
        }

        /// <summary>Connects gameplay audio to the scene player and removes other playback components in the scene.</summary>
        /// <param name="scene">Gameplay scene being configured.</param>
        /// <param name="player">Its validated Player Studio host.</param>
        public static void ConfigureScene(Scene scene, PlayerHost player)
        {
            GameplayAudio selected = Configure(player);
            foreach (GameplayAudio duplicate in scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<GameplayAudio>(true)))
                if (duplicate != selected)
                    Undo.DestroyObjectImmediate(duplicate);
        }

        /// <summary>Sets the player's audio preset, radio event, and camera listener.</summary>
        /// <param name="player">Prefab contents or scene player receiving the configured components.</param>
        /// <returns>The player's enabled gameplay audio component.</returns>
        private static GameplayAudio Configure(PlayerHost player)
        {
            GameplayAudio audio = player.GetComponent<GameplayAudio>();
            if (audio == null)
                audio = Undo.AddComponent<GameplayAudio>(player.gameObject);
            using (SerializedObject data = new SerializedObject(audio))
            {
                data.FindProperty("preset").objectReferenceValue = Preset;
                data.FindProperty("music").stringValue = "mus_radio";
                data.ApplyModifiedProperties();
            }
            Undo.RecordObject(audio, "Enable gameplay FMOD adapter");
            audio.enabled = true;
            // Keep the 3D listener on the camera that drives gameplay.
            Camera camera = CameraFor(player);
            FMODUnity.StudioListener listener = camera.GetComponent<FMODUnity.StudioListener>();
            if (listener == null)
                listener = Undo.AddComponent<FMODUnity.StudioListener>(camera.gameObject);
            Undo.RecordObject(listener, "Enable gameplay FMOD listener");
            listener.enabled = true;
            PrefabUtility.RecordPrefabInstancePropertyModifications(audio);
            PrefabUtility.RecordPrefabInstancePropertyModifications(listener);
            return audio;
        }

        /// <summary>Finds the enabled camera to use as the player's FMOD listener.</summary>
        /// <param name="player">Host whose hierarchy contains the gameplay view.</param>
        /// <returns>The observer camera or the player's only enabled camera. Null when neither is available.</returns>
        private static Camera CameraFor(PlayerHost player)
        {
            if (player == null)
                return null;
            HoverObserver observer = player.GetComponentInChildren<HoverObserver>(true);
            // Use the observer's camera first when the player has several views.
            if (observer != null && observer.ConfiguredView != null && observer.ConfiguredView.enabled)
                return observer.ConfiguredView;
            Camera[] cameras = player.GetComponentsInChildren<Camera>(true).Where(camera => camera.enabled).ToArray();
            return cameras.Length == 1 ? cameras[0] : null;
        }

        #endregion

        #endregion
    }
}
