using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Finds the owning player prefab and applies selected hierarchy additions to it.</summary>
    internal static class PlayerPrefabUtility
    {
        #region Methods

        #region Validation

        /// <summary>Checks that Apply can write the scene player or its source prefab.</summary>
        /// <param name="host">Scene player being updated.</param>
        /// <param name="path">Receives the prefab path, or is empty for a scene-only player.</param>
        /// <param name="warning">Receives the reason Apply cannot use the prefab.</param>
        /// <returns>True when the player is scene-only or has a writable matching prefab.</returns>
        public static bool TryGetPath(PlayerHost host, out string path, out string warning)
        {
            // Require a scene instance when the player is open in Prefab Mode.
            path = string.Empty;
            warning = string.Empty;
            if (PrefabStageUtility.GetCurrentPrefabStage()?.scene == host.gameObject.scene)
            {
                warning = "Apply player changes from a scene instance, then reopen the player prefab to inspect them.";
                return false;
            }
            PlayerHost source = PrefabUtility.GetCorrespondingObjectFromSource(host);
            if (source == null)
            {
                if (PrefabUtility.IsPartOfPrefabInstance(host))
                    warning = "Apply the Player Host component to its player prefab before configuring the player.";
                return warning.Length == 0;
            }

            // Check write access, the stored master and whether the same prefab is open.
            path = AssetDatabase.GetAssetPath(source);
            if (!path.EndsWith(".prefab") || PrefabUtility.IsPartOfImmutablePrefab(source)
                || !AssetDatabase.IsOpenForEdit(source) || (File.GetAttributes(path) & FileAttributes.ReadOnly) != 0)
                warning = "The player prefab is not writable. Choose an editable player prefab before applying its configuration.";
            else if (source.MasterPreset != host.MasterPreset)
                warning = "The scene player's Master is an override. Use the master saved in its player prefab before applying player changes.";
            else if (PrefabStageUtility.GetCurrentPrefabStage()?.assetPath == path)
                warning = "Close the player Prefab Stage before applying player changes from its scene instance.";
            return warning.Length == 0;
        }

        #endregion

        #region Application



        /// <summary>Adds a new branch to the player prefab and keeps nested prefab links.</summary>
        /// <param name="child">New camera, anchor or visual child to save.</param>
        /// <param name="path">Player prefab destination, or empty for a scene-only player.</param>
        public static void ApplyChild(GameObject child, string path)
        {
            // Skip scene-only objects and children the prefab already contains.
            if (path.Length == 0 || PrefabUtility.GetCorrespondingObjectFromSourceAtPath(child, path) != null)
                return;
            // Find the highest new parent so the prefab gets the child's full branch.
            while (child.transform.parent != null
                && PrefabUtility.GetCorrespondingObjectFromSourceAtPath(child.transform.parent.gameObject, path) == null)
                child = child.transform.parent.gameObject;
            PrefabUtility.ApplyAddedGameObject(child, path, InteractionMode.UserAction);
        }









        #endregion

        #endregion
    }
}
