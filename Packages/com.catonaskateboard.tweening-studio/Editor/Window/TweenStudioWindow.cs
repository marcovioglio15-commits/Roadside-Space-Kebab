using System;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatOnASkateboard.TweeningStudio.Editor
{
    /// <summary>Authors reusable transform splines in independent 2D and 3D gyms.</summary>
    internal sealed partial class TweenStudioWindow : EditorWindow
    {
        #region Fields

        [Header("Workspace")]
        [Tooltip("Open preset and its pending changes.")]
        [SerializeField]
        private StudioAssetSession session = new StudioAssetSession();
        [Tooltip("Whether the XY workspace is open.")]
        [SerializeField]
        private bool planar;
        [Tooltip("Aligns the spline and drag handles to the center of a child renderer.")]
        [SerializeField]
        private bool useChildMeshCenter = true;
        [Tooltip("Prefab placements in the 3D gym.")]
        [SerializeField]
        private TweenGymContext spatialContext;
        [Tooltip("Prefab placements in the 2D gym.")]
        [SerializeField]
        private TweenGymContext planarContext;
        [Tooltip("Linked prefab object whose scene supplies visual context for the gym.")]
        [SerializeField]
        private GameObject sceneTarget;
        [Tooltip("Pending scene draft restored from an earlier version of Tweening Studio.")]
        [SerializeField]
        private TweenPreset sceneDraft;
        private const HideFlags sceneDraftFlags = HideFlags.HideInHierarchy | HideFlags.DontSave;

        private static readonly GUIContent[] modes =
        {
            new GUIContent("3D", "Use the perspective preview."),
            new GUIContent("2D", "Use the orthographic XY preview.")
        };
        private readonly TweenSceneHandles handles = new TweenSceneHandles();
        private readonly TweenGymEnvironment environment = new TweenGymEnvironment();
        private readonly TweenSettingsSplitter settingsSplitter = new TweenSettingsSplitter();
        private readonly TweenSavedPoseKeys savedPoseKeys = new TweenSavedPoseKeys();
        private TweenGymPreview spatialPreview;
        private TweenGymPreview planarPreview;
        private GameObject animatedPrefab;
        private bool animateSceneInstance;
        private Vector2 settingsScroll;
        private string warning = string.Empty;
        private string previewWarning = string.Empty;
        private int trackIndex;
        private int contextIndex = -1;
        private int contextUndoControl;
        private static readonly string[] panels = { "Spline", "Prefabs" };
        private static readonly string[] axisLabels = { "X", "Y", "XY", "Z", "XZ", "YZ", "XYZ" };
        private int panel;
        private bool playbackExpanded = true;
        private bool tracksExpanded = true;
        private bool trackSettingsExpanded;
        private bool selectionExpanded = true;
        private TweenSpline path;
        private bool playing;
        private bool reverse;
        private float time;
        private double lastUpdate;
        private double transportTime;
        private bool contextStale;
        private bool frameSubject;
        private bool draftStale;
        private bool sceneDirty;

        #endregion

        #region Properties

        /// <summary>Preset working copy used by all controls.</summary>
        internal TweenPreset Draft => sceneDraft != null ? sceneDraft : session.Draft as TweenPreset;
        /// <summary>Saved source accepted by the preset picker.</summary>
        private TweenPreset Source => session.Source as TweenPreset;
        /// <summary>Whether the current draft has pending asset edits or needs a first save.</summary>
        private bool HasPendingEdits => sceneDraft != null || session.HasChanges;
        /// <summary>Whether this window owns the editor input used by the preview.</summary>
        private bool OwnsPreviewInput => focusedWindow == this || focusedWindow == null && hasFocus;
        /// <summary>Gym for the current editing mode.</summary>
        private TweenGymPreview Preview => planar ? planarPreview : spatialPreview;
        /// <summary>Prefab placement for the current editing mode.</summary>
        private TweenGymContext Context => planar ? planarContext : spatialContext;
        /// <summary>Track selected in the binding panel.</summary>
        internal TweenTrack Track => Draft != null && Draft.Tracks != null && trackIndex >= 0 && trackIndex < Draft.Tracks.Length
            ? Draft.Tracks[trackIndex] : null;

        #endregion

        /// <summary>Selected pin location, including points originally saved as timing keys.</summary>
        internal float SelectedLocation { get; private set; } = -1f;
        /// <summary>Numbered position and pose points for the selected target.</summary>
        internal TweenEditorPoint[] EditorPoints { get; private set; } = Array.Empty<TweenEditorPoint>();
        /// <summary>Point whose stationary pose steps are expanded.</summary>
        internal int PosePoint { get; private set; } = -1;
        /// <summary>Whether the current right press is over a spline item that offers actions.</summary>
        internal bool PathMenuHit { get; set; }

        #region Methods

        #region Lifecycle

        /// <summary>Opens the tween editor from the Tools menu.</summary>
        [MenuItem("Tools/Tweening Studio")]
        private static void Open() => GetWindow<TweenStudioWindow>();

        /// <summary>Opens the standard preset workspace with a scene-backed gym.</summary>
        /// <param name="target">Selected object linked to a prefab in an open scene.</param>
        internal static void OpenSceneTarget(GameObject target)
        {
            foreach (TweenStudioWindow existing in Resources.FindObjectsOfTypeAll<TweenStudioWindow>())
            {
                if (existing.sceneTarget != target)
                    continue;
                existing.ReleasePreviews();
                existing.frameSubject = true;
                existing.contextStale = true;
                existing.Focus();
                existing.Repaint();
                return;
            }
            TweenStudioWindow window = CreateWindow<TweenStudioWindow>();
            window.sceneTarget = target;
            window.planar = SceneView.lastActiveSceneView != null && SceneView.lastActiveSceneView.in2DMode;
            window.frameSubject = true;
            window.Show();
            window.Focus();
        }

        /// <summary>Opens a Tween Preset from the Project window.</summary>
        /// <param name="id">Asset instance ID supplied by Unity.</param>
        /// <param name="line">Line supplied by Unity's asset open callback.</param>
        /// <returns>True when the selected asset is a tween preset.</returns>
        [OnOpenAsset]
        private static bool OpenAsset(EntityId id, int line)
        {
            if (EditorUtility.EntityIdToObject(id) is not TweenPreset preset)
                return false;
            GetWindow<TweenStudioWindow>().Select(preset);
            return true;
        }

        /// <summary>Restores the draft and registers updates and Undo.</summary>
        private void OnEnable()
        {
            titleContent = new GUIContent(string.Empty, EditorGUIUtility.ObjectContent(null, typeof(AnimationClip)).image, "Tweening Studio");
            minSize = new Vector2(640f, 470f);
            wantsMouseMove = true;
            environment.Restore();
            settingsSplitter.Restore();
            if (sceneDraft != null)
                sceneDraft.hideFlags = sceneDraftFlags;
            session.Restore();
            if (session.Source != null && Source == null || session.Draft != null && session.Draft is not TweenPreset)
            {
                session.Release();
                session = new StudioAssetSession();
            }
            spatialContext = spatialContext != null ? spatialContext : CreateContext();
            planarContext = planarContext != null ? planarContext : CreateContext();
            saveChangesMessage = "Apply the edits to this Tween Preset?";
            hasUnsavedChanges = HasPendingEdits;
            Undo.undoRedoPerformed += HandleUndo;
            StudioFieldMenu.Changed += HandleFieldEdit;
            EditorApplication.update += Tick;
            EditorApplication.projectChanged += RefreshPrefabMatches;
            EditorApplication.playModeStateChanged += PlayModeChanged;
            EditorSceneManager.sceneClosed += HandleSceneClosed;
            contextStale = true;
        }

        /// <summary>Retains the draft before releasing preview resources and callbacks.</summary>
        private void OnDisable()
        {
            settingsSplitter.Release();
            session.Retain();
            Undo.undoRedoPerformed -= HandleUndo;
            StudioFieldMenu.Changed -= HandleFieldEdit;
            EditorApplication.update -= Tick;
            EditorApplication.projectChanged -= RefreshPrefabMatches;
            EditorApplication.playModeStateChanged -= PlayModeChanged;
            EditorSceneManager.sceneClosed -= HandleSceneClosed;
            ReleasePreviews();
        }

        /// <summary>Releases temporary assets when the window closes.</summary>
        private void OnDestroy()
        {
            session.Release();
            if (sceneDraft != null)
                DestroyImmediate(sceneDraft);
            if (spatialContext != null)
                DestroyImmediate(spatialContext);
            if (planarContext != null)
                DestroyImmediate(planarContext);
        }

        /// <summary>Releases pointer capture when focus moves to another window.</summary>
        private void OnLostFocus()
        {
            settingsSplitter.Release();
            pathMenu.Clear();
            handles.Release();
            Preview?.Release();
        }

        /// <summary>Reloads the preview after Undo changes a track or context.</summary>
        private void HandleUndo()
        {
            ClearSelection();
            contextStale = true;
            Changed();
        }

        /// <summary>Refreshes automatic prefab binding when project assets change.</summary>
        private void RefreshPrefabMatches()
        {
            environment.InvalidateMatches();
            contextStale = true;
            Repaint();
        }

        /// <summary>Refreshes visual bindings after a path menu updates the gym draft.</summary>
        /// <param name="edited">Draft changed by the menu.</param>
        private void HandleFieldEdit(UnityEngine.Object edited)
        {
            if (edited == Context)
            {
                contextStale = true;
                Repaint();
            }
            else if (edited == Draft)
                Changed();
        }

        /// <summary>Releases preview scenes ahead of a Play Mode transition.</summary>
        /// <param name="change">Unity's current mode transition.</param>
        private void PlayModeChanged(PlayModeStateChange change)
        {
            if (change is PlayModeStateChange.ExitingEditMode or PlayModeStateChange.ExitingPlayMode)
            {
                playing = false;
                ReleasePreviews();
                contextStale = true;
            }
            Repaint();
        }

        /// <summary>Drops copied scene geometry when its source scene closes.</summary>
        /// <param name="closed">Scene that Unity closed.</param>
        private void HandleSceneClosed(Scene closed)
        {
            bool hasScenePreview = spatialPreview?.UsesScene == true || planarPreview?.UsesScene == true;
            if (sceneTarget != null ? sceneTarget.scene == closed : hasScenePreview)
                ClearSceneContext();
        }

        /// <summary>Returns the gym to its bundled environment while keeping the animated prefab and preset.</summary>
        private void ClearSceneContext()
        {
            if (Context.SubjectPrefab == null)
                Context.SubjectPrefab = animatedPrefab;
            sceneTarget = null;
            contextStale = frameSubject = true;
            Repaint();
        }

        /// <summary>Closes both cameras and their private preview scenes.</summary>
        private void ReleasePreviews()
        {
            spatialPreview?.Dispose();
            planarPreview?.Dispose();
            spatialPreview = planarPreview = null;
        }

        /// <summary>Creates an unsaved context for a viewport tab.</summary>
        /// <returns>Transient context with an empty prefab list.</returns>
        private static TweenGymContext CreateContext()
        {
            TweenGymContext context = CreateInstance<TweenGymContext>();
            context.hideFlags = HideFlags.HideAndDontSave;
            return context;
        }

        #endregion

        #region Window

        /// <summary>Draws workspace tabs, the preset bar, the viewport and pinned draft actions.</summary>
        private void OnGUI()
        {
            if (sceneDirty && GUIUtility.hotControl == 0)
                Changed();
            HandlePathMenu();
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                bool next = GUILayout.Toolbar(planar ? 1 : 0, modes, EditorStyles.toolbarButton, GUILayout.Width(108f)) == 1;
                GUILayout.FlexibleSpace();
                if (next != planar)
                {
                    Preview?.Release();
                    planar = next;
                    contextIndex = -1;
                    contextStale = true;
                }
            }
            DrawPresetBar();
            if (Preview == null || contextStale || draftStale || Preview.UsesScene && sceneTarget == null)
                RefreshPreview();
            float settingsWidth = settingsSplitter.Width(position.width);
            int splitterControl = GUIUtility.GetControlID(FocusType.Passive);
            using (new EditorGUILayout.HorizontalScope(GUILayout.ExpandHeight(true)))
            {
                DrawSettingsPane(settingsWidth);
                Rect divider = GUILayoutUtility.GetRect(TweenSettingsSplitter.HandleWidth, 0f,
                    GUILayout.Width(TweenSettingsSplitter.HandleWidth), GUILayout.ExpandHeight(true));
                if (settingsSplitter.Draw(divider, splitterControl, position.width))
                    Repaint();
                using (new EditorGUILayout.VerticalScope(GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true)))
                {
                    Transform target = panel == 1 ? Preview.Instance(contextIndex) : Preview.Target(Track?.Slot);
                    if (target == null)
                        target = Preview.Target(TweenPreset.Root);
                    using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
                        Preview.DrawNavigation(target, position.width - settingsWidth - TweenSettingsSplitter.HandleWidth);
                    Rect rect = GUILayoutUtility.GetRect(200f, 220f, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
                    PathMenuHit = false;
                    Preview.Draw(rect, target, DrawSceneHandles, OwnsPreviewInput, CanOpenPathMenu, editPlacement: panel == 1);
                    if (Event.current.type == EventType.Repaint && panel == 0 && EditorPoints.Length > 0
                        && Preview.Target(Track?.Slot) != null)
                        handles.DrawPinOverlay(Preview.ViewportRect);
                }
            }
            string message = warning.Length > 0 ? warning : previewWarning;
            if (message.Length > 0)
                EditorGUILayout.HelpBox(message, MessageType.Warning);
            DrawFooter();
            DrawPathMenu();
        }

        /// <summary>Fits the settings and their vertical scroll view between the window edge and divider.</summary>
        /// <param name="width">Width assigned to the pane in GUI points.</param>
        private void DrawSettingsPane(float width)
        {
            using EditorGUILayout.VerticalScope pane = new EditorGUILayout.VerticalScope(GUILayout.Width(width), GUILayout.ExpandHeight(true));
            int activePanel = GUILayout.Toolbar(panel, panels, EditorStyles.toolbarButton);
            if (activePanel != panel)
            {
                panel = activePanel;
                playing = false;
                Preview.Release();
                draftStale = true;
            }
            GUIStyle scrollbar = GUI.skin.verticalScrollbar;
            const float edgePadding = 6f;
            float contentWidth = width - scrollbar.fixedWidth - scrollbar.margin.horizontal - 2f * edgePadding;
            using EditorGUILayout.ScrollViewScope settings = new EditorGUILayout.ScrollViewScope(new Vector2(0f, settingsScroll.y),
                false, false, GUIStyle.none, scrollbar, GUIStyle.none, GUILayout.Width(width), GUILayout.ExpandHeight(true));
            settingsScroll = settings.scrollPosition;
            using EditorGUILayout.HorizontalScope padded = new EditorGUILayout.HorizontalScope();
            GUILayout.Space(edgePadding);
            using EditorGUILayout.VerticalScope content = new EditorGUILayout.VerticalScope(GUILayout.Width(contentWidth));
            using StudioFieldLayout.WidthScope fieldWidth = new StudioFieldLayout.WidthScope(contentWidth);
            GUILayout.Space(4f);
            contextStale |= environment.Draw(Context, sceneTarget, animatedPrefab, out bool clearScene);
            if (clearScene)
                ClearSceneContext();
            if (panel == 1)
            {
                if (TweenGymControls.Draw(Context, Draft, animatedPrefab != null || sceneTarget != null, ref contextIndex))
                    contextStale = true;
                Preview.DrawPlacementTools();
            }
            else if (Draft != null)
                DrawSplinePanel();
            else
                EditorGUILayout.LabelField("Select or create a preset to edit its spline.", EditorStyles.wordWrappedMiniLabel);
        }

        /// <summary>Reports whether the right press hit the focused spline preview.</summary>
        /// <returns>True when the pointer is over a compatible spline item.</returns>
        private bool CanOpenPathMenu() => PathMenuHit;

        /// <summary>Draws the asset picker and preset creation actions.</summary>
        private void DrawPresetBar()
        {
            using EditorGUILayout.HorizontalScope row = new EditorGUILayout.HorizontalScope();
            if (sceneDraft != null)
                EditorGUILayout.LabelField(new GUIContent("Unsaved Draft"), new GUIContent(sceneDraft.name,
                    "Created for this scene object. Apply saves it as a Tween Preset asset."));
            else
            {
                EditorGUI.BeginChangeCheck();
                UnityEngine.Object requested = StudioFieldGUI.ObjectField(new GUIContent("Preset", "Tween asset to open."),
                    Source, typeof(TweenPreset), false);
                if (EditorGUI.EndChangeCheck())
                    SelectPresetObject(requested);
            }
            using EditorGUI.DisabledScope locked = new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode);
            using (new EditorGUI.DisabledScope(HasPendingEdits))
                if (GUILayout.Button(new GUIContent("New", "Create a Tween Preset with a spline."), GUILayout.Width(64f)))
                    CreatePreset(false);
            using (new EditorGUI.DisabledScope(Source == null || HasPendingEdits))
                if (GUILayout.Button(new GUIContent("Duplicate", "Save a copy of the current preset."), GUILayout.Width(84f)))
                    CreatePreset(true);
        }

        /// <summary>Keeps the shared draft actions visible below the viewport.</summary>
        private void DrawFooter()
        {
            using StudioButton.RowScope row = new StudioButton.RowScope();
            using (new EditorGUI.DisabledScope(!HasPendingEdits || EditorApplication.isPlayingOrWillChangePlaymode))
                if (StudioButton.Footer(new GUIContent("Apply", "Validate and save the current tween draft.")))
                    SaveChanges();
            using (new EditorGUI.DisabledScope(!HasPendingEdits))
                if (StudioButton.Footer(new GUIContent("Discard", "Reload the saved tween.")))
                    DiscardChanges();
        }

        /// <summary>Shows transport, track settings and the selected spline point.</summary>
        private void DrawSplinePanel()
        {
            playbackExpanded = EditorGUILayout.Foldout(playbackExpanded, "Playback", true);
            if (playbackExpanded)
            {
                using EditorGUI.IndentLevelScope indent = new EditorGUI.IndentLevelScope();
                DrawTransport();
                DrawDuration();
                using SerializedObject playback = new SerializedObject(Draft);
                StudioFields.Draw(playback, "Loop", "Clock");
                if (playback.ApplyModifiedProperties())
                    Changed();
            }

            GUILayout.Space(4f);
            tracksExpanded = EditorGUILayout.Foldout(tracksExpanded, "Transform Tracks", true);
            if (tracksExpanded)
            {
                using EditorGUI.IndentLevelScope indent = new EditorGUI.IndentLevelScope();
                TweenTrackControls.Draw(this, trackIndex);
                trackSettingsExpanded = EditorGUILayout.Foldout(trackSettingsExpanded, "Track Settings", true);
                if (trackSettingsExpanded)
                {
                    using EditorGUI.IndentLevelScope trackIndent = new EditorGUI.IndentLevelScope();
                    TweenTrackControls.DrawActions(this, Preview.Target(TweenPreset.Root), trackIndex);
                    DrawTrackSettings();
                }
            }

            GUILayout.Space(4f);
            if (EditorPoints.Length > 0)
            {
                int selected = Array.FindIndex(EditorPoints, IsSelected);
                string kind = selected >= 0 && !EditorPoints[selected].HasPosition ? "Pose Point" : "Spline Point";
                string section = selected >= 0 ? $"{kind} {selected + 1}" : "Points";
                selectionExpanded = EditorGUILayout.Foldout(selectionExpanded, section, true);
                if (!selectionExpanded)
                    return;
                using EditorGUI.IndentLevelScope indent = new EditorGUI.IndentLevelScope();
                if (selected >= 0)
                    DrawSelectedPoint(EditorPoints[selected]);
                else
                    EditorGUILayout.LabelField("Drag a numbered pin to move it. Select a dot to edit its curve.", EditorStyles.wordWrappedMiniLabel);
            }
        }

        /// <summary>Shows settings for the selected target track.</summary>
        private void DrawTrackSettings()
        {
            if (Track is { Channel: TweenChannel.Position })
            {
                using SerializedObject data = new SerializedObject(Draft);
                SerializedProperty property = data.FindProperty("Tracks").GetArrayElementAtIndex(trackIndex);
                SerializedProperty stationary = property.FindPropertyRelative(nameof(TweenTrack.PoseOnly));
                if (Track.Spline?.Points is { Length: 1 })
                    stationary.boolValue = !EditorGUILayout.ToggleLeft(new GUIContent("Animate Position",
                        "Let this track write position. Disable it for rotation or scale without affecting position."), !stationary.boolValue);
                if (!stationary.boolValue)
                {
                    StudioFields.Draw(property, "Space", "Relative");
                    DrawAxes(property.FindPropertyRelative(nameof(TweenTrack.Axes)), Track.EnabledAxes);
                    if (Track.Slot != TweenPreset.Root && Preview.Pose(Track.Slot).HasMeshCenter)
                        useChildMeshCenter = EditorGUILayout.Toggle(new GUIContent("Mesh Center",
                            "Align the spline and gizmos to this child's renderer. Clear to edit at its Transform pivot."), useChildMeshCenter);
                    if (Track.HasSpline)
                        StudioFields.Draw(property.FindPropertyRelative(nameof(TweenTrack.Spline)), nameof(TweenSpline.Start));
                }
                if (data.ApplyModifiedProperties())
                    Changed();
            }
            if (Track == null)
                return;
            if (path?.Points.Length == 1 && StudioFields.Button("Extend Path", "Add a movable endpoint to this single-pose preset."))
                ExtendPath(path);
            if (path == null && Track.Channel != TweenChannel.Position && StudioFields.Button("Add Spline", "Add a position spline to this target."))
                AddTrack(Track.Slot, true);
            string slot = Track.Slot;
            if (Array.Exists(Draft.Tracks, track => track != null && track.Slot != slot)
                && StudioFields.Button("Remove Track", "Remove this target's spline and its pose keys."))
            {
                Undo.RegisterCompleteObjectUndo(Draft, "Remove tween track");
                Draft.Tracks = Array.FindAll(Draft.Tracks, track => track != null && track.Slot != slot);
                SelectTrack(0);
                Changed();
            }
        }

        /// <summary>Offers only the nonempty combinations of the three position axes.</summary>
        /// <param name="property">Serialized axis mask in the draft.</param>
        /// <param name="axes">Axes interpreted by playback.</param>
        private static void DrawAxes(SerializedProperty property, TweenAxes axes)
        {
            int current = axes >= TweenAxes.X && axes <= TweenAxes.XYZ ? (int)axes - 1 : -1;
            int selected = StudioFieldGUI.Popup(new GUIContent("Axes", property.tooltip), current, axisLabels);
            if (selected >= 0 && selected != current)
                property.intValue = selected + 1;
        }

        /// <summary>Scales every track's clock when the entire animation is resized.</summary>
        private void DrawDuration()
        {
            EditorGUI.BeginChangeCheck();
            float duration = StudioFieldGUI.FloatField(new GUIContent("Animation Duration (s)",
                "Scale arrivals, waits and stationary pose steps together."), Draft.Duration, 0f, Mathf.Max(120f, Draft.Duration));
            if (!EditorGUI.EndChangeCheck() || duration == Draft.Duration)
                return;
            float oldDuration = Draft.Duration;
            if (!TweenDurationEdit.CanResize(Draft, duration, out warning))
            {
                Repaint();
                return;
            }
            Undo.RegisterCompleteObjectUndo(Draft, "Resize tween duration");
            TweenDurationEdit.Resize(Draft, duration);
            Seek(oldDuration > 0f ? duration * (time / oldDuration) : 0f);
            Changed();
        }

        /// <summary>Shows the chosen track and brings its handles into the preview.</summary>
        /// <param name="index">Index selected in the track picker.</param>
        internal void SelectTrack(int index)
        {
            trackIndex = index;
            ClearSelection();
            draftStale = true;
            path = Track?.Channel == TweenChannel.Position ? TweenSplineEditing.FromTrack(Track) : null;
            EditorPoints = TweenEditorPoint.Collect(Draft, Track, path);
        }

        /// <summary>Assigns the target chosen from the hierarchy to the current track.</summary>
        /// <param name="index">Track open when the menu was shown.</param>
        /// <param name="slot">Saved binding for the selected target.</param>
        internal void SetTrackTarget(int index, string slot)
        {
            TweenTrack current = Track;
            if (index != trackIndex || current == null || current.Slot == slot)
                return;
            if (Array.Exists(Draft.Tracks, other => other?.Slot == slot))
            {
                warning = "This target already has a track.";
                Repaint();
                return;
            }
            Undo.RecordObject(Draft, "Change tween target");
            string previousSlot = current.Slot;
            foreach (TweenTrack track in Draft.Tracks)
                if (track != null && track.Slot == previousSlot)
                    track.Slot = slot;
            Changed();
        }

        /// <summary>Creates a transform spline for a hierarchy target.</summary>
        /// <param name="slot">Target chosen in the hierarchy.</param>
        /// <param name="addSplineToLegacy">Allows adding a spline to a target with saved pose channels.</param>
        internal void AddTrack(string slot, bool addSplineToLegacy = false)
        {
            if (Draft == null)
                return;
            if (Array.Exists(Draft.Tracks, track => track != null && track.Slot == slot
                && (!addSplineToLegacy || track.Channel == TweenChannel.Position)))
            {
                warning = "Choose the existing track for this target.";
                Repaint();
                return;
            }
            Undo.RegisterCompleteObjectUndo(Draft, "Add tween track");
            TweenTrack track = TweenSplineEditing.Create(planar, slot, Draft.Duration);
            if (addSplineToLegacy || Draft.Duration <= 0f)
                track.Spline = TweenSplineEditing.FromTrack(new TweenTrack { Keys = new[] { new TweenKey() } });
            trackIndex = Draft.Tracks.Length;
            Array.Resize(ref Draft.Tracks, trackIndex + 1);
            Draft.Tracks[trackIndex] = track;
            SelectTrack(trackIndex);
            Changed();
        }

        /// <summary>Directs viewport input to the spline or current prefab placement.</summary>
        /// <param name="tool">Placement tool index.</param>
        private void DrawSceneHandles(int tool)
        {
            if (panel == 1)
            {
                DrawContextHandle(tool);
                return;
            }
            TweenTrack track = Track;
            if (EditorPoints.Length == 0 || Preview.Target(track?.Slot) is not Transform target)
                return;
            bool editable = (OwnsPreviewInput || Event.current.isMouse || Event.current.type == EventType.Layout)
                && !playing && !Preview.Navigating;
            bool meshCenter = useChildMeshCenter && track.Slot != TweenPreset.Root;
            handles.Draw(this, track, path, target, Preview.Pose(track.Slot), Preview.ViewportRect.size, meshCenter, planar, editable, Preview.ContextClick);
        }

        /// <summary>Moves the selected prop without changing any animation track.</summary>
        /// <param name="tool">Move, Rotate, Scale or Hand.</param>
        private void DrawContextHandle(int tool)
        {
            if (GUIUtility.hotControl == 0)
                contextUndoControl = 0;
            if (!OwnsPreviewInput || Preview.Navigating)
                return;
            Transform selected = Preview.Instance(contextIndex);
            if (selected == null || tool == 3 || contextIndex >= Context.Objects.Length || Context.Objects[contextIndex] == null)
            {
                contextIndex = Preview.PickInstance(contextIndex);
                return;
            }
            TweenGymObject entry = Context.Objects[contextIndex];
            EditorGUI.BeginChangeCheck();
            Vector3 position = entry.Position;
            Vector3 rotation = entry.Rotation;
            Vector3 scale = entry.Scale;
            switch (tool)
            {
                case 0:
                    position = TweenSceneHandles.MoveHandle(position, position, Matrix4x4.identity, planar ? TweenAxes.XY : TweenAxes.XYZ);
                    break;
                case 1:
                    rotation = Handles.RotationHandle(Quaternion.Euler(rotation), position).eulerAngles;
                    break;
                case 2:
                    scale = Handles.ScaleHandle(scale, position, Quaternion.Euler(rotation), HandleUtility.GetHandleSize(position));
                    break;
            }
            if (!EditorGUI.EndChangeCheck())
            {
                contextIndex = Preview.PickInstance(contextIndex);
                return;
            }
            if (contextUndoControl == 0)
            {
                Undo.RegisterCompleteObjectUndo(Context, "Move preview prefab");
                contextUndoControl = GUIUtility.hotControl;
            }
            entry.Position = planar ? new Vector3(position.x, position.y, entry.Position.z) : position;
            entry.Rotation = planar ? new Vector3(entry.Rotation.x, entry.Rotation.y, rotation.z) : rotation;
            entry.Scale = planar ? new Vector3(scale.x, scale.y, entry.Scale.z) : scale;
            Preview.Place(selected, entry);
            Repaint();
        }

        #endregion

        #region Playback

        /// <summary>Draws preview playback without a track timeline.</summary>
        private void DrawTransport()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(Draft.Duration <= 0f))
                    if (GUILayout.Button(new GUIContent(playing ? "Pause" : "Play", "Preview this tween."), GUILayout.Width(56f)))
                    {
                        playing = !playing;
                        if (playing && (!reverse && time >= Draft.Duration || reverse && time <= 0f))
                            time = reverse ? Draft.Duration : 0f;
                        transportTime = reverse ? Draft.Duration - time : time;
                    }
                if (GUILayout.Button(new GUIContent("Stop", "Return the preview to the start."), GUILayout.Width(52f)))
                    Seek(0f);
                bool next = GUILayout.Toggle(reverse, new GUIContent("Reverse", "Preview toward the start."));
                if (next != reverse)
                {
                    reverse = next;
                    transportTime = reverse ? Draft.Duration - time : time;
                }
            }
            if (Draft.Duration > 0f)
            {
                float requested = StudioFieldGUI.Slider(new GUIContent("Preview (s)", "Sample the animation in the gym."),
                    time, 0f, Draft.Duration);
                if (requested != time)
                    Seek(requested);
            }
        }

        /// <summary>Stops playback and samples a new time.</summary>
        /// <param name="requested">Time chosen by the user.</param>
        private void Seek(float requested)
        {
            playing = false;
            time = Mathf.Clamp(requested, 0f, Mathf.Max(0f, Draft.Duration));
            Preview?.Sample(time);
            Repaint();
        }

        /// <summary>Advances editor playback while sampling through the runtime evaluator.</summary>
        private void Tick()
        {
            double now = EditorApplication.timeSinceStartup;
            double delta = Math.Min(0.1d, now - lastUpdate);
            lastUpdate = now;
            bool focused = OwnsPreviewInput;
            if (!focused && Preview?.Navigating == true)
                Preview.Release();
            bool repaint = focused && Preview?.Tick() == true;
            if (playing && Draft != null && Preview != null)
            {
                float duration = Draft.Duration;
                transportTime += delta;
                if (duration <= 0f || Draft.Loop == TweenLoop.Once && transportTime >= duration)
                {
                    time = reverse ? 0f : Mathf.Max(0f, duration);
                    playing = false;
                }
                else
                {
                    double sample = Draft.Loop switch
                    {
                        TweenLoop.Loop => transportTime % duration,
                        TweenLoop.PingPong => duration - Math.Abs(transportTime % (2d * duration) - duration),
                        _ => transportTime
                    };
                    time = reverse ? duration - (float)sample : (float)sample;
                }
                Preview.Sample(time);
                repaint = true;
            }
            if (repaint)
                Repaint();
        }

        #endregion

        #region Assets

        /// <summary>Keeps the current preset when the object picker returns another asset type.</summary>
        /// <param name="value">Object returned by Unity's picker or drag and drop.</param>
        private void SelectPresetObject(UnityEngine.Object value)
        {
            if (value == null || value is TweenPreset)
                Select(value as TweenPreset);
            else
                warning = "Choose a Tween Preset asset.";
        }

        /// <summary>Opens a preset when the current asset session is clean.</summary>
        /// <param name="preset">Preset selected from the Project.</param>
        private void Select(TweenPreset preset)
        {
            if (sceneDraft != null)
            {
                warning = "Apply or Discard the current scene draft first.";
                return;
            }
            if (!session.Select(preset, out warning))
                return;
            trackIndex = 0;
            time = 0f;
            playing = false;
            ClearSelection();
            Changed();
        }

        /// <summary>Creates a preset asset at a location chosen by the user.</summary>
        /// <param name="duplicate">Whether to copy the selected source.</param>
        private void CreatePreset(bool duplicate)
        {
            if (HasPendingEdits || duplicate && Source == null)
            {
                warning = "Apply or Discard the current draft first.";
                return;
            }
            string path = EditorUtility.SaveFilePanelInProject("Save Tween Preset", "Tween", "asset", "Choose a project asset path.");
            if (string.IsNullOrEmpty(path))
                return;
            TweenPreset asset = duplicate ? Instantiate(Source) : CreateInstance<TweenPreset>();
            if (!duplicate)
                asset.Tracks = new[] { TweenSplineEditing.Create(planar, TweenPreset.Root, asset.Duration) };
            asset.hideFlags = HideFlags.None;
            AssetDatabase.CreateAsset(asset, AssetDatabase.GenerateUniqueAssetPath(path));
            AssetDatabase.SaveAssetIfDirty(asset);
            Select(asset);
        }

        /// <summary>Validates and writes the preset draft through the shared asset session.</summary>
        public override void SaveChanges()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || Draft == null || !Draft.TryValidate(out warning))
                return;
            if (sceneDraft != null)
            {
                string path = EditorUtility.SaveFilePanelInProject("Save Tween Preset", sceneDraft.name, "asset", "Choose a project asset path.");
                if (string.IsNullOrEmpty(path))
                    return;
                TweenPreset preset = Instantiate(sceneDraft);
                preset.hideFlags = HideFlags.None;
                AssetDatabase.CreateAsset(preset, AssetDatabase.GenerateUniqueAssetPath(path));
                AssetDatabase.SaveAssetIfDirty(preset);
                DestroyImmediate(sceneDraft);
                sceneDraft = null;
                Select(preset);
            }
            else if (!session.Save("Apply Tween Preset", out warning))
                return;
            base.SaveChanges();
            Changed();
        }

        /// <summary>Restores the saved asset and drops pending key and track edits.</summary>
        public override void DiscardChanges()
        {
            if (sceneDraft != null)
            {
                DestroyImmediate(sceneDraft);
                sceneDraft = null;
            }
            session.Discard();
            base.DiscardChanges();
            trackIndex = 0;
            ClearSelection();
            Changed();
        }

        /// <summary>Retains a changed draft and refreshes the evaluator.</summary>
        /// <param name="retain">Whether to write draft recovery now or after the drag releases its control.</param>
        private void Changed(bool retain = true)
        {
            warning = string.Empty;
            sceneDirty = !retain;
            hasUnsavedChanges = sceneDirty || HasPendingEdits;
            if (retain)
                session.Retain();
            draftStale = true;
            Repaint();
        }

        /// <summary>Refreshes the active gym and samples the current playhead.</summary>
        private void RefreshPreview()
        {
            bool usesScene = sceneTarget != null && sceneTarget.scene.IsValid() && sceneTarget.scene.isLoaded;
            if (Preview != null && Preview.UsesScene != usesScene)
                ReleasePreviews();
            if (Preview == null)
            {
                if (planar)
                    planarPreview = new TweenGymPreview(true, sceneTarget, environment.ExcludedLayers);
                else
                    spatialPreview = new TweenGymPreview(false, sceneTarget, environment.ExcludedLayers);
                contextStale = true;
            }
            GameObject requested = environment.Resolve(Context, usesScene ? sceneTarget : null, Draft, out bool useSceneInstance);
            if (animatedPrefab != requested || animateSceneInstance != useSceneInstance)
            {
                animatedPrefab = requested;
                animateSceneInstance = useSceneInstance;
                contextStale = frameSubject = true;
            }
            if (contextStale)
                Preview.Rebuild(Context, useSceneInstance ? null : requested, environment.ExcludedLayers);
            if (frameSubject)
            {
                Preview.Frame(Preview.Target(TweenPreset.Root));
                frameSubject = false;
            }
            if (Draft != null)
                time = Mathf.Clamp(time, 0f, Mathf.Max(0f, Draft.Duration));
            path = Track?.Channel == TweenChannel.Position ? TweenSplineEditing.FromTrack(Track) : null;
            EditorPoints = TweenEditorPoint.Collect(Draft, Track, path);
            Preview.Refresh(panel == 0 ? Draft : null, time, out previewWarning);
            contextStale = draftStale = false;
        }

        #endregion

        #endregion
    }
}
