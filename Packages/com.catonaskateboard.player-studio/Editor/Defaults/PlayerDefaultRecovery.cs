using System;
using System.IO;
using UnityEditor;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Backs up default assets and their metadata so deleted defaults keep their original Unity references.</summary>
    internal static class PlayerDefaultRecovery
    {
        #region Paths

        private const string backupRoot = PlayerDefaultAssets.ContentRoot + "/Recovery~";

        #endregion

        #region Methods

        /// <summary>Restores missing defaults and copies their metadata when it is also missing.</summary>
        internal static void RestoreMissing()
        {
            // Unity skips Recovery~ during import, so the backup metadata can keep the original GUIDs.
            if (!Directory.Exists(backupRoot))
                return;
            bool restored = false;
            foreach (string source in Directory.GetFiles(backupRoot, "*", SearchOption.AllDirectories))
            {
                // Restore assets here. Their matching metadata is copied with the asset.
                if (source.EndsWith(".inputactions", StringComparison.OrdinalIgnoreCase))
                    continue;
                string relative = Path.GetRelativePath(backupRoot, source);
                string destination = Path.Combine(PlayerDefaultAssets.DefaultsRoot, relative);
                if (File.Exists(destination))
                    continue;
                if (destination.EndsWith(".meta", StringComparison.OrdinalIgnoreCase))
                    continue;
                Directory.CreateDirectory(Path.GetDirectoryName(destination));
                // Stop if metadata at the destination belongs to a different file.
                if (File.Exists(destination + ".meta") && File.Exists(source + ".meta")
                    && File.ReadAllText(destination + ".meta") != File.ReadAllText(source + ".meta"))
                    throw new IOException("A missing default has different metadata: " + destination);
                File.Copy(source, destination);
                if (!File.Exists(destination + ".meta") && File.Exists(source + ".meta"))
                    File.Copy(source + ".meta", destination + ".meta");
                restored = true;
            }
            if (restored)
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }

        /// <summary>Copies default assets and metadata to Recovery~ the first time each file is seen.</summary>
        internal static void CaptureMissing()
        {
            // Keep the first saved copy and skip input action assets and their metadata.
            foreach (string source in Directory.GetFiles(PlayerDefaultAssets.DefaultsRoot, "*", SearchOption.AllDirectories))
            {
                if (source.EndsWith(".inputactions", StringComparison.OrdinalIgnoreCase)
                    || source.EndsWith(".inputactions.meta", StringComparison.OrdinalIgnoreCase))
                    continue;
                string destination = Path.Combine(backupRoot, Path.GetRelativePath(PlayerDefaultAssets.DefaultsRoot, source));
                if (File.Exists(destination))
                    continue;
                Directory.CreateDirectory(Path.GetDirectoryName(destination));
                File.Copy(source, destination);
            }
        }

        #endregion
    }
}
