using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.StudioIdentity.Editor
{
    /// <summary>Lets Groups, Validation, and Assignments edit the same flag draft.</summary>
    internal sealed class ObjectFlagCatalogWindow : EditorWindow
    {
        #region Fields

        [Header("Draft")]
        [Tooltip("Draft that holds edits from all three tabs.")]
        [SerializeField]
        private ObjectFlagDraftSession session;
        [Tooltip("Tab to reopen when the window restores its state.")]
        [SerializeField]
        private int tab;
        [Header("Assignments")]
        [Tooltip("Filters and navigation settings for the Assignments tab.")]
        [SerializeField]
        private ObjectFlagAssignmentSettings assignmentSettings = new ObjectFlagAssignmentSettings();

        #endregion
        #region State

        private readonly ObjectFlagGroupsView groups = new ObjectFlagGroupsView();
        private readonly ObjectFlagReferencesView validation = new ObjectFlagReferencesView(true);
        private readonly ObjectFlagReferencesView assignments = new ObjectFlagReferencesView(false);
        private bool undoQueued;
        private string warning = string.Empty;
        private static readonly GUIContent[] tabs =
        {
            new GUIContent("Groups", "Create flags and edit their names, groups, and descriptions."),
            new GUIContent("Validation", "Find missing references and queue their removal."),
            new GUIContent("Assignments", "Change which flags are assigned to fields in the project.")
        };

        #endregion
        #region Properties

        /// <summary>Filters and navigation state reused by the Assignments tab.</summary>
        internal ObjectFlagAssignmentSettings AssignmentSettings => assignmentSettings;

        #endregion
        #region Methods
        #region Lifecycle

        /// <summary>Opens Identity Flags from the Tools menu or a flag picker.</summary>
        [MenuItem("Tools/Identity Flags")]
        internal static void Open()
        {
            GetWindow<ObjectFlagCatalogWindow>("Identity Flags").Show();
        }

        /// <summary>Restores the draft and starts watching for changes that affect the three tabs.</summary>
        private void OnEnable()
        {
            minSize = new Vector2(680f, 420f);
            wantsMouseMove = true;
            // Reuse the draft when the editor restores this window after a reload.
            if (session == null)
            {
                session = CreateInstance<ObjectFlagDraftSession>();
                session.hideFlags = HideFlags.HideAndDontSave;
            }
            session.Restore();
            session.Changed += DraftChanged;
            EditorApplication.projectChanged += ProjectChanged;
            CatOnASkateboard.StudioColors.Editor.StudioSourceChanges.Changed += ProjectChanged;
            EditorApplication.update += UpdateSearch;
            Undo.undoRedoPerformed += QueueUndo;
            saveChangesMessage = "Apply or Discard the pending identity flag changes.";
            DraftChanged();
        }

        /// <summary>Stops listening and saves the open branches before the window is disabled.</summary>
        private void OnDisable()
        {
            if (session != null)
                session.Changed -= DraftChanged;
            EditorApplication.projectChanged -= ProjectChanged;
            CatOnASkateboard.StudioColors.Editor.StudioSourceChanges.Changed -= ProjectChanged;
            EditorApplication.update -= UpdateSearch;
            Undo.undoRedoPerformed -= QueueUndo;
            EditorApplication.delayCall -= HandleUndo;
            groups.SaveNavigation();
            validation.SaveNavigation();
            assignments.SaveNavigation();
        }

        /// <summary>Releases the draft objects when the window closes.</summary>
        private void OnDestroy()
        {
            if (session == null)
                return;
            session.Release();
            DestroyImmediate(session);
        }

        /// <summary>Refreshes the tabs and close prompt after a draft edit.</summary>
        private void DraftChanged()
        {
            hasUnsavedChanges = session != null && session.HasChanges;
            groups.Invalidate();
            validation.DraftChanged();
            assignments.DraftChanged();
            Repaint();
        }

        /// <summary>Refreshes source flags and marks affected scans when the project changes.</summary>
        private void ProjectChanged()
        {
            session.RefreshSources();
            validation.Invalidate();
            // Keep assignment edits visible while the user still has changes to Apply or Discard.
            if (session.HasChanges)
                assignments.Invalidate();
            else
                assignments.Applied();
        }

        /// <summary>Waits for Apply Undo to restore files before reading them again.</summary>
        private void QueueUndo()
        {
            if (undoQueued)
                return;
            undoQueued = true;
            EditorApplication.delayCall += HandleUndo;
        }

        /// <summary>Restores draft lookups and refreshes the tabs after Undo or Redo.</summary>
        private void HandleUndo()
        {
            undoQueued = false;
            if (session == null)
                return;
            session.Restore();
            if (!session.HasChanges)
                session.RefreshSources();
            DraftChanged();
        }

        /// <summary>Updates delayed search results from both scan tabs.</summary>
        private void UpdateSearch()
        {
            if (validation.UpdateSearch() | assignments.UpdateSearch())
                Repaint();
        }

        #endregion
        #region Drawing and Commit

        /// <summary>Shows the selected tab and the Apply and Discard buttons for the whole draft.</summary>
        private void OnGUI()
        {
            if (session == null)
                return;
            if (Event.current.type == EventType.MouseMove)
                Repaint();
            tab = GUILayout.Toolbar(tab, tabs);
            // Keep project edits locked during Play and while entering it.
            using EditorGUI.DisabledScope locked = new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode);
            using (new EditorGUILayout.VerticalScope(GUILayout.ExpandHeight(true)))
                switch (tab)
                {
                    case 0:
                        groups.Draw(session);
                        break;
                    case 1:
                        validation.Draw(session);
                        break;
                    case 2:
                        assignments.Draw(session, this);
                        break;
                }
            if (warning.Length > 0)
                EditorGUILayout.LabelField(warning, EditorStyles.wordWrappedMiniLabel);
            using EditorGUILayout.HorizontalScope footer = new EditorGUILayout.HorizontalScope();
            using EditorGUI.DisabledScope clean = new EditorGUI.DisabledScope(!session.HasChanges);
            if (StudioButton.Footer(new GUIContent("Apply", "Save all pending flag changes across every tab.")))
                SaveChanges();
            if (StudioButton.Footer(new GUIContent("Discard", "Drop edits from all tabs and reload the saved values.")))
                DiscardChanges();
        }

        /// <summary>Saves the draft and clears the close prompt only after Apply succeeds.</summary>
        public override void SaveChanges()
        {
            if (!ObjectFlagDraftCommit.Apply(session, out warning))
                return;
            validation.Invalidate();
            assignments.Applied();
            base.SaveChanges();
        }

        /// <summary>Drops the draft and restores the tabs to the saved setup.</summary>
        public override void DiscardChanges()
        {
            session.Discard();
            groups.DiscardNavigation();
            warning = string.Empty;
            base.DiscardChanges();
        }

        #endregion
        #endregion
    }
}
