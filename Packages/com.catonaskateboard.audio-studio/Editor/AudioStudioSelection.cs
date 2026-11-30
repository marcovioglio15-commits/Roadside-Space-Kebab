using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.AudioStudio.Editor
{
    /// <summary>Remembers the workspace source while the shared studio session retains pending edits.</summary>
    internal static class AudioStudioSelection
    {
        #region Properties
        private static string Key => "AudioStudio.LastPreset." + Hash128.Compute(Application.dataPath);
        #endregion

        #region Methods
        #region Persistence
        /// <summary>Finds the last source even after its asset path changes.</summary>
        /// <returns>The saved preset, or null when it no longer exists.</returns>
        public static AudioPreset Load()
        {
            // Asset identities survive moves without selecting an unrelated preset.
            return GlobalObjectId.TryParse(EditorPrefs.GetString(Key), out GlobalObjectId identity)
                ? GlobalObjectId.GlobalObjectIdentifierToObjectSlow(identity) as AudioPreset : null;
        }

        /// <summary>Saves source selection without applying the workspace draft.</summary>
        /// <param name="preset">Currently selected source asset.</param>
        public static void Save(AudioPreset preset)
        {
            // Closing an empty window preserves the most recent valid source.
            if (preset != null && AssetDatabase.Contains(preset))
                EditorPrefs.SetString(Key, GlobalObjectId.GetGlobalObjectIdSlow(preset).ToString());
        }
        #endregion
        #endregion
    }
}
