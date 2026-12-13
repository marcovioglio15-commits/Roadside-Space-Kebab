using System;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.StudioColors.Editor
{
    /// <summary>Keeps the selected asset, its working copy and the recovery data used by Studio windows.</summary>
    [Serializable]
    public sealed class StudioAssetSession
    {
        #region Fields

        [Header("Asset Session")]
        [Tooltip("Saved asset that receives changes when you click Apply.")]
        [SerializeField]
        private ScriptableObject source;
        [Tooltip("Working copy edited by the window. Pending changes can be recovered after it closes.")]
        [SerializeField]
        private ScriptableObject draft;
        [Tooltip("Key used to find the recovery file for this asset or subasset.")]
        [SerializeField]
        private string key = string.Empty;
        [Tooltip("Saved source values used to detect changes made outside this window.")]
        [SerializeField]
        private string baseline = string.Empty;
        [Tooltip("Initial working copy values used to detect pending edits.")]
        [SerializeField]
        private string draftBaseline = string.Empty;
        private string available = string.Empty;
        [Tooltip("Last error restoring or saving the recovery file.")]
        [SerializeField]
        private string recoveryWarning = string.Empty;
        [Tooltip("Keeps an unreadable recovery file until you choose Discard.")]
        [SerializeField]
        private bool recoveryBlocked;
        private const HideFlags draftFlags = HideFlags.HideInHierarchy | HideFlags.DontSave;

        #endregion
        #region Properties

        /// <summary>Persistent asset currently selected by this session.</summary>
        public ScriptableObject Source => source;
        /// <summary>Working copy shown by the window's controls.</summary>
        public ScriptableObject Draft => draft;
        /// <summary>Whether the draft differs from its starting values.</summary>
        public bool HasChanges => draft != null && EditorJsonUtility.ToJson(draft) != draftBaseline;
        /// <summary>Whether the source changed after the draft was opened.</summary>
        public bool SourceChanged => source != null && EditorJsonUtility.ToJson(source) != baseline;
        /// <summary>Last recovery error shown by the window.</summary>
        public string RecoveryWarning => recoveryWarning;

        #endregion
        #region Methods
        #region Selection & Recovery

        /// <summary>Reopens the draft after an editor reload if Unity did not keep its working copy.</summary>
        public void Restore()
        {
            if (draft != null)
            {
                draft.hideFlags = draftFlags;
                return;
            }
            if (source != null)
                Open(source);
        }

        /// <summary>Selects an asset and loads its draft after any edits to the current asset are resolved.</summary>
        /// <param name="asset">Persistent asset selected by the window.</param>
        /// <param name="warning">Message about pending edits or a recovery failure.</param>
        /// <returns>True if the requested asset was selected.</returns>
        public bool Select(ScriptableObject asset, out string warning)
        {
            warning = string.Empty;
            if (source != asset && HasChanges)
            {
                warning = "Apply or Discard before changing assets.";
                return false;
            }
            if (source != asset || draft == null)
                Open(asset);
            else if (!HasChanges && SourceChanged)
                Reload();
            warning = recoveryWarning;
            return true;
        }

        /// <summary>Opens a working copy and restores any pending edits saved for this asset.</summary>
        /// <param name="asset">New persistent source, or null to clear a clean selection.</param>
        private void Open(ScriptableObject asset)
        {
            Release();
            source = asset;
            key = StudioAssetDraftStore.Key(asset);
            recoveryWarning = string.Empty;
            recoveryBlocked = false;
            Reload();
            if (source == null || string.IsNullOrEmpty(key))
                return;
            try
            {
                StudioAssetDraftStore.Snapshot saved = StudioAssetDraftStore.Load(key);
                if (saved == null)
                    return;
                EditorJsonUtility.FromJsonOverwrite(saved.Proposal, draft);
                draft.hideFlags = draftFlags;
                // Clear an old recovery file if Apply already saved those values.
                if (JsonUtility.ToJson(draft) == JsonUtility.ToJson(source))
                {
                    Reload();
                    ClearRecovery();
                    return;
                }
                baseline = saved.Source;
                draftBaseline = saved.Baseline;
                available = saved.Proposal;
            }
            catch (Exception exception)
            {
                recoveryBlocked = true;
                recoveryWarning = "Asset draft recovery failed: " + exception.Message;
            }
        }

        /// <summary>Reloads a changed source when the draft is clean and recovery has no error.</summary>
        /// <returns>True when the latest applied values were read.</returns>
        public bool Refresh()
        {
            if (HasChanges || !SourceChanged || recoveryWarning.Length > 0)
                return false;
            Reload();
            return true;
        }

        /// <summary>Copies the source values into the draft and refreshes the comparison snapshots.</summary>
        private void Reload()
        {
            // Reuse the draft object so open foldouts and cached editors keep their target.
            if (source != null)
            {
                if (draft == null)
                    draft = UnityEngine.Object.Instantiate(source);
                else
                    EditorUtility.CopySerialized(source, draft);
                draft.name = source.name;
                draft.hideFlags = draftFlags;
            }
            baseline = source != null ? EditorJsonUtility.ToJson(source) : string.Empty;
            draftBaseline = draft != null ? EditorJsonUtility.ToJson(draft) : string.Empty;
            available = string.Empty;
        }

        #endregion
        #region Transactions

        /// <summary>Saves pending edits to the recovery file so the window can reopen them later.</summary>
        /// <returns>True if recovery is usable or there is nothing new to save.</returns>
        public bool Retain()
        {
            if (draft == null || EditorApplication.isPlayingOrWillChangePlaymode || recoveryBlocked)
                return !recoveryBlocked;
            string proposal = EditorJsonUtility.ToJson(draft);
            if (proposal == available || proposal == draftBaseline && available.Length == 0)
                return true;
            try
            {
                if (proposal == draftBaseline)
                    StudioAssetDraftStore.Delete(key);
                else
                    StudioAssetDraftStore.Save(key, new StudioAssetDraftStore.Snapshot
                    {
                        Source = baseline, Baseline = draftBaseline, Proposal = proposal
                    });
                available = proposal;
                recoveryWarning = string.Empty;
                return true;
            }
            catch (Exception exception)
            {
                recoveryWarning = "The pending asset edit could not be available: " + exception.Message;
                return false;
            }
        }

        /// <summary>Checks that Apply can write the same source the draft was based on.</summary>
        /// <param name="warning">Receives the reason Apply cannot proceed.</param>
        /// <returns>True when a validated proposal can be committed.</returns>
        public bool CanSave(out string warning)
        {
            warning = recoveryWarning;
            if (recoveryBlocked)
                return false;
            if (draft == null || !StudioAssetWrites.CanWrite(source, out warning))
                return false;
            warning = "The saved source changed outside this window. Discard to reload it; the pending proposal remains available.";
            if (SourceChanged)
                return false;
            warning = string.Empty;
            return true;
        }

        /// <summary>Applies the draft to the source file and keeps the recovery data if writing fails.</summary>
        /// <param name="label">Undo operation shown for this explicit Apply.</param>
        /// <param name="warning">Receives an outside-edit or save failure.</param>
        /// <returns>True only after the source is saved successfully.</returns>
        public bool Save(string label, out string warning)
        {
            Retain();
            if (!CanSave(out warning))
                return false;
            try
            {
                StudioAssetWrites.Save(source, label, () => EditorUtility.CopySerialized(draft, source));
            }
            catch (Exception exception)
            {
                warning = "Apply failed; the proposal remains available: " + exception.Message;
                return false;
            }
            // Clean up recovery after the asset has been saved successfully.
            Reload();
            ClearRecovery();
            return true;
        }

        /// <summary>Removes the old recovery file and reports any cleanup error separately.</summary>
        private void ClearRecovery()
        {
            try
            {
                StudioAssetDraftStore.Delete(key);
                recoveryWarning = string.Empty;
            }
            catch (Exception exception)
            {
                recoveryWarning = "The asset is saved, but recovery cleanup failed: " + exception.Message;
            }
        }

        /// <summary>Deletes pending edits from recovery and reloads the current source.</summary>
        public void Discard()
        {
            StudioAssetDraftStore.Delete(key);
            recoveryWarning = string.Empty;
            recoveryBlocked = false;
            Reload();
        }

        /// <summary>Destroys the temporary working copy when the window releases it.</summary>
        public void Release()
        {
            if (draft != null && !EditorUtility.IsPersistent(draft))
                UnityEngine.Object.DestroyImmediate(draft);
            draft = null;
        }

        #endregion
        #endregion
    }
}
