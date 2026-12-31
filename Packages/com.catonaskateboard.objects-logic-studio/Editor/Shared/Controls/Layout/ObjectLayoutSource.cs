using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Links a layout window to its original card or preset draft.</summary>
    [Serializable]
    internal sealed class ObjectLayoutSource
    {
        #region Fields

        [Header("Source")]
        [Tooltip("Object shown in the layout preview.")]
        public ObjectWorkspaceTarget Target = new ObjectWorkspaceTarget();
        [Tooltip("Draft that receives the saved layout.")]
        [SerializeField]
        private ObjectWorkspace document;
        [Tooltip("Saved ID of the card that opened the layout.")]
        [SerializeField]
        private string key;
        [Tooltip("Sample kept alive if the preset window closes during layout edits.")]
        [SerializeReference]
        private ObjectLayoutPresetOwner presetOwner;

        #endregion

        #region Methods

        #region Binding

        /// <summary>Saves the draft and card ID when they open this preview.</summary>
        /// <param name="workspace">Main workspace or detached group document.</param>
        internal void Capture(ObjectWorkspace workspace)
        {
            ReleasePreset();
            document = workspace;
            key = workspace.DraftKey;
            Target = ObjectWorkspace.Copy(workspace.Target);
        }

        /// <summary>Checks if an edit affects the prefab or card open in this preview.</summary>
        /// <param name="prefabGuid">Prefab involved in the operation.</param>
        /// <param name="componentId">Card file ID, or zero to check the whole prefab.</param>
        /// <returns>True if the operation affects the saved source.</returns>
        internal bool Uses(string prefabGuid, long componentId)
        {
            return Target.PrefabGuid == prefabGuid && (componentId == 0
                || key != null && key.EndsWith(":" + componentId, StringComparison.Ordinal));
        }

        /// <summary>Runs a read or edit on the saved card while keeping the current workspace selection.</summary>
        /// <param name="operation">Action to run on the source draft.</param>
        /// <param name="warning">Missing source or conflict, or an empty string on success.</param>
        /// <returns>True if the action ran on the original draft.</returns>
        internal bool Edit(Action<ObjectWorkspace> operation, out string warning)
        {
            warning = "Reopen the preview from its settings group.";
            // A prefab draft may still be open in the main tool after its settings window closes.
            ObjectWorkspace workspace = document != null ? document
                : !string.IsNullOrEmpty(Target.PrefabGuid) ? ObjectWorkspace.instance : null;
            if (workspace == null)
                return false;
            try
            {
                if (!ObjectWorkspaceDrafts.Edit(workspace, key, () =>
                {
                    if (ObjectWorkspaceDrafts.Selected(workspace) == null)
                        throw new InvalidOperationException("This interaction is no longer available.");
                    operation(workspace);
                }))
                    return false;
                warning = string.Empty;
                return true;
            }
            catch (Exception exception)
            {
                warning = exception.Message;
                return false;
            }
        }

        /// <summary>Saves the edited layout fields and refreshes the source draft and preview.</summary>
        /// <param name="edit">Action that validates and writes the new points to a copy.</param>
        /// <param name="paths">Fields that belong to this layout.</param>
        /// <param name="reload">Action that reads the saved layout back into the preview.</param>
        /// <param name="warning">Conflict or invalid setting, or an empty string on success.</param>
        /// <param name="fillThreshold">Item count for Actual Item Fill, if used by this layout.</param>
        /// <returns>True if the source accepted the layout fields.</returns>
        internal bool Apply(Action<ObjectWorkspace> edit, string[] paths, Action<ObjectWorkspace> reload, out string warning, int fillThreshold = -1)
        {
            bool applied = Edit(workspace =>
            {
                ObjectWorkspace proposal = ScriptableObject.CreateInstance<ObjectWorkspace>();
                try
                {
                    // Apply the preview to a copy before touching the prefab or preset.
                    ObjectWorkspaceDraft.Capture(workspace).Restore(proposal);
                    edit(proposal);
                    if (workspace.Target.IsPreview)
                    {
                        if (presetOwner == null)
                            ObjectGroupWindow.SavePresetLayout(workspace, proposal, paths, fillThreshold);
                        else
                            presetOwner.Apply(workspace, proposal, paths, fillThreshold);
                    }
                    else
                    {
                        ObjectWorkspace mainWorkspace = ObjectWorkspace.instance;
                        if (!ObjectWorkspaceDrafts.Edit(mainWorkspace, key, () =>
                        {
                            if (!ObjectSectionChanges.Apply(proposal, mainWorkspace, paths, out string detail, fillThreshold))
                                throw new InvalidOperationException(detail);
                            if (workspace != mainWorkspace)
                            {
                                // Refresh the settings window with the newly saved layout fields.
                                ObjectSectionChanges.CopyFields(proposal, workspace, paths, fillThreshold);
                                ObjectGroupWindow.LayoutSaved(workspace, mainWorkspace);
                            }
                        }))
                            throw new InvalidOperationException("The original interaction is no longer available.");
                    }
                    reload(workspace);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(proposal);
                }
            }, out warning);
            if (applied)
                Notify();
            return applied;
        }

        /// <summary>Hands the preset sample to an open layout with pending edits.</summary>
        /// <param name="workspace">Document whose window is closing.</param>
        /// <param name="preview">Preview sample owned by the settings window.</param>
        /// <param name="preset">Preset edited by the document.</param>
        /// <param name="group">Settings group represented by the preset.</param>
        /// <param name="stamp">Saved preset version used to detect outside edits.</param>
        /// <param name="canSave">True if the preset's local links are ready to save.</param>
        /// <returns>True if the layout took ownership of the sample and draft.</returns>
        internal static bool KeepPreset(ObjectWorkspace workspace, GameObject preview, ObjectGroupPreset preset, ObjectGroupInfo group, string stamp, bool canSave)
        {
            if (workspace == null || preview == null)
                return false;
            ObjectLayoutSource layout = PendingPreset(workspace);
            if (layout == null)
                return false;
            layout.presetOwner = new ObjectLayoutPresetOwner { Preview = preview, Preset = preset, Group = group, Stamp = stamp, CanSave = canSave };
            return true;
        }

        /// <summary>Finds the layout window with unsaved edits for this preset draft.</summary>
        /// <param name="workspace">Preset draft that owns the preview sample.</param>
        /// <returns>The pending layout source, or null.</returns>
        internal static ObjectLayoutSource PendingPreset(ObjectWorkspace workspace)
        {
            foreach (AssemblyPreviewWindow window in Resources.FindObjectsOfTypeAll<AssemblyPreviewWindow>())
                if (window.hasUnsavedChanges && window.Source.document == workspace)
                    return window.Source;
            foreach (AssemblyFinishedLayoutWindow window in Resources.FindObjectsOfTypeAll<AssemblyFinishedLayoutWindow>())
                if (window.hasUnsavedChanges && window.Source.document == workspace)
                    return window.Source;
            foreach (OutletLayoutWindow window in Resources.FindObjectsOfTypeAll<OutletLayoutWindow>())
                if (window.hasUnsavedChanges && window.Source.document == workspace)
                    return window.Source;
            return null;
        }

        /// <summary>Releases the retained preset sample and draft when the layout closes or switches source.</summary>
        internal void ReleasePreset()
        {
            if (presetOwner == null)
                return;
            if (document != null)
                Object.DestroyImmediate(document);
            ObjectPreviewIdentity.Unregister(presetOwner.Preview);
            if (presetOwner.Preview != null)
                Object.DestroyImmediate(presetOwner.Preview);
            presetOwner = null;
        }

        /// <summary>Refreshes the source settings window after a layout Apply.</summary>
        internal void Notify()
        {
            ObjectGroupWindow.RefreshDocument(document);
        }

        #endregion

        #endregion
    }
}
