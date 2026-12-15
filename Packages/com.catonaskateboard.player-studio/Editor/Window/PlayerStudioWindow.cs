using StudioGUI = CatOnASkateboard.StudioColors.Editor.StudioFieldGUI;
using CatOnASkateboard.StudioColors.Editor;
using System;
using UnityEditor;
using UnityEditor.EditorTools;
using UnityEngine;
using UnityEngine.UIElements;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Hosts Player Studio's preset drafts, Scene view and Quick Play.</summary>
    [EditorToolOwner(typeof(PlayerStudioSceneToolContext))]
    internal sealed class PlayerStudioWindow : SceneView
    {
        #region Serialized State

        [Header("Workspace")]
        [Tooltip("Player Studio drafts, saved comparison values and window settings.")]
        [SerializeField]
        private PlayerStudioState state = new PlayerStudioState();

        #endregion

        #region Window State

        private static readonly GUIContent playerLabel = new GUIContent("Scene Player", "Choose a scene player to open its master and frame it in the preview.");
        private static readonly Color draftColor = new Color(1f, 0.72f, 0.2f);
        private static readonly Color appliedColor = new Color(0.2f, 0.85f, 1f, 1f);
        private PlayerStudioWorkspace workspace;
        private PlayerWorkspaceRecovery recovery;
        private PlayerSynchronizationPrompt synchronization;
        private PlayerWorkspaceStore.Snapshot beforePlay;
        private Func<StudioPresetContext>[] exchangeContexts;
        private bool shutdownSaved;
        private PlayerQuickPlayView quickPlayView;
        private PlayerPreviewNavigation navigation;
        private string operationWarning = string.Empty;

        #endregion

        #region Properties

        /// <summary>Scene player selected for preview and editing.</summary>
        internal PlayerHost PreviewHost => state.PreviewHost;

        /// <summary>Whether a preset or scene draft has edits.</summary>
        private bool HasPendingChanges => state.HasChanges;

        #endregion

        #region Methods

        #region Window Lifecycle

        /// <summary>Opens Player Studio and loads defaults into an empty workspace.</summary>
        [MenuItem("Tools/Player Studio")]
        private static void Open()
        {
            // Reuse the current window so its draft and camera stay in place.
            PlayerMasterPreset defaults = PlayerDefaultAssets.Ensure();
            PlayerStudioWindow window = GetWindow<PlayerStudioWindow>("Player Studio");
            if (defaults != null && window.state.Selection.Master == null && window.state.Body.Source == null
                && !window.HasPendingChanges && !(window.recovery?.IsBlocked ?? false))
            {
                window.state.Selection.TrySelect(PlayerStudioSourceMode.Master, defaults, null, window.state.Body, out window.operationWarning);
                window.RefreshSession();
            }
            window.synchronization?.Schedule();
        }
        /// <summary>Restores the workspace and registers the Editor events that keep it current.</summary>
        public override void OnEnable()
        {
            // Build Unity's Scene view before adding Player Studio controls.
            base.OnEnable();
            exchangeContexts = new Func<StudioPresetContext>[6];
            for (int index = 0; index < exchangeContexts.Length; index++)
            {
                int module = index - 1;
                exchangeContexts[index] = () => PlayerExcelContext.Create(state, this, module);
            }
            shutdownSaved = false;
            titleContent = new GUIContent("Player Studio");
            minSize = new Vector2(360f, 400f);
            overlayCanvas.overlaysEnabled = false;
            cameraSettings.easingEnabled = true;
            cameraSettings.accelerationEnabled = false;
            saveChangesMessage = "Apply the pending preset and Transform changes before closing Player Studio?";
            recovery = new PlayerWorkspaceRecovery();
            if (!EditorApplication.isPlayingOrWillChangePlaymode)
                recovery.Load(this, ref state);
            RefreshSession();
            synchronization = new PlayerSynchronizationPrompt(this, () => state, ApplyDraft, warning =>
            {
                operationWarning = warning;
                UpdateActions();
                Repaint();
            });
            synchronization.Schedule();

            // Refresh the drafts on Editor events. The view handles its own repaint timing.
            EditorApplication.quitting += SaveBeforeShutdown;
            Undo.undoRedoPerformed += HandleUndoRedo;
            EditorApplication.playModeStateChanged += HandlePlayModeChanged;
            EditorApplication.projectChanged += RefreshSession;
            SceneView.duringSceneGui += DrawSceneDraft;
            EditorApplication.hierarchyChanged += HandleHierarchyChanged;
            quickPlayView = new PlayerQuickPlayView(this);
        }

        /// <summary>Builds the panels around the Scene view and restores the saved layout.</summary>
        private void CreateGUI()
        {
            // Reattach navigation when Unity rebuilds the window controls.
            workspace = new PlayerStudioWorkspace(rootVisualElement, DrawControls, DrawTransformControls, ApplyDraft, DiscardChanges,
                TogglePreview, FramePlayer, EditTransform, ToggleModules, TogglePlacement, LoadDefaults, UseSelectedPlayer,
                CreateDefaultPlayer, ToggleQuickPlay, () => synchronization?.StagePresets(),
                state.ModulesOpen, state.PreviewOpen, () => quickPlayView?.Draw());
            recovery?.RestoreLayout(workspace);
            navigation?.Dispose();
            navigation = new PlayerPreviewNavigation(this, rootVisualElement.Q<UnityEngine.UIElements.IMGUIContainer>("player-scene-viewport"));
            UpdateActions();
        }

        /// <summary>Saves the draft and releases callbacks, preview resources and preset copies.</summary>
        public override void OnDisable()
        {
            // Save in Edit Mode before the window or its scene references are released.
            if (!EditorApplication.isPlayingOrWillChangePlaymode)
                SaveWorkspace();
            synchronization?.Dispose();
            EditorApplication.quitting -= SaveBeforeShutdown;
            Undo.undoRedoPerformed -= HandleUndoRedo;
            EditorApplication.playModeStateChanged -= HandlePlayModeChanged;
            EditorApplication.projectChanged -= RefreshSession;
            SceneView.duringSceneGui -= DrawSceneDraft;
            EditorApplication.hierarchyChanged -= HandleHierarchyChanged;
            quickPlayView?.Dispose();
            navigation?.Dispose();
            quickPlayView = null;
            state.Input.Dispose();
            state.Camera.Dispose();
            state.Tools.Dispose();
            workspace = null;
            base.OnDisable();
        }

        #endregion

        #region Controls

        /// <summary>Shows the player and preset pickers, master slots and module fields.</summary>
        private void DrawControls()
        {
            // Recovery takes over these controls until the saved workspace can be loaded or discarded.
            if (recovery != null && recovery.Draw(this, ref state))
                return;
            bool isPlaying = EditorApplication.isPlayingOrWillChangePlaymode;
            using (new EditorGUI.DisabledScope(isPlaying || HasPendingChanges))
            {
                PlayerHost requestedHost = (PlayerHost)StudioGUI.ObjectField(playerLabel, state.PreviewHost, typeof(PlayerHost), true);
                if (requestedHost != state.PreviewHost)
                    TryUsePlayer(requestedHost);

                if (PlayerStudioSourceView.Draw(state.Selection, out PlayerStudioSourceMode mode, out PlayerMasterPreset master, out PlayerBodyPreset body)
                    && state.Selection.TrySelect(mode, master, body, state.Body, out operationWarning))
                {
                    RefreshModules();
                    Undo.ClearUndo(this);
                    UpdateActions();
                }
            }

            DrawExcel(state.Selection.Master, -1);

            // Show the Body draft's source while there is no replacement slot pending.
            if (state.Selection.Mode == PlayerStudioSourceMode.Master && (state.Selection.Master != null || state.Selection.HasChanges(state.Body)))
            {
                using (new EditorGUI.DisabledScope(isPlaying))
                    if (PlayerMasterDraftView.Draw(state.Selection.MasterSession, this))
                        HandleDraftChanged();

                if (!state.Selection.MasterSession.HasChanges)
                    PlayerStudioSourceView.DrawTarget(state.Body);
            }

            // The open tab edits its own draft and uses the same Apply footer.
            if (state.Modules.Draw(state, this,
                isPlaying))
                HandleDraftChanged();
        }

        /// <summary>Shows player placement and draft Transform fields above the preview.</summary>
        private void DrawTransformControls()
        {
            bool isPlaying = EditorApplication.isPlayingOrWillChangePlaymode;
            if (state.PlacementOpen)
            {
                // Place players from saved presets while the current session is clean.
                using (new EditorGUI.DisabledScope(isPlaying || HasPendingChanges))
                    if (state.Placement.Draw(state.Selection.Master, out PlayerHost createdHost, out string warning))
                    {
                        operationWarning = warning;
                        if (createdHost != null)
                            TryUsePlayer(createdHost);
                    }
            }

            // Edits here update the same pose as the preview handles.
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (state.TransformView.Draw(state.Transform, this))
                    HandleDraftChanged();
            }
        }

        /// <summary>Shows Excel actions for the preset opened by the module draft.</summary>
        /// <param name="selected">Preset currently displayed by the selector.</param>
        /// <param name="module">Tab index, or -1 for the master.</param>
        internal void DrawExcel(ScriptableObject selected, int module)
        {
            // Disable Excel actions when the picker shows a different preset from the open draft.
            using EditorGUI.DisabledScope unavailable = new EditorGUI.DisabledScope(selected != PlayerExcelContext.Source(state, module));
            StudioPresetActions.Draw(selected, exchangeContexts[module + 1]);
        }

        /// <summary>Refreshes session actions after edits, Undo, selection or mode transitions.</summary>
        private void UpdateActions()
        {
            PlayerStudioStatus.Update(state, workspace, recovery?.IsBlocked ?? false,
                operationWarning);
        }

        #endregion

        #region Scene Preview

        /// <summary>Opens a scene player's master and frames the player when no edits are pending.</summary>
        /// <param name="host">Existing scene player to edit.</param>
        private void TryUsePlayer(PlayerHost host)
        {
            // Keep the current player until pending edits have been handled.
            if (HasPendingChanges)
                operationWarning = "Apply or discard the current session before choosing another player.";
            // Use a scene instance with a master, since the preview needs a scene pose.
            else if (host == null || EditorUtility.IsPersistent(host) || !host.gameObject.scene.IsValid() || host.MasterPreset == null)
                operationWarning = "Choose a scene Player Host with an assigned master.";
            else if (state.Selection.TrySelect(PlayerStudioSourceMode.Master, host.MasterPreset, null, state.Body, out operationWarning))
            {
                // Open the new player as the source for module and pose editing.
                state.PreviewHost = host;
                RefreshModules();
                state.Transform.Open(host);
                state.Placement.UseScene(host.gameObject.scene.path);
                Undo.ClearUndo(this);
                FramePlayer();
                synchronization?.Schedule();
            }
            UpdateActions();
        }

        /// <summary>Loads the default master or queues its module slots for the selected player.</summary>
        private void LoadDefaults()
        {
            if (PlayerStudioCommands.TryLoadDefaults(state, this, out operationWarning))
            {
                RefreshModules();
                HandleDraftChanged();
            }
            UpdateActions();
        }

        /// <summary>Finds the player containing the current Hierarchy selection and tries to open it.</summary>
        private void UseSelectedPlayer()
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode)
                TryUsePlayer(Selection.activeGameObject != null ? Selection.activeGameObject.GetComponentInParent<PlayerHost>() : null);
        }

        /// <summary>Asks where to save a default player prefab, then opens the placed player.</summary>
        private void CreateDefaultPlayer()
        {
            // Keep the existing editing session until its draft is resolved.
            if (EditorApplication.isPlayingOrWillChangePlaymode || HasPendingChanges)
                operationWarning = "Apply or discard the current session in Edit mode before creating another player.";
            else if (PlayerDefaultCreation.Prompt(state.PreviewHost != null ? state.PreviewHost.gameObject.scene
                : UnityEngine.SceneManagement.SceneManager.GetActiveScene(), out PlayerHost host, out operationWarning))
                TryUsePlayer(host);
            UpdateActions();
        }

        /// <summary>Shows or hides the module pane.</summary>
        private void ToggleModules()
        {
            state.ModulesOpen = !state.ModulesOpen;
            workspace.SetModulesVisible(state.ModulesOpen);
        }

        /// <summary>Shows or hides the player placement controls.</summary>
        private void TogglePlacement()
        {
            state.PlacementOpen = !state.PlacementOpen;
            Repaint();
        }

        /// <summary>Shows or hides the scene preview pane.</summary>
        private void TogglePreview()
        {
            state.PreviewOpen = !state.PreviewOpen;
            workspace.SetPreviewVisible(state.PreviewOpen);
            Repaint();
        }

        /// <summary>Shows the preview and toggles the selected player's Transform draft controls.</summary>
        private void EditTransform()
        {
            // Transform editing needs a scene player and Edit Mode.
            if (EditorApplication.isPlayingOrWillChangePlaymode || state.PreviewHost == null)
            {
                operationWarning = "Choose a loaded Scene Player in Edit mode before editing its Transform.";
                UpdateActions();
                return;
            }

            if (!state.Transform.HasChanges)
                state.Transform.Open(state.PreviewHost);
            state.TransformView.Toggle();
            state.PreviewOpen = true;
            workspace.SetPreviewVisible(true);
            Focus();
            Repaint();
        }

        /// <summary>Handles player picking and edits to the Transform draft in the preview.</summary>
        internal void DrawTransformHandles()
        {
            if (!state.PreviewOpen)
                return;

            if (state.TransformView.Pick(state.PreviewHost, state.Transform))
                Repaint();
            if (state.TransformView.DrawHandles(state.Transform, this))
                HandleDraftChanged();
        }

        /// <summary>Fits the player renderers and the draft or saved capsule in the Scene view.</summary>
        private void FramePlayer()
        {
            // A scene player supplies the pose and renderer bounds.
            if (state.PreviewHost == null || state.PreviewHost.MasterPreset == null)
            {
                operationWarning = "Choose a Scene Player with an assigned master to frame.";
                UpdateActions();
                return;
            }

            PlayerBodySettings settings;
            bool hasSettings = MatchesPreviewHost()
                ? PlayerStudioStatus.TryGetPreviewSettings(state, out settings, out operationWarning)
                : state.PreviewHost.MasterPreset.TryGetBodySettings(out settings, out operationWarning);
            if (!hasSettings)
                return;

            // A valid capsule can frame a player even when it has no renderer.
            if (!state.Transform.TryValidateNumbers(out operationWarning))
                return;

            // Start with bounds large enough for a rotated or scaled capsule, then include visible renderers.
            Vector3 worldScale = state.Transform.WorldMatrix.lossyScale;
            float extent = Mathf.Max(Mathf.Abs(worldScale.x), Mathf.Abs(worldScale.y), Mathf.Abs(worldScale.z));
            Bounds bounds = new Bounds(state.Transform.WorldMatrix.MultiplyPoint3x4(settings.Center), Vector3.one * settings.Height * extent);
            foreach (Renderer renderer in state.PreviewHost.GetComponentsInChildren<Renderer>(true))
                if (renderer.enabled && renderer.gameObject.activeInHierarchy)
                    bounds.Encapsulate(renderer.bounds);
            Frame(bounds, true);
            Repaint();
        }

        /// <summary>Draws the selected player's capsule in the Player Studio Scene view.</summary>
        /// <param name="view">Scene view being drawn.</param>
        private void DrawSceneDraft(SceneView view)
        {
            // Draw the outline only in this preview and only during repaint.
            if (view != this || !state.PreviewOpen || Event.current.type != EventType.Repaint
                || state.PreviewHost == null || state.PreviewHost.MasterPreset == null)
                return;

            bool hasDraft = state.Transform.HasChanges || (MatchesPreviewHost() && state.Selection.HasChanges(state.Body));
            if (!hasDraft && !state.PreviewHost.DrawBodyGizmo)
                return;

            // Use the draft pose and use draft dimensions only when the edited preset matches this player.
            PlayerBodySettings settings;
            bool isValid = MatchesPreviewHost() ? PlayerStudioStatus.TryGetPreviewSettings(state, out settings, out _)
                : state.PreviewHost.MasterPreset.TryGetBodySettings(out settings, out _);
            if (isValid && state.Transform.TryValidateNumbers(out _))
                PlayerBodyWireGizmo.Draw(state.Transform.WorldMatrix, settings, hasDraft ? draftColor : appliedColor);
        }
        /// <summary>Checks whether the preview player uses the master or Body currently open for editing.</summary>
        /// <returns>True when the preset draft belongs to the preview player.</returns>
        private bool MatchesPreviewHost()
        {
            return state.PreviewHost != null && state.PreviewHost.MasterPreset != null && (state.Selection.Mode == PlayerStudioSourceMode.Master
                ? state.PreviewHost.MasterPreset == state.Selection.Master : state.PreviewHost.MasterPreset.BodyPreset == state.Body.Source);
        }

        #endregion

        #region Session Actions

        /// <summary>Starts a test from the current drafts or stops the running Quick Play session.</summary>
        private void ToggleQuickPlay()
        {
            if (PlayerQuickPlay.IsActive)
                PlayerQuickPlay.Stop();
            else if (!(recovery?.IsBlocked ?? false))
            {
                SaveWorkspace();
                PlayerQuickPlay.TryStart(state, out operationWarning);
            }
            UpdateActions();
        }

        /// <summary>Clears the last command warning and refreshes the footer and preview after a draft edit.</summary>
        internal void HandleDraftChanged()
        {
            operationWarning = string.Empty;
            hasUnsavedChanges = false;
            UpdateActions();
            Repaint();
        }

        /// <summary>Checks and applies all pending preset and scene edits together.</summary>
        private void ApplyDraft()
        {
            // Stage and check the resulting preset setup before saving scene changes.
            using PlayerPresetBatch changes = new PlayerPresetBatch();
            if ((recovery?.IsBlocked ?? false) || !changes.TryPrepare(state, out operationWarning)
                || state.Selection.Master != null && !changes.TryValidate(state.Selection.Master, out operationWarning))
            {
                UpdateActions();
                return;
            }

            // Save the checked drafts together and reload their values on success.
            if (!PlayerPresetSaveUtility.TrySaveBatch(changes, state.Transform, state.CameraScene, out operationWarning))
            {
                UpdateActions();
                return;
            }

            ReloadAppliedState();
            base.SaveChanges();
            UpdateActions();
            Repaint();
        }

        /// <summary>Runs Apply for Unity's save callback and keeps the window open if it fails.</summary>
        public override void SaveChanges()
        {
            // Unity uses an exception to cancel an unsuccessful close-save.
            ApplyDraft();
            if (HasPendingChanges)
                throw new InvalidOperationException(operationWarning);
        }

        /// <summary>Discards the pending edits and reloads the scene and preset values.</summary>
        public override void DiscardChanges()
        {
            ReloadAppliedState();
            base.DiscardChanges();
            UpdateActions();
            Repaint();
        }

        /// <summary>Reloads all drafts after Apply or Discard and clears the window's draft Undo records.</summary>
        private void ReloadAppliedState()
        {
            state.Selection.Discard(state.Body, out operationWarning);
            state.Locomotion.Discard();
            state.Input.Discard();
            state.Camera.Discard();
            state.Tools.Discard();
            state.CameraScene.Discard();
            RefreshModules();
            state.Transform.Discard();
            Undo.ClearUndo(this);
        }

        #endregion

        #region Editor Events

        /// <summary>Saves the workspace so pending edits can reopen with the window.</summary>
        private void SaveWorkspace()
        {
            if (!shutdownSaved)
                recovery?.Save(state, this, workspace);
        }


        /// <summary>Writes the workspace while scene references are still available at Editor shutdown.</summary>
        private void SaveBeforeShutdown()
        {
            // Mark this write so OnDisable keeps the snapshot taken before teardown.
            SaveWorkspace();
            shutdownSaved = true;
        }

        /// <summary>Refreshes clean sessions while retaining pending drafts and their target.</summary>
        private void RefreshSession()
        {
            // Reload clean draft values in Edit Mode when recovery has finished.
            if (!EditorApplication.isPlayingOrWillChangePlaymode && !(recovery?.IsBlocked ?? false))
            {
                PlayerBodyPreset previousSource = state.Body.Source;
                state.Selection.Refresh(state.Body, out operationWarning);
                RefreshModules();
                if (previousSource != state.Body.Source && !state.HasChanges)
                    Undo.ClearUndo(this);

                if (!state.Transform.HasChanges)
                    state.Transform.Open(state.PreviewHost);
            }

            hasUnsavedChanges = false;
            UpdateActions();
            Repaint();
        }

        /// <summary>Reloads clean module drafts and follows the selected player's camera when its slot is unchanged.</summary>
        private void RefreshModules()
        {
            // Each module keeps pending edits with the source that opened its draft.
            state.Locomotion.Refresh(state.Selection.Master);
            state.Input.Refresh(state.Selection.Master != null ? state.Selection.Master.InputPreset : null);
            state.Camera.Refresh(state.Selection.Master != null ? state.Selection.Master.CameraPreset : null);
            state.Tools.Refresh(state.Selection.Master != null ? state.Selection.Master.ToolsPreset : null);
            if (!state.Camera.HasChanges && !state.Selection.MasterSession.HasChanges)
                state.CameraScene.Refresh(state.Selection.Mode == PlayerStudioSourceMode.Master && state.PreviewHost != null
                    && state.PreviewHost.MasterPreset == state.Selection.Master ? state.PreviewHost : null);
        }

        /// <summary>Refreshes clean drafts and redraws after a Hierarchy change.</summary>
        private void HandleHierarchyChanged()
        {
            RefreshSession();
        }

        /// <summary>Refreshes Player Studio and the Scene views after Undo or Redo.</summary>
        private void HandleUndoRedo()
        {
            RefreshSession();
            SceneView.RepaintAll();
        }

        /// <summary>Saves the draft before Play Mode, restores it after Play and manages the test view.</summary>
        /// <param name="transition">Play Mode transition reported by Unity.</param>
        private void HandlePlayModeChanged(PlayModeStateChange transition)
        {
            // Save the workspace before Unity recreates scene objects.
            if (transition == PlayModeStateChange.ExitingEditMode)
            {
                SaveWorkspace();
                beforePlay = PlayerWorkspaceStore.Capture(state, this);
                state.Transform.CaptureSceneReferences();
            }
            else if (transition == PlayModeStateChange.EnteredEditMode)
            {
                if (beforePlay != null)
                    state = PlayerWorkspaceStore.Restore(beforePlay, out operationWarning);
                else
                    recovery?.Load(this, ref state);
                state.Transform.RestoreSceneReferences();
                state.PreviewHost = state.Transform.Source;
            }
            // Release the test view when gameplay stops, then reconnect callbacks for the next run.
            if (transition == PlayModeStateChange.ExitingPlayMode)
            {
                quickPlayView?.Dispose();
                quickPlayView = null;
            }
            if (transition == PlayModeStateChange.EnteredEditMode)
                quickPlayView = new PlayerQuickPlayView(this);
            if (transition == PlayModeStateChange.EnteredPlayMode && PlayerQuickPlay.IsActive)
            {
                state.PreviewOpen = true;
                workspace?.SetPreviewVisible(true);
                Focus();
            }
            RefreshSession();
        }

        #endregion

        #endregion
    }
}
