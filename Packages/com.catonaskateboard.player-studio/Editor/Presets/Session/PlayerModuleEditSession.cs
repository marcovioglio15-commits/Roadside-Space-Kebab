using CatOnASkateboard.StudioColors.Editor;
using System;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Keeps Input, Camera or Tools edits in JSON and exposes a copy for the tab controls.</summary>
    [Serializable]
    internal sealed class PlayerModuleEditSession
    {
        #region Serialized Fields

        [Header("Source and Draft")]
        [Tooltip("Saved module preset to update on Apply.")]
        [SerializeField]
        private ScriptableObject source;

        [Tooltip("Preset values last loaded. Apply compares them with the current source.")]
        [SerializeField]
        private string baseline = string.Empty;

        [Tooltip("Pending module values kept across script reloads.")]
        [SerializeField]
        private string draft = string.Empty;

        #endregion

        #region Editor Cache

        [NonSerialized]
        private ScriptableObject working;

        [NonSerialized]
        private SerializedObject editor;

        [NonSerialized]
        private string cached;

        [NonSerialized]
        private UnityEngine.Object draftOwner;

        #endregion

        #region Properties

        /// <summary>Preset that opened this draft.</summary>
        public ScriptableObject Source => source;
        /// <summary>Whether the draft differs from the values last loaded.</summary>
        public bool HasChanges => draft != baseline;

        #endregion

        #region Methods

        #region Draft

        /// <summary>Loads the current slot while the draft is clean.</summary>
        /// <param name="asset">Input, Camera or Tools preset assigned to the master.</param>
        public void Refresh(ScriptableObject asset)
        {
            // Keep pending edits with their original preset.
            if (HasChanges)
                return;
            source = asset;
            Discard();
        }

        /// <summary>Replaces the pending values with the current preset values.</summary>
        public void Discard()
        {
            baseline = source != null ? JsonUtility.ToJson(source) : string.Empty;
            draft = baseline;
        }

        /// <summary>Gets the editable preset copy and loads the latest draft values into it.</summary>
        /// <param name="owner">Window to record for Undo when a field menu changes the draft.</param>
        /// <returns>The serialized view of the copy, or null when the slot is empty.</returns>
        public SerializedObject GetEditor(UnityEngine.Object owner = null)
        {
            // Reuse the same copy while drawing this preset type.
            if (owner != null)
                draftOwner = owner;
            if (source == null)
                return null;
            if (working == null || working.GetType() != source.GetType())
            {
                Dispose();
                working = UnityEngine.Object.Instantiate(source);
                working.hideFlags = HideFlags.HideInHierarchy | HideFlags.DontSave;
                editor = new SerializedObject(working);
                StudioFieldMenu.BeforeChange += BeforePaste;
                StudioFieldMenu.Changed += AfterPaste;
            }
            // Reapply the stored values after a draft edit, reload or discard.
            if (cached != draft)
            {
                JsonUtility.FromJsonOverwrite(draft, working);
                cached = draft;
            }
            editor.Update();
            return editor;
        }

        /// <summary>Stores edits from the temporary preset after the window records Undo.</summary>
        public void Capture()
        {
            editor.ApplyModifiedPropertiesWithoutUndo();
            draft = cached = JsonUtility.ToJson(working);
        }

        /// <summary>Unhooks field menu events and releases the temporary preset.</summary>
        public void Dispose()
        {
            // Keep the stored JSON so the next editor copy can resume the draft.
            StudioFieldMenu.BeforeChange -= BeforePaste;
            StudioFieldMenu.Changed -= AfterPaste;
            editor?.Dispose();
            editor = null;
            if (working != null)
                UnityEngine.Object.DestroyImmediate(working);
            working = null;
            cached = null;
        }

        /// <summary>Records this window for Undo before its field menu pastes a value.</summary>
        /// <param name="edited">Preset copy targeted by Paste.</param>
        private void BeforePaste(UnityEngine.Object edited)
        {
            // Ignore Paste events for other windows and copies.
            if (edited == working && draftOwner != null)
                Undo.RecordObject(draftOwner, "Paste Player Module Field");
        }

        /// <summary>Stores a paste from the field menu in this draft.</summary>
        /// <param name="edited">Preset copy changed by Paste.</param>
        private void AfterPaste(UnityEngine.Object edited)
        {
            // Save the pasted value before the next repaint reads the draft.
            if (edited != working)
                return;
            editor.Update();
            Capture();
            if (draftOwner != null)
                EditorUtility.SetDirty(draftOwner);
        }

        #endregion

        #region Confirmation

        /// <summary>Checks current draft values on the temporary preset.</summary>
        /// <param name="warning">Receives the first setting or action to fix.</param>
        /// <param name="toolSwitching">Whether Input needs actions for switching tools.</param>
        /// <returns>True when the module settings pass their checks.</returns>
        public bool TryValidate(out string warning, bool toolSwitching = true)
        {
            GetEditor();
            return PlayerModuleValidation.TryValidate(working, out warning, toolSwitching);
        }

        /// <summary>Checks the source and stages the draft for the shared Apply operation.</summary>
        /// <param name="assigned">Preset currently assigned to the master slot.</param>
        /// <param name="changes">Receives pending properties for the caller to apply and dispose, if any.</param>
        /// <param name="warning">Receives the reason Apply must stop.</param>
        /// <param name="toolSwitching">Whether the resulting setup uses tool switching actions.</param>
        /// <returns>True when the source and draft pass the checks, including when there are no edits.</returns>
        public bool TryPrepare(ScriptableObject assigned, out SerializedObject changes, out string warning, bool toolSwitching = true)
        {
            // Compare the slot and values with the source that opened the draft.
            changes = null;
            warning = string.Empty;
            if (!HasChanges)
                return true;
            if (source == null || assigned != source || !EditorUtility.IsPersistent(source)
                || JsonUtility.ToJson(source) != baseline)
            {
                warning = "The module source changed outside this session. Discard to reload its current values.";
                return false;
            }
            if (!TryValidate(out warning, toolSwitching))
                return false;
            // Stage visible fields and keep the original script link.
            changes = new SerializedObject(source);
            using SerializedProperty property = editor.GetIterator();
            if (property.NextVisible(true))
                do
                    if (property.name != "m_Script")
                        changes.CopyFromSerializedProperty(property);
                while (property.NextVisible(false));
            return true;
        }

        #endregion

        #endregion
    }
}
