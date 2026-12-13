using System;
using System.Collections.Generic;
using CatOnASkateboard.StudioColors.Editor;
using CatOnASkateboard.StudioIdentity.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Opens the Single Prefab workspace and the project-wide interaction editor.</summary>
    internal sealed class ObjectsLogicStudioWindow : EditorWindow
    {
        #region Fields

        [Header("Navigation")]
        [Tooltip("Tab to reopen. Single Prefab or Mass Editing.")]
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

        /// <summary>Whether the current object is open for editing in Prefab Mode.</summary>
        private bool CanEdit => state.Target.IsOpen && currentObject != null && !EditorUtility.IsPersistent(currentObject);

        #endregion

        #region Methods

        #region Opening

        /// <summary>Opens the main window and restores its previous prefab selection.</summary>
        [MenuItem("Tools/Objects Logic Studio %o")]
        private static void OpenWindow()
        {
            ObjectsLogicStudioWindow window = GetWindow<ObjectsLogicStudioWindow>("Objects Logic Studio");
            window.RestoreEditing();
        }

        /// <summary>Opens a prefab object and parks the previous object's draft.</summary>
        /// <param name="target">Prefab asset branch or existing prefab-stage object.</param>
        internal static void Open(GameObject target)
        {
            ObjectsLogicStudioWindow window = GetWindow<ObjectsLogicStudioWindow>("Objects Logic Studio");
            window.tab = 0;
            if (ObjectWorkspaceDrafts.SelectObject(window.state, target, out window.status))
                window.OpenPrefab();
            window.Refresh();
        }

        /// <summary>Selects the Hover component opened from an Inspector or search result.</summary>
        /// <param name="hover">Hover component to open.</param>
        internal static void Open(ObjectHover hover)
        {
            OpenInteraction(hover);
        }

        /// <summary>Selects a single interaction opened from an Inspector or search result.</summary>
        /// <param name="feature">Single interaction to open.</param>
        internal static void Open(ObjectSingleInteraction feature)
        {
            OpenInteraction(feature);
        }

        /// <summary>Selects the requested extended component even when its type appears more than once.</summary>
        /// <param name="feature">Extended interaction to open.</param>
        internal static void Open(ObjectExtendedInteraction feature)
        {
            OpenInteraction(feature);
        }

        /// <summary>Switches to Single Prefab and selects the requested component.</summary>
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

        /// <summary>Refreshes open main windows after a tool changes their shared data.</summary>
        internal static void RefreshOpen()
        {
            foreach (ObjectsLogicStudioWindow window in Resources.FindObjectsOfTypeAll<ObjectsLogicStudioWindow>())
                window.Refresh();
        }

        /// <summary>Opens shared camera, player and HUD settings from an interaction window.</summary>
        internal static void ShowSceneSetup()
        {
            ObjectsLogicStudioWindow window = GetWindow<ObjectsLogicStudioWindow>("Objects Logic Studio");
            window.tab = 0;
            window.state.Navigation.Views |= ObjectStudioNavigation.Panels.SceneSetup;
            window.state.Navigation.Collapsed.Remove("View.SceneSetup");
            window.state.Persist();
            window.Repaint();
        }

        #endregion

        #region Lifetime

        /// <summary>Restores the workspace and listens for selection, asset and prefab changes.</summary>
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

        /// <summary>Schedules restoration of Prefab Mode when the window gets focus.</summary>
        private void OnFocus()
        {
            EditorApplication.delayCall -= RestoreEditing;
            EditorApplication.delayCall += RestoreEditing;
        }

        /// <summary>Unhooks editor callbacks, saves the session and releases view caches.</summary>
        private void OnDisable()
        {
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
            Persist();
        }

        /// <summary>Stores the active draft and window position for the next edit session.</summary>
        private void Persist()
        {
            if (state == null || EditorApplication.isPlaying)
                return;
            ObjectWorkspaceDrafts.Park(state);
            state.Position = position;
            state.Persist();
        }

        /// <summary>Parks drafts before Play Mode and refreshes scene links after returning to Edit Mode.</summary>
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

        /// <summary>Refreshes the workspace after Undo or Redo and saves restored stage values.</summary>
        private void HandleUndo()
        {
            massEdit.Invalidate();
            // These batch histories already save the asset and refresh its stage copy.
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

        /// <summary>Reopens the saved prefab in Edit Mode and keeps the selected draft.</summary>
        internal void RestoreEditing()
        {
            if (tab != 0 || state == null || state.Prefab == null || state.Target.IsOpen || state.Target.IsPreview
                || openingPrefab || EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            OpenPrefab();
            Refresh();
        }

        /// <summary>Refreshes the workspace and marks batch results stale after an asset change.</summary>
        private void ProjectChanged()
        {
            massEdit.Invalidate();
            Refresh();
        }

        /// <summary>Refreshes the object, interaction list and preset caches after an editor change.</summary>
        private void Refresh()
        {
            if (state == null || openingPrefab)
                return;
            RefreshPending();
            currentObject = ObjectWorkspaceContext.Target(state);
            interactions = ObjectWorkspaceContext.Interactions(state, currentObject, out catalogOwner);
            GameObject target = state.Target.Resolve();
            UnlockInteractionControls.Refresh(target);
            AssemblyControls.Refresh(target);
            library.Invalidate();
            refreshGroups = true;
            Repaint();
        }

        /// <summary>Reloads clean drafts after another Studio tool saves shared data.</summary>
        private void SourcesChanged()
        {
            massEdit.Invalidate();
            if (state == null || EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            ObjectWorkspaceSession.RefreshSources(state);
            Refresh();
        }

        /// <summary>Refreshes after Unity finishes opening or closing Prefab Mode.</summary>
        /// <param name="stage">Stage being opened or closed.</param>
        private void StageChanged(PrefabStage stage)
        {
            EditorApplication.delayCall -= Refresh;
            EditorApplication.delayCall += Refresh;
        }

        /// <summary>Follows the selection within Prefab Mode and parks the previous draft.</summary>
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

        /// <summary>Opens the prefab in Prefab Mode for editing.</summary>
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

        /// <summary>Draws the selected editing tab and the workspace save controls.</summary>
        private void OnGUI()
        {
            if (state == null || data == null || openingPrefab)
                return;
            // Restore the selection when returning to Single Prefab.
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

        /// <summary>Draws the prefab picker, interaction tree, presets and Scene Setup.</summary>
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

        /// <summary>Rebuilds search, the catalog and the settings tree when their data changes.</summary>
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

        /// <summary>Draws the prefab picker above the collapsible panels.</summary>
        private void DrawSelection()
        {
            using EditorGUILayout.HorizontalScope row = new EditorGUILayout.HorizontalScope();
            using EditorGUI.DisabledScope locked = new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode);
            EditorGUI.BeginChangeCheck();
            GameObject requested = (GameObject)StudioFieldGUI.ObjectField(new GUIContent("Prefab", "Choose the object to configure."), state.Prefab, typeof(GameObject), false);
            if (EditorGUI.EndChangeCheck() && ObjectWorkspaceDrafts.SelectObject(state, requested, out status))
            {
                RestoreEditing();
                Refresh();
            }
            using (new EditorGUI.DisabledScope(state.Prefab == null))
                if (GUILayout.Button(new GUIContent("Open", "Open the selected prefab in Prefab Mode."), EditorStyles.miniButton, GUILayout.Width(48f)))
                {
                    OpenPrefab();
                    Refresh();
                }
        }

        /// <summary>Draws object identity, shared item state and master preset commands.</summary>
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

        /// <summary>Draws the interaction list and settings tree, with a preset column when enabled.</summary>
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

        /// <summary>Draws interaction search, the Add menu and pending component changes.</summary>
        /// <param name="height">Available column height.</param>
        private void DrawCatalog(float height)
        {
            if (!ObjectWorkspaceGUI.Foldout(state, "View.Interactions", "Interactions", "Choose an interaction on this object."))
                return;
            using StudioIndentScope indent = new StudioIndentScope();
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

        /// <summary>Draws the settings tree and the selected interaction's Remove button.</summary>
        /// <param name="height">Available column height.</param>
        private void DrawInteraction(float height)
        {
            ObjectInteraction feature = ObjectWorkspaceDrafts.Selected(state);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("Object Tree", EditorStyles.boldLabel);
                using (new EditorGUI.DisabledScope(!CanEdit || feature == null))
                    if (GUILayout.Button(new GUIContent("Remove", "Queue removal in Pending Changes."), EditorStyles.miniButton, GUILayout.Width(60f)))
                        ObjectStructureChanges.Remove(state, feature);
            }
            tree.Draw(state, height - 30f);
        }

        /// <summary>Opens the first interaction result or the first group matching a search token.</summary>
        /// <returns>True when an interaction or settings group was selected.</returns>
        private bool OpenSearchResult()
        {
            bool groupSearch = state.Navigation.Search.IndexOf("group:", StringComparison.OrdinalIgnoreCase) >= 0
                || state.Navigation.Search.IndexOf("setting:", StringComparison.OrdinalIgnoreCase) >= 0;
            foreach (ObjectInteraction feature in catalog.Visible)
            {
                if (!ObjectWorkspaceDrafts.Select(state, feature, out status))
                    continue;
                if (!groupSearch)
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

        /// <summary>Lists pending additions and removals for the current prefab.</summary>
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

        /// <summary>Offers interactions in the checked categories for the current prefab object.</summary>
        private void ShowAddMenu()
        {
            GameObject target = currentObject;
            ObjectWorkspaceTarget route = new ObjectWorkspaceTarget();
            route.Capture(target, 0);
            GenericMenu menu = new GenericMenu();
            foreach (ObjectInteractionCatalog.Entry entry in ObjectInteractionCatalog.Entries)
            {
                if ((state.Navigation.Filters & entry.Category) == 0)
                    continue;
                GUIContent label = new GUIContent(ObjectStudioNavigation.CategoryName(entry.Category) + "/" + entry.Name);
                if (entry.Type.IsDefined(typeof(DisallowMultipleComponent), true) && target.GetComponent(entry.Type) != null
                    || state.Structure.Exists(change => change.Add && change.TypeName == entry.Type.FullName
                        && change.Target.PrefabGuid == route.PrefabGuid && change.Target.ObjectPath == route.ObjectPath))
                    menu.AddDisabledItem(label);
                else
                    menu.AddItem(label, false, () => QueueAddition(target, entry.Type));
            }
            if (state.Navigation.Filters == ObjectStudioNavigation.Categories.Nothing)
                menu.AddDisabledItem(new GUIContent("Select a category first"));
            menu.ShowAsContext();
        }

        /// <summary>Queues an addition on the object that originally opened the menu.</summary>
        /// <param name="target">Original object in Prefab Mode.</param>
        /// <param name="type">Interaction type chosen in the menu.</param>
        private void QueueAddition(GameObject target, Type type)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            if (target == null || EditorUtility.IsPersistent(target))
                status = "Open the original object in Prefab Mode before adding an interaction.";
            else if (ObjectAuthoringSave.TryValidate(target, out status))
                ObjectStructureChanges.Add(state, target, type);
            Repaint();
        }

        /// <summary>Draws status, Pending Changes and the workspace save buttons.</summary>
        private void DrawFooter()
        {
            if (!string.IsNullOrEmpty(status))
                EditorGUILayout.LabelField(status, EditorStyles.wordWrappedMiniLabel);
            RefreshPending();
            // The review can resolve one draft. Apply and Discard here affect the whole session.
            GUILayout.FlexibleSpace();
            if (hasUnsavedChanges && StudioButton.Footer(new GUIContent("Review Pending Changes", "Review, apply or discard drafts one at a time.")))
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

        /// <summary>Updates the close prompt for scene edits, component changes and parked drafts.</summary>
        private void RefreshPending()
        {
            hasUnsavedChanges = state != null && (state.HasChanges || state.Structure.Count > 0
                || state.SavedDrafts.Exists(draft => draft.Changed && draft.Key != state.DraftKey));
            saveChangesMessage = "Apply or discard the unsaved Object Logic Studio session changes.";
        }

        /// <summary>Saves the workspace on close and keeps it open if a draft fails to save.</summary>
        public override void SaveChanges()
        {
            if (!ObjectPendingChanges.ApplyAll(state, out status))
            {
                Refresh();
                throw new InvalidOperationException(status);
            }
            base.SaveChanges();
        }

        /// <summary>Discards workspace edits and clears the parked drafts and component queue.</summary>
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
