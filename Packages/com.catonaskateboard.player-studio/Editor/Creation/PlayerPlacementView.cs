using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Switches a scene to the new player's camera and listener after placement.</summary>
    internal static class PlayerPlacementView
    {
        #region Methods

        /// <summary>Disables other cameras and listeners in the placement Undo group.</summary>
        /// <param name="player">New player whose camera and listener stay enabled.</param>
        /// <param name="scene">Scene that receives the player.</param>
        internal static void Activate(GameObject player, Scene scene)
        {
            // Limit the scan to this scene and keep components under the player root.
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (Behaviour component in root.GetComponentsInChildren<Behaviour>(true))
                    if (component.enabled && (component is Camera || component is AudioListener)
                        && !component.transform.IsChildOf(player.transform))
                    {
                        Undo.RecordObject(component, "Use Player View");
                        component.enabled = false;
                        if (PrefabUtility.IsPartOfPrefabInstance(component))
                            PrefabUtility.RecordPrefabInstancePropertyModifications(component);
                    }
        }

        #endregion
    }
}
