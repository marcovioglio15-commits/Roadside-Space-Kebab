using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Creates a separate master preset and module presets for a new player.</summary>
    internal static class PlayerConfigurationCopy
    {
        #region Methods

        #region Configuration Copies

        /// <summary>Copies the master and points its slots to the copied module presets.</summary>
        /// <param name="source">Default master to copy.</param>
        /// <param name="folder">New folder for this player's presets.</param>
        /// <returns>The saved master copy.</returns>
        internal static PlayerMasterPreset Copy(PlayerMasterPreset source, string folder)
        {
            // Copy assigned slots. Empty slots stay empty.
            PlayerMasterPreset master = Copy(source, folder, "Master");
            PlayerInputPreset input = Copy(source.InputPreset, folder, "Input");
            PlayerCreationUtility.SetReferences(master, ("bodyPreset", Copy(source.BodyPreset, folder, "Body")),
                ("inputPreset", input), ("locomotionPreset", Copy(source.LocomotionPreset, folder, "Locomotion")),
                ("cameraPreset", Copy(source.CameraPreset, folder, "Camera")), ("toolsPreset", Copy(source.ToolsPreset, folder, "Tools")));
            AssetDatabase.SaveAssetIfDirty(master);
            return master;
        }

        /// <summary>Saves a preset copy with the same settings and content references.</summary>
        /// <typeparam name="T">Preset type to copy.</typeparam>
        /// <param name="source">Assigned source asset, or null for an empty slot.</param>
        /// <param name="folder">Folder for the copy.</param>
        /// <param name="name">Filename without the asset extension.</param>
        /// <returns>The saved copy, or null when the slot is empty.</returns>
        private static T Copy<T>(T source, string folder, string name) where T : ScriptableObject
        {
            if (source == null)
                return null;
            T copy = UnityEngine.Object.Instantiate(source);
            copy.name = name;
            AssetDatabase.CreateAsset(copy, folder + "/" + name + ".asset");
            return copy;
        }
        #endregion

        #endregion
    }
}
