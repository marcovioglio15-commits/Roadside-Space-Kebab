using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Checks which players Apply affects and saves their Player Studio setup to their prefabs.</summary>
    internal sealed class PlayerPrefabConfiguration
    {
        #region State

        private readonly List<PlayerHost> hosts = new List<PlayerHost>();

        #endregion

        #region Methods

        #region Preparation

        /// <summary>Checks players affected by preset edits or a scene camera draft before Apply writes anything.</summary>
        /// <param name="preset">Pending preset edits. The batch can be empty for scene-only changes.</param>
        /// <param name="camera">Scene camera draft, if it is open.</param>
        /// <param name="plan">Receives the players that Apply will update.</param>
        /// <param name="warning">Receives the first prefab or settings problem.</param>
        /// <returns>True when the affected players and their prefabs pass the checks.</returns>
        internal static bool TryPrepare(PlayerPresetBatch preset, PlayerCameraSceneSession camera, out PlayerPrefabConfiguration plan, out string warning)
        {
            // Look through loaded scene players, including inactive ones.
            plan = new PlayerPrefabConfiguration();
            warning = string.Empty;
            foreach (PlayerHost host in UnityEngine.Object.FindObjectsByType<PlayerHost>(FindObjectsInactive.Include))
            {
                if (EditorUtility.IsPersistent(host) || !host.gameObject.scene.IsValid()
                    || EditorSceneManager.IsPreviewScene(host.gameObject.scene) || host.MasterPreset == null)
                    continue;
                // Include the player with an explicit camera draft and players using the affected presets.
                PlayerMasterPreset master = host.MasterPreset;
                bool selected = camera != null && camera.HasChanges && camera.Host == host;
                if (!selected && preset.Find(master) == null && !preset.Affects(master, "bodyPreset", master.BodyPreset)
                    && !preset.Affects(master, "inputPreset", master.InputPreset) && !preset.Affects(master, "locomotionPreset", master.LocomotionPreset)
                    && !preset.Affects(master, "cameraPreset", master.CameraPreset)
                    && !preset.Affects(master, "toolsPreset", master.ToolsPreset))
                    continue;
                if (!PlayerPrefabUtility.TryGetPath(host, out _, out warning)
                    || !preset.TryValidate(master, out warning))
                    return false;
                // Camera and anchor references must be storable inside the player prefab.
                PlayerCameraRig rig = host.GetComponent<PlayerCameraRig>();
                Camera view = camera != null && camera.HasChanges && camera.Host == host ? camera.View : rig != null ? rig.View : null;
                Transform target = camera != null && camera.HasChanges && camera.Host == host ? camera.Target : rig != null ? rig.Target : null;
                if (view != null && !view.transform.IsChildOf(host.transform)
                    || target != null && !target.IsChildOf(host.transform))
                {
                    warning = "Choose a camera and focus anchor inside the player hierarchy so the prefab can save them.";
                    return false;
                }
                plan.hosts.Add(host);
            }
            plan.RetainPrefabOwners(camera != null && camera.HasChanges ? camera.Host : null);
            return true;
        }

        /// <summary>Keeps one scene instance per prefab source so setup is written once.</summary>
        /// <param name="preferred">Player whose scene camera draft takes priority.</param>
        private void RetainPrefabOwners(PlayerHost preferred)
        {
            // Put the edited player first. Unity passes prefab changes to the other instances.
            if (preferred != null && hosts.Remove(preferred))
                hosts.Insert(0, preferred);
            HashSet<PlayerHost> sources = new HashSet<PlayerHost>();
            for (int index = 0; index < hosts.Count; index++)
            {
                PlayerHost source = PrefabUtility.GetCorrespondingObjectFromSource(hosts[index]);
                if (source != null && !sources.Add(source))
                    hosts.RemoveAt(index--);
            }
        }

        #endregion

        #region Application

        /// <summary>Backs up each affected prefab before Apply starts writing.</summary>
        /// <param name="snapshot">File backups for the current Apply.</param>
        internal void CaptureFiles(PlayerPresetSaveSnapshot snapshot)
        {
            foreach (PlayerHost host in hosts)
                if (PlayerPrefabUtility.TryGetPath(host, out string path, out _))
                    snapshot.Capture(path);
        }

        /// <summary>Sets up root components before camera and tool links are applied.</summary>
        internal void Configure()
        {
            foreach (PlayerHost host in hosts)
                PlayerRootConfiguration.Apply(host);
        }

        /// <summary>Saves the affected players and tracks new prefab paths for recovery.</summary>
        /// <param name="snapshot">File backups and paths to remove if Apply fails.</param>
        internal void Save(PlayerPresetSaveSnapshot snapshot)
        {
            foreach (PlayerHost host in hosts)
                Save(host, snapshot);
        }

        /// <summary>Saves the configured player as a new prefab or updates its source prefab.</summary>
        /// <param name="host">Scene player to save.</param>
        /// <param name="snapshot">File recovery record for this Apply.</param>
        private static void Save(PlayerHost host, PlayerPresetSaveSnapshot snapshot)
        {
            // Scene-only players get a new prefab that includes their full hierarchy.
            if (!PlayerPrefabUtility.TryGetPath(host, out string path, out string warning))
                throw new InvalidOperationException(warning);
            if (path.Length == 0)
            {
                string folder = PlayerDefaultAssets.ContentRoot + "/Players";
                if (!AssetDatabase.IsValidFolder(folder))
                    AssetDatabase.CreateFolder(PlayerDefaultAssets.ContentRoot, "Players");
                path = AssetDatabase.GenerateUniqueAssetPath(folder + "/" + host.name + ".prefab");
                snapshot.Capture(path);
                if (PrefabUtility.SaveAsPrefabAssetAndConnect(host.gameObject, path, InteractionMode.UserAction) == null)
                    throw new InvalidOperationException("Unity could not save the player prefab.");
                return;
            }

            // Record the configured values before Unity updates the instance from the prefab.
            PlayerCameraRig rig = host.GetComponent<PlayerCameraRig>();
            foreach (Component component in host.GetComponents<Component>())
                PlayerPrefabProperties.Record(component, host);
            if (rig != null && rig.View != null)
                foreach (Component component in rig.View.GetComponents<Component>())
                    PlayerPrefabProperties.Record(component, host);

            // Add camera, model and anchor children before saving references to them.
            if (rig != null && rig.Model != null)
                PlayerPrefabUtility.ApplyChild(rig.Model.gameObject, path);
            if (rig != null && rig.Target != null)
                PlayerPrefabUtility.ApplyChild(rig.Target.gameObject, path);
            if (rig != null && rig.View != null)
            {
                PlayerPrefabUtility.ApplyChild(rig.View.gameObject, path);
                // Save the camera pose, lens and enabled states owned by Player Studio.
                foreach (Component component in rig.View.GetComponents<Component>())
                    PlayerPrefabProperties.Apply(component, host, path);
            }
            // Add root modules before writing their individual fields.
            foreach (Component component in host.GetComponents<Component>())
                if (component is PlayerInput || component is PlayerInputBridge || component is PlayerCharacterControllerMotor
                    || component is PlayerCameraRig || component is PlayerTools || component is CharacterController)
                    if (PrefabUtility.GetCorrespondingObjectFromSourceAtPath(component, path) == null)
                        PrefabUtility.ApplyAddedComponent(component, path, InteractionMode.UserAction);
            PlayerPrefabProperties.Apply(host.BodyController, host, path);
            PlayerPrefabProperties.Apply(host.GetComponent<PlayerInput>(), host, path);
            PlayerPrefabProperties.Apply(host.GetComponent<PlayerInputBridge>(), host, path);
            PlayerPrefabProperties.Apply(host.GetComponent<PlayerTools>(), host, path);
            PlayerPrefabProperties.Apply(host.GetComponent<PlayerCharacterControllerMotor>(), host, path);
            PlayerPrefabProperties.Apply(rig, host, path);
            PlayerPrefabProperties.Apply(host, host, path);
        }

        #endregion

        #endregion
    }
}
