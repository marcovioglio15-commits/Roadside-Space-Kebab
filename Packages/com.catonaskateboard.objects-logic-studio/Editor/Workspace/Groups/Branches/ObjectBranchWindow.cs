using System;
using System.Collections.Generic;
using CatOnASkateboard.StudioColors.Editor;
using CatOnASkateboard.StudioIdentity.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Opens all settings for one interaction or for an object and its selected children.</summary>
    internal sealed class ObjectBranchWindow : EditorWindow
    {
        #region Fields

        [Header("Branch")]
        [Tooltip("Prefab object open in this window.")]
        [SerializeField]
        private ObjectWorkspaceTarget target = new ObjectWorkspaceTarget();
        [Tooltip("Component ID. Zero opens every interaction in the branch.")]
        [SerializeField]
        private long interactionId;
        [Tooltip("One draft for each interaction open in this window.")]
        [SerializeField]
        private List<ObjectBranchSession> sessions = new List<ObjectBranchSession>();
        [Tooltip("Scroll position to restore after a script reload.")]
        [SerializeField]
        private Vector2 scroll;

        #endregion
        #region State

        private string status = string.Empty;
        private int footerSelection;

        #endregion
        #region Methods
        #region Lifetime

        /// <summary>Focuses an open branch window or creates one with separate drafts.</summary>
        /// <param name="state">Workspace that supplies existing drafts.</param>
        /// <param name="owner">Object at the root of the branch.</param>
        /// <param name="interaction">Component to open. Null opens the object.</param>
        internal static void Open(ObjectWorkspace state, GameObject owner, ObjectInteraction interaction = null)
        {
            // Use the component ID because an object can have several interactions of the same type.
            ObjectWorkspaceTarget selection = new ObjectWorkspaceTarget();
            selection.Capture(owner, 0);
            long id = interaction != null ? ObjectWorkspaceTarget.FileId(interaction) : 0;
            foreach (ObjectBranchWindow existing in Resources.FindObjectsOfTypeAll<ObjectBranchWindow>())
                if (existing.target.PrefabGuid == selection.PrefabGuid && existing.target.ObjectPath == selection.ObjectPath && existing.interactionId == id)
                {
                    existing.SourcesChanged();
                    existing.Focus();
                    return;
                }
            ObjectBranchWindow window = CreateInstance<ObjectBranchWindow>();
            window.target = selection;
            window.interactionId = id;
            ObjectInteraction[] features = interaction != null ? new[] { interaction }
                : state.Navigation.IncludeChildren ? owner.GetComponentsInChildren<ObjectInteraction>(true) : owner.GetComponents<ObjectInteraction>();
            foreach (ObjectInteraction feature in features)
            {
                ObjectBranchSession session = ObjectBranchSession.Create(state, feature, out string warning);
                if (session == null)
                {
                    window.status = warning;
                    continue;
                }
                session.RegisterDraft();
                window.sessions.Add(session);
            }
            window.titleContent = new GUIContent(interaction != null ? interaction.InteractionName : owner.name);
            window.minSize = new Vector2(440f, 320f);
            window.RefreshChanges();
            window.Show();
        }

        /// <summary>Restores the drafts and listens for Undo and edits from picker windows.</summary>
        private void OnEnable()
        {
            Undo.undoRedoPerformed += RefreshChanges;
            StudioFieldMenu.Changed += FieldChanged;
            ObjectFlagSelector.SelectionChanged += FieldChanged;
            EditorApplication.projectChanged += SourcesChanged;
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                RefreshChanges();
            else
                SourcesChanged();
        }

        /// <summary>Refreshes clean views when the branch regains focus after an external edit.</summary>
        private void OnFocus()
        {
            SourcesChanged();
        }

        /// <summary>Unhooks editor callbacks before a close or script reload.</summary>
        private void OnDisable()
        {
            Undo.undoRedoPerformed -= RefreshChanges;
            StudioFieldMenu.Changed -= FieldChanged;
            ObjectFlagSelector.SelectionChanged -= FieldChanged;
            EditorApplication.projectChanged -= SourcesChanged;
            foreach (ObjectBranchSession session in sessions)
                session.ReleaseView();
        }

        /// <summary>Destroys the branch drafts when the window closes.</summary>
        private void OnDestroy()
        {
            foreach (ObjectBranchSession session in sessions)
                session.Dispose();
        }

        #endregion
        #region Drawing

        /// <summary>Draws object identity and the available settings for each interaction.</summary>
        private void OnGUI()
        {
            using ObjectStudioFieldLayout layout = new ObjectStudioFieldLayout(180f);
            using StudioFieldRenderScope render = new StudioFieldRenderScope(ObjectNumericFields.Draw);
            using (EditorGUILayout.ScrollViewScope page = new EditorGUILayout.ScrollViewScope(scroll))
            {
                scroll = page.scrollPosition;
                using EditorGUI.DisabledScope disabled = new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode);
                EditorGUILayout.LabelField(target.ObjectName, EditorStyles.boldLabel);
                GameObject owner = target.Resolve();
                if (interactionId == 0 && owner != null)
                    using (new EditorGUI.DisabledScope(!target.IsOpen || EditorUtility.IsPersistent(owner)))
                        ObjectIdentityControls.Draw(owner, sessions.Exists(session => session.HasChanges));
                foreach (ObjectBranchSession session in sessions)
                {
                    if (session.Document == null)
                        continue;
                    ObjectInteraction feature = session.Feature;
                    if (feature == null)
                    {
                        EditorGUILayout.LabelField("The original interaction is no longer available.", EditorStyles.miniLabel);
                        continue;
                    }
                    if (!ObjectWorkspaceGUI.Foldout(session.Document, "Interaction." + session.Document.DraftKey,
                        feature.InteractionName + " · " + ObjectInteractionCatalog.Name(feature), "Open this interaction's settings."))
                        continue;
                    using StudioIndentScope indent = new StudioIndentScope();
                    session.Draw();
                }
            }
            if (!string.IsNullOrEmpty(status))
                EditorGUILayout.LabelField(status, EditorStyles.wordWrappedMiniLabel);
            DrawFooter();
            UpdatePending();
        }

        /// <summary>Lets the user select a draft to save or discard.</summary>
        private void DrawFooter()
        {
            if (sessions.Count == 0)
                return;
            if (sessions.Count > 1)
            {
                string[] labels = new string[sessions.Count];
                for (int index = 0; index < labels.Length; index++)
                {
                    ObjectBranchSession entry = sessions[index];
                    labels[index] = (entry.Feature != null ? entry.Feature.InteractionName : "Unavailable")
                        + (entry.HasChanges ? " *" : string.Empty);
                }
                footerSelection = EditorGUILayout.Popup("Interaction", Mathf.Clamp(footerSelection, 0, sessions.Count - 1), labels);
            }
            ObjectBranchSession session = sessions[footerSelection];
            using EditorGUI.DisabledScope unchanged = new EditorGUI.DisabledScope(!session.HasChanges || EditorApplication.isPlayingOrWillChangePlaymode);
            using StudioButton.RowScope actions = new StudioButton.RowScope();
            if (StudioButton.Footer(new GUIContent("Apply Interaction", "Check and save this interaction to the prefab.")))
                session.Apply(out status);
            if (StudioButton.Footer(new GUIContent("Discard Interaction", "Restore this interaction's settings from the prefab.")))
                session.Reload();
        }

        #endregion
        #region Coordination

        /// <summary>Refreshes draft views after Undo or an edit from another control.</summary>
        private void RefreshChanges()
        {
            foreach (ObjectBranchSession session in sessions)
                if (session.Document != null)
                    session.Refresh();
            UpdatePending();
            Repaint();
        }

        /// <summary>Rereads imported prefab settings while keeping pending branch edits.</summary>
        private void SourcesChanged()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            foreach (ObjectBranchSession session in sessions)
                session.RefreshSource();
            UpdatePending();
            Repaint();
        }

        /// <summary>Marks the window as unsaved if any branch has pending settings.</summary>
        private void UpdatePending()
        {
            hasUnsavedChanges = sessions.Exists(session => session.HasChanges);
            saveChangesMessage = "Apply or discard the unsaved interaction settings in this branch.";
        }

        /// <summary>Refreshes the branch if a picker changed one of its drafts.</summary>
        /// <param name="edited">Draft changed by the picker.</param>
        private void FieldChanged(UnityEngine.Object edited)
        {
            if (sessions.Exists(session => session.Document == edited))
                RefreshChanges();
        }

        /// <summary>Refreshes the branch that owns the draft edited by a layout window.</summary>
        /// <param name="document">Draft edited by the layout window.</param>
        internal static void RefreshDocument(ObjectWorkspace document)
        {
            foreach (ObjectBranchWindow window in Resources.FindObjectsOfTypeAll<ObjectBranchWindow>())
                if (window.sessions.Exists(session => session.Document == document))
                    window.RefreshChanges();
        }

        /// <summary>Refreshes the branch's comparison copy when a layout saves.</summary>
        /// <param name="document">Draft that received the saved layout fields.</param>
        /// <param name="available">Updated shared draft.</param>
        internal static void LayoutSaved(ObjectWorkspace document, ObjectWorkspace available)
        {
            // Keep unrelated local edits in the document while advancing their comparison snapshot.
            foreach (ObjectBranchWindow window in Resources.FindObjectsOfTypeAll<ObjectBranchWindow>())
                foreach (ObjectBranchSession session in window.sessions)
                    if (session.Document == document)
                        session.Rebase(available);
        }

        /// <summary>Checks for open drafts before an operation replaces or removes a component.</summary>
        /// <param name="prefabGuid">Prefab about to change.</param>
        /// <param name="componentId">Exact interaction, or zero for the entire prefab.</param>
        /// <returns>True when a pending proposal would lose its source.</returns>
        internal static bool HasPendingFor(string prefabGuid, long componentId)
        {
            // Component removal must account for every independently edited branch.
            foreach (ObjectBranchWindow window in Resources.FindObjectsOfTypeAll<ObjectBranchWindow>())
                if (window.sessions.Exists(session => session.HasChanges && session.Document != null
                    && session.Document.Target.PrefabGuid == prefabGuid
                    && (componentId == 0 || session.Document.Navigation.SelectedId == componentId)))
                    return true;
            return false;
        }

        /// <summary>Saves each changed interaction when the user chooses Save on close.</summary>
        public override void SaveChanges()
        {
            // A failed transaction leaves the window and its remaining proposals open.
            foreach (ObjectBranchSession session in sessions)
                if (session.HasChanges && !session.Apply(out status))
                    throw new InvalidOperationException(status);
            UpdatePending();
            base.SaveChanges();
        }

        /// <summary>Restores changed settings from their prefabs when the user discards on close.</summary>
        public override void DiscardChanges()
        {
            foreach (ObjectBranchSession session in sessions)
                if (session.HasChanges)
                    session.Reload();
            UpdatePending();
            base.DiscardChanges();
        }

        #endregion
        #endregion
    }
}
