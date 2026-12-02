using System;
using System.Collections.Generic;
using CatOnASkateboard.StudioColors.Editor;
using CatOnASkateboard.StudioIdentity.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Combines one mandatory object tree with searchable interactions and nested settings editors.</summary>
    internal sealed class ObjectsLogicStudioWindow : EditorWindow
    {
        #region Fields

        [Header("Navigation")]
        [Tooltip("Open the prefab workspace or the project-wide property editor.")]
        [SerializeField]
        private int tab;

        #endregion
        #region State

        private ObjectWorkspace state;
        private SerializedObject data;
        private GameObject currentObject;
        private GameObject catalogOwner;
        private ObjectInteraction[] interactions = Array.Empty<ObjectInteraction>();
        private List<ObjectGroupInfo> groups = new List<ObjectGroupInfo>();
        private string status = string.Empty;
        private bool refreshGroups = true;
        private bool openingPrefab;
        private readonly ObjectPresetLibrary library = new ObjectPresetLibrary();
        private readonly ObjectInteractionList catalog = new ObjectInteractionList();
        private readonly ObjectSettingsTree tree = new ObjectSettingsTree();
        private readonly ObjectMasterView master = new ObjectMasterView();
        private readonly ObjectInteractionBatchView massEdit = new ObjectInteractionBatchView();
        private static readonly GUIContent[] tabs =
        {
            new GUIContent("Single Prefab", "Configure the selected prefab and its interactions."),
            new GUIContent("Mass Editing", "Add, remove or import interaction settings across selected prefabs.")
        };

        #endregion

        #region Properties

        /// <summary>Whether the retained branch belongs to the current writable prefab workspace.</summary>
        private bool CanEdit => state.Target.IsOpen && currentObject != null && !EditorUtility.IsPersistent(currentObject);

        #endregion

        #region Methods

        #region Opening

        /// <summary>Opens the saved workspace without applying its pending settings.</summary>
        [MenuItem("Tools/Objects Logic Studio %o")]
        private static void OpenWindow()
        {
            ObjectsLogicStudioWindow window = GetWindow<ObjectsLogicStudioWindow>("Objects Logic Studio");
            window.RestoreEditing();
        }

        /// <summary>Opens a prefab branch while retaining drafts from other selections.</summary>
        /// <param name="target">Prefab asset branch or existing prefab-stage object.</param>
        internal static void Open(GameObject target)
        {
            ObjectsLogicStudioWindow window = GetWindow<ObjectsLogicStudioWindow>("Objects Logic Studio");
            window.tab = 0;
            if (ObjectWorkspaceDrafts.SelectObject(window.state, target, out window.status))
                window.OpenPrefab();
            window.Refresh();
        }

        /// <summary>Opens the requested hover through the common catalog selection.</summary>
        /// <param name="hover">Existing hover component.</param>
        internal static void Open(ObjectHover hover)
        {
            OpenInteraction(hover);
        }

        /// <summary>Opens the requested single-action component through the common catalog selection.</summary>
        /// <param name="feature">Existing single-action component.</param>
        internal static void Open(ObjectSingleInteraction feature)
        {
            OpenInteraction(feature);
        }

        /// <summary>Opens the exact requested extended interaction, including repeated types.</summary>
        /// <param name="feature">Existing extended interaction.</param>
        internal static void Open(ObjectExtendedInteraction feature)
        {
            OpenInteraction(feature);
        }

        /// <summary>Selects a component without discarding another interaction's proposal.</summary>
        /// <param name="feature">Component to select.</param>
        private static void OpenInteraction(ObjectInteraction feature)
        {
            ObjectsLogicStudioWindow window = GetWindow<ObjectsLogicStudioWindow>("Objects Logic Studio");
            window.tab = 0;
            if (ObjectWorkspaceDrafts.Select(window.state, feature, out window.status))
            {
                window.OpenPrefab();
                window.Refresh();
            }
        }

        /// <summary>Refreshes already open windows after a group applies its draft.</summary>
        internal static void RefreshOpen()
        {
            foreach (ObjectsLogicStudioWindow window in Resources.FindObjectsOfTypeAll<ObjectsLogicStudioWindow>())
                window.Refresh();
        }

        /// <summary>Reveals shared HUD controls when requested from any nested interaction editor.</summary>
        internal static void ShowSceneSetup()
        {
            // Scene Setup belongs to the shared workspace rather than a detached interaction draft.
            ObjectsLogicStudioWindow window = GetWindow<ObjectsLogicStudioWindow>("Objects Logic Studio");
            window.tab = 0;
            window.state.Navigation.Views |= ObjectStudioNavigation.Panels.SceneSetup;
            window.state.Navigation.Collapsed.Remove("View.SceneSetup");
            window.state.Persist();
            window.Repaint();
        }

        #endregion

        #region Lifetime

        /// <summary>Restores the workspace and listens for structural changes outside repaint.</summary>
        private void OnEnable()
        {
            state = ObjectWorkspace.instance;
            data = new SerializedObject(state);
            minSize = new Vector2(640f, 420f);
            if (state.Position.width >= minSize.x && state.Position.height >= minSize.y)
                position = state.Position;
            Undo.undoRedoPerformed += HandleUndo;
            EditorApplication.hierarchyChanged += Refresh;
            EditorApplication.projectChanged += ProjectChanged;
            StudioSourceChanges.Changed += SourcesChanged;
            Selection.selectionChanged += FollowSelection;
            PrefabStage.prefabStageOpened += StageChanged;
            PrefabStage.prefabStageClosing += StageChanged;
            EditorApplication.playModeStateChanged += PlayModeChanged;
            EditorApplication.quitting += Persist;
            if (!EditorApplication.isPlayingOrWillChangePlaymode)
                state.Observer.Refresh();
            Refresh();
            OnFocus();
        }

        /// <summary>Restores editing after window recovery or returning from another prefab context.</summary>
        private void OnFocus()
        {
            EditorApplication.delayCall -= RestoreEditing;
            EditorApplication.delayCall += RestoreEditing;
        }

        /// <summary>Saves layout and drafts without applying object settings on close.</summary>
        private void OnDisable()
        {
            Persist();
            Undo.undoRedoPerformed -= HandleUndo;
            EditorApplication.hierarchyChanged -= Refresh;
            EditorApplication.projectChanged -= ProjectChanged;
            StudioSourceChanges.Changed -= SourcesChanged;
            Selection.selectionChanged -= FollowSelection;
            PrefabStage.prefabStageOpened -= StageChanged;
            PrefabStage.prefabStageClosing -= StageChanged;
            EditorApplication.playModeStateChanged -= PlayModeChanged;
            EditorApplication.quitting -= Persist;
            EditorApplication.delayCall -= Refresh;
            EditorApplication.delayCall -= RestoreEditing;
            data?.Dispose();
            library.Dispose();
            tree.Dispose();
        }

        /// <summary>Retains both the active proposal and the workspace position.</summary>
        private void Persist()
        {
            if (state == null || EditorApplication.isPlaying)
                return;
            ObjectWorkspaceDrafts.Park(state);
            state.Position = position;
            state.Persist();
        }

        /// <summary>Retains edit proposals at Play boundaries and refreshes returned references afterward.</summary>
        /// <param name="change">Unity Play transition.</param>
        private void PlayModeChanged(PlayModeStateChange change)
        {
            switch (change)
            {
                case PlayModeStateChange.ExitingEditMode:
                    Persist();
                    break;
                case PlayModeStateChange.EnteredEditMode:
                    massEdit.Invalidate();
                    state.Observer.Refresh();
                    Refresh();
                    break;
            }
        }

        /// <summary>Updates retained drafts after Undo and saves restored prefab contents.</summary>
        private void HandleUndo()
        {
            massEdit.Invalidate();
            // Flag history already restores the saved prefab and its native stage copy.
            if (ObjectFlagProject.UndoRestored || ObjectInteractionBatchHistory.HandledUndo)
            {
                SourcesChanged();
                return;
            }
            GameObject target = state.Target.Resolve();
            if (target != null && state.Target.IsOpen && target.scene.isDirty)
                ObjectAuthoringSave.Save(target);
            state.Observer.Refresh();
            state.Persist();
            Refresh();
        }

        #endregion

        #region Selection

        /// <summary>Opens the retained prefab without reselecting interactions or replacing pending values.</summary>
        internal void RestoreEditing()
        {
            if (tab != 0 || state == null || state.Prefab == null || state.Target.IsOpen || state.Target.IsPreview
                || openingPrefab || EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            OpenPrefab();
            Refresh();
        }

        /// <summary>Invalidates saved batch values after changes to project assets.</summary>
        private void ProjectChanged()
        {
            massEdit.Invalidate();
            Refresh();
        }

        /// <summary>Refreshes component and preset caches only when the editor reports a change.</summary>
        private void Refresh()
        {
            if (state == null || openingPrefab)
                return;
            RefreshPending();
            currentObject = ObjectWorkspaceContext.Target(state);
            interactions = ObjectWorkspaceContext.Interactions(state, currentObject, out catalogOwner);
            UnlockInteractionControls.Refresh(state.Target.Resolve());
            AssemblyControls.Refresh(state.Target.Resolve());
            library.Invalidate();
            refreshGroups = true;
            Repaint();
        }

        /// <summary>Reloads clean interaction sources after an explicit save in another Studio tool.</summary>
        private void SourcesChanged()
        {
            massEdit.Invalidate();
            if (state == null || EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            ObjectWorkspaceSession.RefreshSources(state);
            Refresh();
        }

        /// <summary>Waits until Unity finishes replacing a prefab stage before resolving its objects.</summary>
        /// <param name="stage">Stage being opened or closed.</param>
        private void StageChanged(PrefabStage stage)
        {
            EditorApplication.delayCall -= Refresh;
            EditorApplication.delayCall += Refresh;
        }

        /// <summary>Follows prefab hierarchy selections while preserving existing interaction drafts.</summary>
        private void FollowSelection()
        {
            if (tab != 0 || state == null || openingPrefab || EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            GameObject selected = Selection.activeGameObject;
            PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (selected == null || selected == currentObject || stage == null || !stage.IsPartOfPrefabContents(selected))
                return;
            if (ObjectWorkspaceDrafts.SelectObject(state, selected, out status))
                Refresh();
        }

        /// <summary>Opens a writable prefab in Unity's existing preview and hierarchy.</summary>
        private void OpenPrefab()
        {
            string path = AssetDatabase.GetAssetPath(state.Prefab);
            if (!path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase) || !AssetDatabase.IsOpenForEdit(state.Prefab))
            {
                status = "Choose a writable prefab. Make a variant for imported models.";
                return;
            }
            openingPrefab = true;
            try
            {
                PrefabStageUtility.OpenPrefab(path);
                Selection.activeGameObject = state.Target.Resolve();
            }
            finally
            {
                openingPrefab = false;
            }
        }

        #endregion

        #region Drawing

        /// <summary>Switches between the retained prefab workspace and whole-interaction editing.</summary>
        private void OnGUI()
        {
            if (state == null || data == null || openingPrefab)
                return;
            // Switching back restores the existing prefab selection through its normal path.
            int previous = tab;
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                tab = GUILayout.Toolbar(tab, tabs, EditorStyles.toolbarButton, GUI.ToolbarButtonSize.FitToContents, GUILayout.ExpandWidth(false));
                GUILayout.FlexibleSpace();
            }
            if (previous != tab && tab == 0)
            {
                RestoreEditing();
                FollowSelection();
                GUIUtility.ExitGUI();
            }
            if (tab == 0)
                DrawSinglePrefab();
            else
                using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
                    massEdit.Draw(state);
            DrawFooter();
        }

        /// <summary>Draws the original prefab picker, interaction tree and preset controls.</summary>
        private void DrawSinglePrefab()
        {
            using ObjectStudioFieldLayout layout = new ObjectStudioFieldLayout(110f);
            using StudioFieldRenderScope render = new StudioFieldRenderScope(ObjectNumericFields.Draw);
            ObjectNavigationHistory.HandleKeys(state);
            state.Navigation.Draw(state);
            DrawSelection();
            RebuildIndex();
            bool locked = EditorApplication.isPlayingOrWillChangePlaymode;
            using (EditorGUILayout.ScrollViewScope page = new EditorGUILayout.ScrollViewScope(state.Scroll))
            {
                state.Scroll = page.scrollPosition;
                using EditorGUI.DisabledScope disabled = new EditorGUI.DisabledScope(locked);
                if ((state.Navigation.Views & ObjectStudioNavigation.Panels.Object) != 0
                    && ObjectWorkspaceGUI.Foldout(state, "View.Object", "Object", "Settings for the selected object."))
                    using (new StudioIndentScope())
                        DrawObject();
                state.Navigation.DrawFilters(state);
                DrawColumns();
                if ((state.Navigation.Views & ObjectStudioNavigation.Panels.SceneSetup) != 0
                    && ObjectWorkspaceGUI.Foldout(state, "View.SceneSetup", "Scene Setup", "Camera, player and shared displays."))
                    using (new StudioIndentScope())
                        state.Observer.Draw(state);
            }
        }

        /// <summary>Refreshes all column indexes once after their context changes.</summary>
        private void RebuildIndex()
        {
            if (!refreshGroups)
                return;
            groups = ObjectInteractionPanel.Groups(state, data);
            ObjectSettingsSearch.Refresh(state, interactions, groups);
            catalog.Rebuild(state, interactions);
            tree.Rebuild(state, catalogOwner != null ? catalogOwner : currentObject, catalog.Visible);
            refreshGroups = false;
        }

        /// <summary>Keeps the prefab picker available regardless of visible panels.</summary>
        private void DrawSelection()
        {
            using EditorGUILayout.HorizontalScope row = new EditorGUILayout.HorizontalScope();
            EditorGUI.BeginChangeCheck();
            GameObject requested = (GameObject)StudioFieldGUI.ObjectField(new GUIContent("Prefab", "Choose the object to configure."), state.Prefab, typeof(GameObject), false);
            if (EditorGUI.EndChangeCheck() && ObjectWorkspaceDrafts.SelectObject(state, requested, out status))
            {
                RestoreEditing();
                Refresh();
            }
            using (new EditorGUI.DisabledScope(state.Prefab == null || EditorApplication.isPlayingOrWillChangePlaymode))
                if (GUILayout.Button(new GUIContent("Open", "Open the prefab workspace."), EditorStyles.miniButton, GUILayout.Width(48f)))
                {
                    OpenPrefab();
                    Refresh();
                }
        }

        /// <summary>Shows shared object controls with compact master commands.</summary>
        private void DrawObject()
        {
            if (currentObject == null)
            {
                EditorGUILayout.LabelField("Choose a prefab to configure.", EditorStyles.miniLabel);
                return;
            }
            EditorGUILayout.LabelField(currentObject.name, EditorStyles.miniLabel);
            using (new EditorGUI.DisabledScope(!CanEdit))
            {
                ObjectIdentityControls.Draw(currentObject, ObjectWorkspaceDrafts.Count(state) > 0);
                if (currentObject.GetComponent<ObjectItem>() == null && StudioButton.Draw(new GUIContent("Add shared item state", "Use this object in contact, storage and recipes.")))
                    ExtendedInteractionAuthoring.Prepare(currentObject);
                master.Draw(state, currentObject);
            }
        }

        /// <summary>Keeps catalog and settings beside a third preset column when requested.</summary>
        private void DrawColumns()
        {
            bool showPresets = (state.Navigation.Views & ObjectStudioNavigation.Panels.Presets) != 0;
            float height = Mathf.Clamp(position.height * 0.65f, 300f, 1000f);
            float width = Mathf.Max(position.width - 24f, showPresets ? 900f : 600f);
            float catalogWidth = Mathf.Clamp(width * 0.24f, 220f, 360f);
            float presetsWidth = showPresets ? Mathf.Clamp(width * 0.28f, 280f, 460f) : 0f;
            using EditorGUILayout.HorizontalScope columns = new EditorGUILayout.HorizontalScope(GUILayout.Width(width));
            using (new EditorGUILayout.VerticalScope(GUILayout.Width(catalogWidth)))
            using (new StudioFieldLayout.WidthScope(catalogWidth))
                DrawCatalog(height);
            GUILayout.Space(8f);
            float interactionWidth = width - catalogWidth - presetsWidth - (showPresets ? 16f : 8f);
            using (new EditorGUILayout.VerticalScope(GUILayout.Width(interactionWidth)))
            using (new StudioFieldLayout.WidthScope(interactionWidth))
                DrawInteraction(height);
            if (showPresets)
            {
                GUILayout.Space(8f);
                using EditorGUILayout.VerticalScope column = new EditorGUILayout.VerticalScope(GUILayout.Width(presetsWidth));
                using StudioFieldLayout.WidthScope pane = new StudioFieldLayout.WidthScope(presetsWidth);
                if (ObjectWorkspaceGUI.Foldout(state, "View.Presets", "Presets", "Presets for the visible interaction types."))
                    using (new StudioIndentScope())
                        using (EditorGUILayout.ScrollViewScope scroll = new EditorGUILayout.ScrollViewScope(state.Navigation.PresetsScroll, GUILayout.Height(height)))
                        {
                            state.Navigation.PresetsScroll = scroll.scrollPosition;
                            ObjectInteraction feature = ObjectWorkspaceDrafts.Selected(state);
                            if (feature != null && ObjectSettingsSearch.Matches(state, feature))
                            library.Draw(state, catalog.Visible);
                        }
            }
        }

        /// <summary>Draws the searchable interaction picker with a compact adjacent Add button.</summary>
        /// <param name="height">Available column height.</param>
        private void DrawCatalog(float height)
        {
            if (!ObjectWorkspaceGUI.Foldout(state, "View.Interactions", "Interactions", "Choose an interaction on this object."))
                return;
            using StudioIndentScope sectionContent4 = new StudioIndentScope();
            if (catalogOwner != null && catalogOwner != currentObject)
                EditorGUILayout.LabelField("Interactions on " + catalogOwner.name, EditorStyles.miniLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUI.SetNextControlName("ObjectsLogicStudio.Search");
                EditorGUI.BeginChangeCheck();
                state.Navigation.Search = EditorGUILayout.TextField(new GUIContent(string.Empty, "Find an interaction by name or type."), state.Navigation.Search, EditorStyles.toolbarSearchField);
                if (EditorGUI.EndChangeCheck())
                {
                    state.Persist();
                    catalog.Rebuild(state, interactions);
                    refreshGroups = true;
                }
                using (new EditorGUI.DisabledScope(!CanEdit))
                    if (GUILayout.Button(new GUIContent("Add", "Add an interaction."), EditorStyles.miniPullDown, GUILayout.Width(48f)))
                        ShowAddMenu();
            }
            if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Return
                && GUI.GetNameOfFocusedControl() == "ObjectsLogicStudio.Search" && OpenSearchResult())
                GUIUtility.ExitGUI();
            using EditorGUILayout.ScrollViewScope scroll = new EditorGUILayout.ScrollViewScope(state.Navigation.ListScroll, GUILayout.Height(height - 24f));
            state.Navigation.ListScroll = scroll.scrollPosition;
            ObjectInteraction chosen = catalog.Draw(state);
            if (chosen != null)
            {
                ObjectWorkspaceDrafts.Select(state, chosen, out status);
                RestoreEditing();
                Refresh();
                GUIUtility.ExitGUI();
            }
            if (catalog.Visible.Count == 0)
                EditorGUILayout.LabelField(currentObject == null ? "Choose an object." : "No interactions match these filters.", EditorStyles.wordWrappedMiniLabel);
            DrawStructure();
        }

        /// <summary>Shows every interaction in the mandatory object tree.</summary>
        /// <param name="height">Available column height.</param>
        private void DrawInteraction(float height)
        {
            ObjectInteraction feature = ObjectWorkspaceDrafts.Selected(state);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("Object Tree", EditorStyles.boldLabel);
                using (new EditorGUI.DisabledScope(!CanEdit || feature == null))
                    if (GUILayout.Button(new GUIContent("Remove", "Stage removal for review."), EditorStyles.miniButton, GUILayout.Width(60f)))
                        ObjectStructureChanges.Remove(state, feature);
            }
            tree.Draw(state, height - 30f);
        }

        /// <summary>Selects the first result, or opens a group when an explicit setting token is used.</summary>
        /// <returns>True when an interaction or settings group was selected.</returns>
        private bool OpenSearchResult()
        {
            foreach (ObjectInteraction feature in catalog.Visible)
            {
                if (!ObjectWorkspaceDrafts.Select(state, feature, out status))
                    continue;
                if (state.Navigation.Search.IndexOf("group:", StringComparison.OrdinalIgnoreCase) < 0 && state.Navigation.Search.IndexOf("setting:", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    Event.current.Use();
                    Refresh();
                    return true;
                }
                using SerializedObject source = new SerializedObject(state);
                groups = ObjectInteractionPanel.Groups(state, source);
                ObjectSettingsSearch.Refresh(state, interactions, groups);
                foreach (ObjectGroupInfo group in groups)
                    if (ObjectSettingsSearch.MatchesGroup(group, state.Navigation.Search))
                    {
                        ObjectGroupWindow.Open(state, group);
                        Event.current.Use();
                        Refresh();
                        return true;
                    }
            }
            return false;
        }

        /// <summary>Lists staged structure operations with compact cancellation controls.</summary>
        private void DrawStructure()
        {
            for (int index = 0; index < state.Structure.Count; index++)
            {
                ObjectStructureChange change = state.Structure[index];
                if (change.Target.PrefabGuid != state.Target.PrefabGuid)
                    continue;
                using EditorGUILayout.HorizontalScope row = new EditorGUILayout.HorizontalScope();
                EditorGUILayout.LabelField((change.Add ? "Add " : "Remove ") + ObjectInteractionCatalog.Find(ObjectStructureChanges.ResolveType(change.TypeName)).Name + " · pending", EditorStyles.miniLabel);
                if (GUILayout.Button(new GUIContent("Cancel", "Cancel this change."), EditorStyles.miniButton, GUILayout.Width(50f)))
                {
                    state.Structure.RemoveAt(index);
                    state.Persist();
                    break;
                }
            }
        }

        /// <summary>Offers additions only from checked categories.</summary>
        private void ShowAddMenu()
        {
            GenericMenu menu = new GenericMenu();
            foreach (ObjectInteractionCatalog.Entry entry in ObjectInteractionCatalog.Entries)
            {
                if ((state.Navigation.Filters & entry.Category) == 0)
                    continue;
                ObjectInteractionCatalog.Entry choice = entry;
                GUIContent label = new GUIContent(ObjectStudioNavigation.CategoryName(entry.Category) + "/" + entry.Name);
                if (entry.Type.IsDefined(typeof(DisallowMultipleComponent), true) && currentObject.GetComponent(entry.Type) != null
                    || state.Structure.Exists(change => change.Add && change.TypeName == entry.Type.FullName && change.Target.ObjectPath == state.BrowseTarget.ObjectPath))
                    menu.AddDisabledItem(label);
                else
                    menu.AddItem(label, false, () => { ObjectStructureChanges.Add(state, currentObject, choice.Type); Repaint(); });
            }
            if (state.Navigation.Filters == ObjectStudioNavigation.Categories.Nothing)
                menu.AddDisabledItem(new GUIContent("Select a category first"));
            menu.ShowAsContext();
        }

        /// <summary>Shows the status and opens the separate review for main-window proposals.</summary>
        private void DrawFooter()
        {
            if (!string.IsNullOrEmpty(status))
                EditorGUILayout.LabelField(status, EditorStyles.wordWrappedMiniLabel);
            RefreshPending();
            // The review still supports individual drafts while the footer resolves the complete session.
            GUILayout.FlexibleSpace();
            if (hasUnsavedChanges && StudioButton.Footer(new GUIContent("Review Pending Changes", "Review or resolve individual drafts.")))
                ObjectPendingWindow.Open();
            using EditorGUI.DisabledScope locked = new EditorGUI.DisabledScope(!hasUnsavedChanges || EditorApplication.isPlayingOrWillChangePlaymode);
            using StudioButton.RowScope actions = new StudioButton.RowScope();
            if (StudioButton.Footer(new GUIContent("Apply", "Save the pending Scene Setup, structure and interaction drafts.")))
            {
                if (ObjectPendingChanges.ApplyAll(state, out status))
                    status = "Changes applied.";
                Refresh();
                GUIUtility.ExitGUI();
            }
            if (StudioButton.Footer(new GUIContent("Discard", "Reload saved values for all pending drafts in this workspace.")))
            {
                DiscardChanges();
                Refresh();
                GUIUtility.ExitGUI();
            }
        }

        /// <summary>Tracks only proposals owned by this window, including drafts from earlier sessions.</summary>
        private void RefreshPending()
        {
            hasUnsavedChanges = state != null && (state.HasChanges || state.Structure.Count > 0
                || state.SavedDrafts.Exists(draft => draft.Changed && draft.Key != state.DraftKey));
            saveChangesMessage = "Apply or discard the unsaved Object Logic Studio session changes.";
        }

        /// <summary>Resolves main-window proposals when the native close dialog requests Apply.</summary>
        public override void SaveChanges()
        {
            if (!ObjectPendingChanges.ApplyAll(state, out status))
            {
                Refresh();
                throw new System.InvalidOperationException(status);
            }
            base.SaveChanges();
        }

        /// <summary>Discards main-window proposals while leaving detached editors independent.</summary>
        public override void DiscardChanges()
        {
            ObjectWorkspaceSession.Discard(state);
            state.SavedDrafts.Clear();
            state.Structure.Clear();
            state.Persist();
            base.DiscardChanges();
        }

        #endregion

        #endregion
    }
}
