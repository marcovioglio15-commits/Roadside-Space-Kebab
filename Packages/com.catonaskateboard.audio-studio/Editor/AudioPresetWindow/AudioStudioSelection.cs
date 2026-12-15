using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.AudioStudio.Editor
{
    /// <summary>Remembers which Audio Preset this Unity project last had open.</summary>
    internal static class AudioStudioSelection
    {
        #region Properties
        private static string Key => "AudioStudio.LastPreset." + Hash128.Compute(Application.dataPath);
        #endregion

        #region Methods
        #region Persistence
        /// <summary>Finds the last selected preset by asset ID so it still works after a move.</summary>
        /// <returns>The saved preset, or null when it no longer exists.</returns>
        public static AudioPreset Load()
        {
            return GlobalObjectId.TryParse(EditorPrefs.GetString(Key), out GlobalObjectId identity)
                ? GlobalObjectId.GlobalObjectIdentifierToObjectSlow(identity) as AudioPreset : null;
        }

        /// <summary>Saves the selected preset's asset ID in the editor preferences.</summary>
        /// <param name="preset">Currently selected source asset.</param>
        public static void Save(AudioPreset preset)
        {
            // Keep the last valid preset if the window closes with no selection.
            if (preset != null && AssetDatabase.Contains(preset))
                EditorPrefs.SetString(Key, GlobalObjectId.GetGlobalObjectIdSlow(preset).ToString());
        }
        #endregion
        #endregion
    }
}
