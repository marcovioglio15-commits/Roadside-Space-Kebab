using System.IO;
using UnityEditor;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Provides the editable obstacle course used by Player Studio Quick Play.</summary>
    internal static class PlayerTestScene
    {
        #region Paths

        internal const string Folder = PlayerDefaultAssets.ContentRoot + "/Testing";
        internal const string Path = Folder + "/Player Test.unity";
        private const string template = "Packages/com.catonaskateboard.player-studio/Runtime/Defaults/Testing/Player Test.unity";

        #endregion

        #region Methods

        /// <summary>Installs the bundled test scene if the content package has no copy yet.</summary>
        /// <returns>The editable scene with its spawn marker, ramps, stairs and obstacles.</returns>
        internal static SceneAsset Ensure()
        {
            // Keep the existing scene so edits to the course are available on the next run.
            SceneAsset existing = AssetDatabase.LoadAssetAtPath<SceneAsset>(Path);
            if (existing != null)
                return existing;
            if (File.Exists(Path))
                throw new IOException("Cannot load the existing Player Test scene.");
            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder(PlayerDefaultAssets.ContentRoot, "Testing");
            if (!AssetDatabase.CopyAsset(template, Path))
                throw new IOException("Unity could not install the bundled Player Test scene.");
            return AssetDatabase.LoadAssetAtPath<SceneAsset>(Path);
        }

        #endregion
    }
}
