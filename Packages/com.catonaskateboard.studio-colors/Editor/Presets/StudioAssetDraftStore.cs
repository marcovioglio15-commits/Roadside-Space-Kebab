using System;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.StudioColors.Editor
{
    /// <summary>Saves changes waiting for Apply to recovery files under UserSettings.</summary>
    internal static class StudioAssetDraftStore
    {
        #region Storage

        private const string directory = "UserSettings/StudioAssetDrafts";

        /// <summary>Stores the values needed to reopen a draft and check for source changes.</summary>
        [Serializable]
        internal sealed class Snapshot
        {
            [Tooltip("File format version used when opening this recovery record.")]
            public int Version = 1;
            [Tooltip("Source content captured before editing.")]
            public string Source;
            [Tooltip("Initial values of the working copy. Recovery compares edits with these values.")]
            public string Baseline;
            [Tooltip("Edits waiting for Apply, with references to saved assets.")]
            public string Proposal;
        }

        #endregion
        #region Methods
        #region Identity

        /// <summary>Builds a recovery key from the asset ID and local ID so moves keep the same draft.</summary>
        /// <param name="source">Persistent asset opened by a tool.</param>
        /// <returns>Safe per-asset recovery key, or an empty key for an unsaved object.</returns>
        internal static string Key(ScriptableObject source)
        {
            return source != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(source, out string guid, out long local)
                ? guid + "_" + local.ToString(CultureInfo.InvariantCulture) : string.Empty;
        }

        /// <summary>Rejects invalid keys before constructing a recovery path.</summary>
        /// <param name="key">GUID and local file identifier created by this store.</param>
        /// <returns>Project-local recovery path.</returns>
        private static string PathFor(string key)
        {
            if (string.IsNullOrEmpty(key) || key.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || key.Contains(".."))
                throw new IOException("The asset has no valid recovery identity.");
            return Path.Combine(directory, key + ".json");
        }

        #endregion
        #region Persistence

        /// <summary>Loads the draft and checks that all recovery values are present.</summary>
        /// <param name="key">Asset's recovery key.</param>
        /// <returns>Saved draft, or null if there is no recovery file.</returns>
        internal static Snapshot Load(string key)
        {
            string path = PathFor(key);
            if (!File.Exists(path))
                return null;
            Snapshot snapshot = JsonUtility.FromJson<Snapshot>(File.ReadAllText(path));
            if (snapshot == null || snapshot.Version != 1 || string.IsNullOrEmpty(snapshot.Source)
                || string.IsNullOrEmpty(snapshot.Baseline) || string.IsNullOrEmpty(snapshot.Proposal))
                throw new IOException("The available asset proposal is invalid or uses an unsupported version.");
            return snapshot;
        }

        /// <summary>Writes the new snapshot to a temporary file before putting it in place.</summary>
        /// <param name="key">Asset's recovery key.</param>
        /// <param name="snapshot">Draft and the original values it was based on.</param>
        internal static void Save(string key, Snapshot snapshot)
        {
            // Keep the old recovery file until the new copy is ready.
            string path = PathFor(key);
            Directory.CreateDirectory(directory);
            string temporary = path + ".tmp";
            File.WriteAllText(temporary, JsonUtility.ToJson(snapshot));
            if (File.Exists(path))
                File.Replace(temporary, path, null);
            else
                File.Move(temporary, path);
        }

        /// <summary>Deletes the draft recovery file after Apply or Discard.</summary>
        /// <param name="key">Asset's recovery key.</param>
        internal static void Delete(string key)
        {
            if (!string.IsNullOrEmpty(key))
                File.Delete(PathFor(key));
        }

        #endregion
        #endregion
    }
}
