using StudioGUI = CatOnASkateboard.StudioColors.Editor.StudioFieldGUI;
using CatOnASkateboard.StudioColors.Editor;
using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Places a player from a saved master preset in the chosen scene.</summary>
    [Serializable]
    internal sealed class PlayerStudioPlacement
    {
        #region Serialized State

        [Header("Placement")]
        [Tooltip("Saved scene to place the player in. Unity opens it alongside loaded scenes if needed.")]
        [SerializeField]
        private SceneAsset sceneAsset;

        [Tooltip("Name of the new root GameObject.")]
        [SerializeField]
        private string playerName = "Player";

        [Tooltip("World position of the new player's feet.")]
        [SerializeField]
        private Vector3 position;

        [Tooltip("Rotation around world Y in degrees.")]
        [SerializeField]
        [Range(-180f, 180f)]
        private float yaw;

        [Tooltip("Disables other cameras and listeners in the destination scene. Supports Undo.")]
        [SerializeField]
        private bool usePlayerView = true;

        #endregion

        #region Labels

        private static readonly GUIContent sceneLabel = new GUIContent("Scene", "Saved scene that receives the player. Other scenes stay loaded.");
        private static readonly GUIContent nameLabel = new GUIContent("Player Name", "Name for the new player root.");
        private static readonly GUIContent positionLabel = new GUIContent("Position", "World position of the player's feet, in metres.");
        private static readonly GUIContent yawLabel = new GUIContent("Yaw", "Turn the player around world Y in degrees.");
        private static readonly GUIContent placeLabel = new GUIContent("Place Player", "Place a player from the saved master and create a prefab for it.");

        #endregion

        #region Methods

        #region Controls

        /// <summary>Shows placement options and tries to create the player when you click Place Player.</summary>
        /// <param name="master">Selected master preset, if any.</param>
        /// <param name="createdHost">Receives the new scene player on success.</param>
        /// <param name="warning">Receives the reason placement stopped.</param>
        /// <returns>True when you click Place Player, including when placement fails.</returns>
        public bool Draw(PlayerMasterPreset master, out PlayerHost createdHost, out string warning)
        {
            createdHost = null;
            warning = string.Empty;

            sceneAsset = (SceneAsset)StudioGUI.ObjectField(sceneLabel, sceneAsset, typeof(SceneAsset), false);
            playerName = StudioGUI.TextField(nameLabel, playerName);
            position = StudioGUI.Vector3Field(positionLabel, position);
            yaw = StudioGUI.FloatField<PlayerStudioPlacement>(yawLabel, yaw, nameof(yaw));
            if (master != null && master.CameraPreset != null)
                usePlayerView = StudioGUI.Toggle(new GUIContent("Use Player View",
                    "Disable other cameras and listeners in this scene. Supports Undo."), usePlayerView);

            // Require a master because PlayerHost reads its Body and other modules from it.
            if (master == null)
                EditorGUILayout.LabelField("Choose a master to place its player.", EditorStyles.wordWrappedLabel);

            using (new EditorGUI.DisabledScope(master == null))
            {
                if (!StudioButton.Draw(placeLabel))
                    return false;

                TryPlace(master, out createdHost, out warning);
                return true;
            }
        }

        /// <summary>Sets the placement destination to the selected player's saved scene.</summary>
        /// <param name="path">Scene asset path, or empty for an unsaved scene.</param>
        public void UseScene(string path)
        {
            if (!string.IsNullOrEmpty(path))
                sceneAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
        }

        #endregion

        #region Creation

        /// <summary>Builds and places the configured player and records scene placement for Undo.</summary>
        /// <param name="master">Saved master preset to use.</param>
        /// <param name="createdHost">Receives the scene player on success.</param>
        /// <param name="warning">Receives the first placement or settings problem.</param>
        /// <returns>True when the player was placed and recorded for Undo.</returns>
        public bool TryPlace(PlayerMasterPreset master, out PlayerHost createdHost, out string warning)
        {
            // Check the destination, pose and master before opening a scene.
            createdHost = null;
            warning = string.Empty;
            if (EditorApplication.isPlayingOrWillChangePlaymode || sceneAsset == null || master == null || !EditorUtility.IsPersistent(master))
            {
                warning = "Placement requires Edit mode, a saved scene and a saved master.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(playerName) || playerName.IndexOfAny(System.IO.Path.GetInvalidFileNameChars()) >= 0 || !float.IsFinite(position.x) || !float.IsFinite(position.y)
                || !float.IsFinite(position.z) || !float.IsFinite(yaw))
            {
                warning = "Enter a player name and finite position and yaw values.";
                return false;
            }

            if (!PlayerCreationUtility.TryValidate(master, out _, out warning))
                return false;

            // Open the destination alongside the existing scenes if it is unloaded.
            GameObject player = null;
            try
            {
                string masterPath = AssetDatabase.GetAssetPath(master);
                string scenePath = AssetDatabase.GetAssetPath(sceneAsset);
                Scene scene = SceneManager.GetSceneByPath(scenePath);
                if (!scene.isLoaded)
                {
                    scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
                    master = AssetDatabase.LoadAssetAtPath<PlayerMasterPreset>(masterPath);
                }

                // Build the player and update its camera for the final placement pose.
                player = PlayerCreationUtility.Create(master, scene, playerName);
                createdHost = player.GetComponent<PlayerHost>();
                player.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
                if (PrefabUtility.IsPartOfPrefabInstance(player))
                    PrefabUtility.RecordPrefabInstancePropertyModifications(player.transform);
                PlayerCameraRig rig = player.GetComponent<PlayerCameraRig>();
                if (rig != null && master.CameraPreset.TryGetSettings(out PlayerCameraSettings camera, out _))
                {
                    rig.ApplyConfiguration(camera);
                    if (PrefabUtility.IsPartOfPrefabInstance(rig.View))
                        PrefabUtility.RecordPrefabInstancePropertyModifications(rig.View.transform);
                }
                // Give this placement its own prefab in the project's Players folder.
                {
                    string folder = PlayerDefaultAssets.ContentRoot + "/Players";
                    if (!AssetDatabase.IsValidFolder(folder))
                        AssetDatabase.CreateFolder(PlayerDefaultAssets.ContentRoot, "Players");
                    string path = AssetDatabase.GenerateUniqueAssetPath(folder + "/" + playerName + ".prefab");
                    PrefabUtility.SaveAsPrefabAssetAndConnect(player, path, InteractionMode.UserAction);
                }
                Undo.IncrementCurrentGroup();
                int undoGroup = Undo.GetCurrentGroup();
                Undo.RegisterCreatedObjectUndo(player, "Place Player");
                if (usePlayerView && master.CameraPreset != null)
                    PlayerPlacementView.Activate(player, scene);
                EditorSceneManager.MarkSceneDirty(scene);
                Selection.activeGameObject = player;
                Undo.CollapseUndoOperations(undoGroup);
                Undo.IncrementCurrentGroup();
                SceneView.RepaintAll();
                return true;
            }
            catch (Exception exception)
            {
                // Remove the unfinished scene player if placement throws.
                if (player != null)
                    UnityEngine.Object.DestroyImmediate(player);

                createdHost = null;
                warning = "Player was not placed: " + exception.Message;
                return false;
            }
        }

        #endregion

        #endregion
    }
}
