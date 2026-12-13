using System;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Draws the selected object's master preset and its save, import and export commands.</summary>
    internal sealed class ObjectMasterView
    {
        #region State

        private bool includeChildren = true;
        private string warning = string.Empty;

        #endregion

        #region Methods

        #region Drawing

        /// <summary>Shows the selected master, capture scope and actions for this prefab object.</summary>
        /// <param name="state">Workspace that remembers the master selection.</param>
        /// <param name="target">Root of the object being captured or imported into.</param>
        internal void Draw(ObjectWorkspace state, GameObject target)
        {
            if (!ObjectWorkspaceGUI.Foldout(state, "Object.Master", "Object master", "Capture, import or export the whole object."))
                return;
            using StudioIndentScope indent = new StudioIndentScope();
            EditorGUI.BeginChangeCheck();
            state.Master = (ObjectMasterPreset)StudioFieldGUI.ObjectField(new GUIContent("Master preset", "Choose a complete object configuration."), state.Master, typeof(ObjectMasterPreset), false);
            if (EditorGUI.EndChangeCheck())
                state.Persist();
            includeChildren = StudioFieldGUI.Toggle(new GUIContent("Include children", "Capture the interactions on child objects too."), includeChildren);
            using EditorGUILayout.HorizontalScope row = new EditorGUILayout.HorizontalScope();
            if (StudioButton.Draw(new GUIContent("Save object as master", "Save this object's configuration and its group presets."), EditorStyles.miniButton))
                Save(state, target);
            using (new EditorGUI.DisabledScope(state.Master == null))
            {
                if (StudioButton.Draw(new GUIContent("Import", "Preview this master's changes before applying."), EditorStyles.miniButton))
                    ObjectMasterImportWindow.Open(state.Master, target);
                if (StudioButton.Draw(new GUIContent("Export", "Choose what to include in a portable package."), EditorStyles.miniButton))
                    ObjectMasterExportWindow.Open(state.Master);
            }
            if (state.Master != null)
                EditorGUILayout.LabelField((state.Master.Interactions?.Length ?? 0) + " interaction presets · "
                    + (state.Master.Shared?.Length ?? 0) + " shared presets", EditorStyles.miniLabel);
            if (!string.IsNullOrEmpty(warning))
                EditorGUILayout.LabelField(warning, EditorStyles.wordWrappedMiniLabel);
        }

        /// <summary>Captures the saved prefab settings after its pending drafts have been applied.</summary>
        /// <param name="state">Workspace retaining current drafts.</param>
        /// <param name="target">Applied object to capture.</param>
        private void Save(ObjectWorkspace state, GameObject target)
        {
            ObjectWorkspaceTarget route = new ObjectWorkspaceTarget();
            route.Capture(target, 0);
            // A master reads the saved prefab, so finish any pending edits first.
            if (ObjectPendingChanges.HasForPrefab(state, route.PrefabGuid))
            {
                warning = "Apply the object before saving a master preset.";
                return;
            }
            string path = EditorUtility.SaveFilePanelInProject("Save object master", target.name + " Master", "asset", "Choose where to save the complete configuration.");
            if (string.IsNullOrEmpty(path))
                return;
            try
            {
                state.Master = ObjectMasterCapture.Create(target, path, includeChildren);
                state.Persist();
                warning = "Master preset saved.";
            }
            catch (Exception exception)
            {
                warning = exception.Message;
            }
        }

        #endregion

        #endregion
    }
}
