using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatOnASkateboard.MenuStudio
{
    /// <summary>Loads the pause menu alongside gameplay from its saved scene.</summary>
    public sealed class MenuSceneOverlay : MonoBehaviour
    {
        #region Fields

        [Header("Pause Scene")]
        [Tooltip("Preset that selects the pause scene for this gameplay scene.")]
        public MenuPreset Preset;
        private static readonly HashSet<string> pending = new HashSet<string>();

        #endregion

        #region Methods
        #region Loading

        /// <summary>Clears unfinished requests when entering Play without domain reload.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession()
        {
            pending.Clear();
        }

        /// <summary>Requests the configured pause scene after gameplay activates.</summary>
        private void Start()
        {
            if (Preset != null)
                Ensure(Preset.PauseScene);
        }

        /// <summary>Loads the pause scene if it is configured and has no load in progress.</summary>
        /// <param name="path">Build-registered pause scene path.</param>
        public static void Ensure(string path)
        {
            // Day Flow and the scene loader can ask for the same pause scene.
            if (string.IsNullOrWhiteSpace(path) || SceneManager.GetSceneByPath(path).isLoaded || pending.Contains(path))
                return;
            if (!Application.CanStreamedLevelBeLoaded(path))
            {
                Debug.LogWarning("Pause scene is missing from Build Settings: " + path);
                return;
            }
            pending.Add(path);
            SceneManager.LoadSceneAsync(path, LoadSceneMode.Additive).completed += operation => pending.Remove(path);
        }

        #endregion
        #endregion
    }
}
