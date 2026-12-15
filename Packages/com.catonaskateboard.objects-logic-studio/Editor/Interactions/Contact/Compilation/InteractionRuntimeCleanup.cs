using UnityEditor;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Restores contact-driven interaction changes when Unity leaves Play Mode.</summary>
    [InitializeOnLoad]
    internal static class InteractionRuntimeCleanup
    {
        #region Methods

        #region Session

        /// <summary>Listens for Play Mode transitions after the Editor assembly loads.</summary>
        static InteractionRuntimeCleanup()
        {
            EditorApplication.playModeStateChanged += Changed;
        }

        /// <summary>Restores the saved setup before returning to Edit Mode, even when scene reload is off.</summary>
        /// <param name="state">Play Mode transition reported by Unity.</param>
        private static void Changed(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingPlayMode)
                InteractionRuntimeState.RestoreSession();
        }

        #endregion

        #endregion
    }
}
