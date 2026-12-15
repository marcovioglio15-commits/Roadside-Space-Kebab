using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Builds the temporary Quick Play scene and player prefab.</summary>
    internal static class PlayerQuickPlayScene
    {
        #region Methods

        /// <summary>Copies the test scene and saves a player prefab to spawn when it loads.</summary>
        /// <param name="state">Player Studio drafts and optional scene player to copy.</param>
        /// <param name="folder">Temporary folder for this run.</param>
        /// <returns>The copied scene to use as Unity's Play start scene.</returns>
        internal static SceneAsset Build(PlayerStudioState state, string folder)
        {
            // Copy the saved obstacle course. Ask for a save if it has pending changes.
            PlayerTestScene.Ensure();
            Scene testScene = SceneManager.GetSceneByPath(PlayerTestScene.Path);
            if (testScene.IsValid() && testScene.isDirty)
                throw new InvalidOperationException("Save the Player Test scene before testing its latest obstacle changes.");
            string path = folder + "/Test.unity";
            if (!AssetDatabase.CopyAsset(PlayerTestScene.Path, path))
                throw new IOException("Unity could not copy the test scene.");
            PlayerMasterPreset master = PlayerQuickPlayConfiguration.Create(state, folder);
            Scene scene = EditorSceneManager.OpenPreviewScene(path);
            try
            {
                // Require one spawn marker so the temporary player has a clear start pose.
                PlayerTestSpawn spawn = null;
                foreach (GameObject root in scene.GetRootGameObjects())
                    foreach (PlayerTestSpawn marker in root.GetComponentsInChildren<PlayerTestSpawn>(true))
                    {
                        if (spawn != null)
                            throw new InvalidOperationException("The test scene must contain exactly one Player Test Spawn.");
                        spawn = marker;
                    }
                if (spawn == null)
                    throw new InvalidOperationException("Add one Player Test Spawn to the editable test scene.");
                if (master.CameraPreset == null)
                    throw new InvalidOperationException("Assign a Camera preset before Quick Play so the test has a player view.");
                AssetDatabase.SaveAssetIfDirty(master);
                GameObject player = CreatePlayer(state, master, scene);
                Position(state, player.transform, spawn.transform);
                ConfigureCamera(state, player.GetComponent<PlayerCameraRig>(), master);
                // Save the player separately. Quick Play spawns it when the copied scene loads.
                if (PrefabUtility.SaveAsPrefabAsset(player, folder + "/PF_Player.prefab") == null)
                    throw new IOException("Unity could not save the temporary test player.");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
            return AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
        }

        /// <summary>Copies the scene player or builds a fresh one from the test presets.</summary>
        /// <param name="state">Player Studio session with an optional selected player.</param>
        /// <param name="master">Master preset copied for this test.</param>
        /// <param name="scene">Temporary preview scene.</param>
        /// <returns>The temporary player root with its test modules connected.</returns>
        private static GameObject CreatePlayer(PlayerStudioState state, PlayerMasterPreset master, Scene scene)
        {
            // A scene player brings its existing children and tool references into the test.
            if (state.PreviewHost == null)
                return PlayerCreationUtility.Create(master, scene, "Test Player");
            GameObject copy = UnityEngine.Object.Instantiate(state.PreviewHost.gameObject);
            copy.name = "Test Player";
            SceneManager.MoveGameObjectToScene(copy, scene);
            PlayerHost host = copy.GetComponent<PlayerHost>();
            PlayerCreationUtility.SetReferences(host, ("masterPreset", master));
            PlayerRootConfiguration.Apply(host);
            PlayerCameraRig rig = copy.GetComponent<PlayerCameraRig>();
            if (rig == null)
                rig = copy.AddComponent<PlayerCameraRig>();
            Camera view = rig.View;
            if (view == null || !view.transform.IsChildOf(copy.transform))
            {
                GameObject child = new GameObject("Player Camera", typeof(Camera), typeof(AudioListener));
                child.transform.SetParent(copy.transform, false);
                view = child.GetComponent<Camera>();
            }
            PlayerCreationUtility.SetReferences(rig, ("host", host), ("view", view),
                ("input", copy.GetComponent<UnityEngine.InputSystem.PlayerInput>()),
                ("motor", copy.GetComponent<PlayerCharacterControllerMotor>()));
            rig.enabled = true;
            return copy;
        }

        /// <summary>Places the test player at the spawn marker with its draft pose applied.</summary>
        /// <param name="state">Player Studio session with the selected player and pose draft.</param>
        /// <param name="player">Temporary player root to place.</param>
        /// <param name="spawn">Spawn marker in the test scene.</param>
        private static void Position(PlayerStudioState state, Transform player, Transform spawn)
        {
            Vector3 displacement = Vector3.zero;
            Quaternion rotation = Quaternion.identity;
            Vector3 scale = Vector3.one;
            if (state.PreviewHost != null)
            {
                // Place the offset from the original player in the spawn marker's frame.
                displacement = state.Transform.WorldPosition - state.PreviewHost.transform.position;
                rotation = state.Transform.WorldRotation;
                scale = state.Transform.WorldMatrix.lossyScale;
            }
            player.SetPositionAndRotation(spawn.position + spawn.rotation * displacement, spawn.rotation * rotation);
            player.localScale = scale;
            // Set the capsule after moving and scaling the test root.
            PlayerHost host = player.GetComponent<PlayerHost>();
            host.MasterPreset.TryGetBodySettings(out PlayerBodySettings body, out _);
            if (!PlayerCharacterControllerBody.TryConfigure(host.BodyController, host.transform, body, out string bodyWarning))
                throw new InvalidOperationException(bodyWarning);
        }

        /// <summary>Copies camera options and finds the chosen anchor and model on the test player.</summary>
        /// <param name="state">Player Studio session with the scene camera choices.</param>
        /// <param name="rig">Camera rig on the test player.</param>
        /// <param name="master">Test master with the camera settings to apply.</param>
        private static void ConfigureCamera(PlayerStudioState state, PlayerCameraRig rig, PlayerMasterPreset master)
        {
            if (state.CameraScene.View != null)
                EditorUtility.CopySerialized(state.CameraScene.View, rig.View);
            // Resolve each selected child by its path inside the player copy.
            foreach ((string Name, Transform Source) role in new[]
                { ("target", state.CameraScene.Target), ("model", state.CameraScene.Model) })
            {
                Transform selected = null;
                if (role.Source != null && state.PreviewHost != null)
                {
                    if (!role.Source.IsChildOf(state.PreviewHost.transform))
                        throw new InvalidOperationException("Camera targets must belong to the selected player for Quick Play.");
                    selected = PlayerHierarchy.Resolve(rig.transform, AnimationUtility.CalculateTransformPath(role.Source, state.PreviewHost.transform));
                    if (selected == null)
                        throw new InvalidOperationException("Use unique hierarchy names for the camera targets before Quick Play.");
                }
                PlayerCreationUtility.SetReferences(rig, (role.Name, selected));
            }
            master.CameraPreset.TryGetSettings(out PlayerCameraSettings camera, out _);
            rig.View.enabled = true;
            rig.ApplyConfiguration(camera);
        }

        #endregion
    }
}
