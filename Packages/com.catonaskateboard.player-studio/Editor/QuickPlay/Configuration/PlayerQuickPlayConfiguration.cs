using System;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Copies the checked Player Studio drafts into presets for one Quick Play run.</summary>
    internal static class PlayerQuickPlayConfiguration
    {
        #region Methods

        #region Snapshot

        /// <summary>Checks and saves a test copy of the master and its selected modules.</summary>
        /// <param name="state">Player Studio session with the drafts to test.</param>
        /// <param name="folder">Temporary folder for this run.</param>
        /// <returns>The test master and its linked preset copies. Input action references are shared.</returns>
        internal static PlayerMasterPreset Create(PlayerStudioState state, string folder)
        {
            // Use the same slot, conflict and settings checks as Apply.
            if (state.Selection.Master == null)
                throw new InvalidOperationException("Choose a master configuration before Quick Play.");
            using PlayerPresetBatch batch = new PlayerPresetBatch();
            if (!batch.TryPrepare(state, out string warning) || !batch.TryValidate(state.Selection.Master, out warning))
                throw new InvalidOperationException(warning);
            if (state.PreviewHost != null && (!state.Transform.TryValidate(null, out warning, batch)
                || !state.Transform.TryValidateNumbers(out warning)))
                throw new InvalidOperationException(warning);
            PlayerMasterPreset candidate = UnityEngine.Object.Instantiate(state.Selection.Master);
            try
            {
                PlayerPresetDraftCopy.Apply(batch.Find(state.Selection.Master), candidate);
                PlayerMasterPreset master = PlayerConfigurationCopy.Copy(candidate, folder);
                using SerializedObject source = new SerializedObject(candidate);
                using SerializedObject copy = new SerializedObject(master);
                foreach (string slot in new[] { "bodyPreset", "inputPreset", "locomotionPreset", "cameraPreset", "toolsPreset" })
                {
                    // Copy edits only for presets still assigned in the test master.
                    ScriptableObject original = source.FindProperty(slot).objectReferenceValue as ScriptableObject;
                    ScriptableObject destination = copy.FindProperty(slot).objectReferenceValue as ScriptableObject;
                    if (original == null || destination == null)
                        continue;
                    PlayerPresetDraftCopy.Apply(batch.Find(original), destination);
                    AssetDatabase.SaveAssetIfDirty(destination);
                }
                AssetDatabase.SaveAssetIfDirty(master);
                return master;
            }
            finally
            {
                // Release the working master. The saved copy stays until the test ends.
                UnityEngine.Object.DestroyImmediate(candidate);
            }
        }

        #endregion

        #endregion
    }
}
