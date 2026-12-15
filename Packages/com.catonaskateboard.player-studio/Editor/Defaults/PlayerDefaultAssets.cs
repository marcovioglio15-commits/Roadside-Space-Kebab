using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.PackageManager;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Loads or creates Player Studio defaults in the project's writable content package.</summary>
    [InitializeOnLoad]
    internal static class PlayerDefaultAssets
    {
        #region Paths

        internal const string ContentRoot = "Packages/com.catonaskateboard.player-studio.content";
        internal const string DefaultsRoot = ContentRoot + "/Defaults";

        #endregion

        private static bool resolving;
        private static double resolveDeadline;

        #region Methods

        #region Bootstrap

        /// <summary>Schedules default setup after startup in an interactive Editor.</summary>
        static PlayerDefaultAssets()
        {
            // Batch callers can request defaults through Ensure.
            if (!Application.isBatchMode)
                EditorApplication.delayCall += Initialize;
        }

        /// <summary>Prepares the defaults and logs a warning if setup fails.</summary>
        private static void Initialize()
        {
            // Create assets from the main Editor in Edit Mode.
            if (EditorApplication.isPlayingOrWillChangePlaymode || AssetDatabase.IsAssetImportWorkerProcess())
                return;
            try
            {
                Ensure();
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Player Studio defaults could not be prepared: " + exception.Message);
            }
        }

        /// <summary>Registers the content package, restores missing files and fills in any defaults still absent.</summary>
        /// <returns>The default master, or null while Unity registers the package.</returns>
        internal static PlayerMasterPreset Ensure()
        {
            // Keeping content separate lets projects edit defaults even when the code comes from a registry.
            Directory.CreateDirectory(ContentRoot);
            string manifest = ContentRoot + "/package.json";
            if (!File.Exists(manifest))
                File.WriteAllText(manifest, @"{""name"":""com.catonaskateboard.player-studio.content"",""version"":""1.0.0"",""displayName"":""Player Studio Content"",""description"":""Editable Player Studio defaults for this project.""}");
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            if (!AssetDatabase.IsValidFolder(ContentRoot))
            {
                if (!resolving)
                {
                    resolving = true;
                    resolveDeadline = EditorApplication.timeSinceStartup + 60d;
                    Client.Resolve();
                    EditorApplication.update += FinishResolution;
                }
                return null;
            }
            // Restore deleted defaults first so existing references keep their saved IDs.
            PlayerDefaultRecovery.RestoreMissing();
            PlayerMasterPreset master = CreateMissing(DefaultsRoot);
            PlayerTestScene.Ensure();
            PlayerDefaultRecovery.CaptureMissing();
            return master;
        }

        /// <summary>Fills in missing default presets and creates the starter prefab if needed.</summary>
        /// <param name="folder">Writable content folder for the default collection.</param>
        /// <returns>The collection's existing or newly created master preset.</returns>
        internal static PlayerMasterPreset CreateMissing(string folder)
        {
            // Reuse existing presets so project edits carry over.
            EnsureFolder(folder);
            EnsureFolder(folder + "/Presets");
            EnsureFolder(folder + "/Player");
            PlayerBodyPreset body = Preset<PlayerBodyPreset>(folder, "Body", null);
            Preset<PlayerLocomotionPreset>(folder, "Locomotion", null);
            Preset<PlayerInputPreset>(folder, "Input", null);
            Preset<PlayerCameraPreset>(folder, "Camera", null);
            PlayerToolsPreset tools = Preset<PlayerToolsPreset>(folder, "Tools", null);
            // A new master starts with Body and Tools. Assign other modules when their inputs are ready.
            PlayerMasterPreset master = Preset<PlayerMasterPreset>(folder, "Master",
                value => PlayerCreationUtility.SetReferences(value, ("bodyPreset", body), ("toolsPreset", tools)));
            // Build the starter prefab in a preview scene and close it after saving.
            string prefabPath = folder + "/Player/PF_Player.prefab";
            if (!File.Exists(prefabPath))
            {
                Scene preview = EditorSceneManager.NewPreviewScene();
                try
                {
                    GameObject root = PlayerCreationUtility.Create(master, preview, "Player");
                    PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                }
                finally
                {
                    EditorSceneManager.ClosePreviewScene(preview);
                }
            }
            return master;
        }

        /// <summary>Resumes default setup when Unity registers the package, or warns after the timeout.</summary>
        private static void FinishResolution()
        {
            // Leave package resolution running between Editor updates.
            if (!AssetDatabase.IsValidFolder(ContentRoot) && EditorApplication.timeSinceStartup < resolveDeadline)
                return;
            EditorApplication.update -= FinishResolution;
            resolving = false;
            if (!AssetDatabase.IsValidFolder(ContentRoot))
                Debug.LogWarning("Player Studio content package is not registered yet. Reopen the tool after Package Manager finishes.");
            else
                Initialize();
        }

        #endregion

        #region Assets

        /// <summary>Loads a preset from its default path or creates it if the path is free.</summary>
        /// <typeparam name="T">Preset type expected at that path.</typeparam>
        /// <param name="folder">Default collection root.</param>
        /// <param name="name">Module name used in the filename.</param>
        /// <param name="configure">Optional setup for a newly created preset.</param>
        /// <returns>The saved preset.</returns>
        private static T Preset<T>(string folder, string name, Action<T> configure) where T : ScriptableObject
        {
            // Keep the existing file if the path is occupied by a different asset type.
            string path = folder + "/Presets/SO_" + name + ".asset";
            T existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null)
                return existing;
            if (File.Exists(path))
                throw new IOException("An incompatible asset already exists at " + path);
            T created = ScriptableObject.CreateInstance<T>();
            configure?.Invoke(created);
            AssetDatabase.CreateAsset(created, path);
            AssetDatabase.SaveAssetIfDirty(created);
            return created;
        }
        /// <summary>Creates missing asset folders once the content package is registered.</summary>
        /// <param name="path">Project-relative package content path.</param>
        private static void EnsureFolder(string path)
        {
            // Create parents first so AssetDatabase can register the new folder.
            if (AssetDatabase.IsValidFolder(path))
                return;
            if (string.IsNullOrEmpty(path) || path == "Packages")
                throw new IOException("The content package must be registered before creating defaults.");
            string parent = Path.GetDirectoryName(path).Replace(Path.DirectorySeparatorChar, '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        #endregion

        #endregion
    }
}
