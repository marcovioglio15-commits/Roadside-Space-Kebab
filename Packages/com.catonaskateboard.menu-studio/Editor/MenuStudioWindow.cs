using StudioGUI = CatOnASkateboard.StudioColors.Editor.StudioFieldGUI;
using System;
using System.Collections.Generic;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatOnASkateboard.MenuStudio.Editor
{
    /// <summary>Edits Menu Presets and builds or connects menus in the selected scene.</summary>
    public sealed class MenuStudioWindow : StudioWindow
    {
        #region Fields
        private static readonly string[] sections = { "Create", "Layout", "Main", "Pause", "Settings", "Navigation", "Credits", "Validation" };
        private readonly List<string> diagnostics = new List<string>();
        [Header("Scene Placement")]
        [Tooltip("Scene to open alongside the current scenes. Leave empty to use the active scene.")]
        [SerializeField]
        private SceneAsset destination;
        [Tooltip("Main or pause menu structure to create.")]
        [SerializeField]
        private MenuKind kind;
        [Tooltip("Project folder for menu assets under Assets.")]
        [SerializeField]
        private string assetDirectory = "Assets/Studio/Menu";
        #endregion

        #region Properties
        protected override Type PresetType => typeof(MenuPreset);
        protected override string[] Tabs => sections;
        private MenuPreset Preset => (MenuPreset)Draft;
        #endregion

        #region Methods
        #region Window
        /// <summary>Opens the Menu Studio window.</summary>
        //[MenuItem("Tools/Menu Studio")]
        public static void Open()
        {
            GetWindow<MenuStudioWindow>("Menu Studio");
        }

        /// <summary>Draws the selected Menu Studio tab with the current draft.</summary>
        /// <param name="data">Serialized Menu Preset draft.</param>
        protected override void DrawTab(SerializedObject data)
        {
            switch (Tab)
            {
                case 0: DrawCreation(data); break;
                case 1:
                    StudioVectorControls.Draw(data.FindProperty("ReferenceResolution"), 320f, 3840f);
                    StudioVectorControls.Draw(data.FindProperty("ButtonSize"), 20f, 800f);
                    StudioFields.Draw(data, "ButtonSpacing", "SortingOrder", "Background", "BackgroundSprite", "Font");
                    break;
                case 2:
                    StudioFields.Draw(data, "Title");
                    DrawScene(data.FindProperty("GameplayScene"), "Play scene");
                    StudioFields.Draw(data, "PlayFade");
                    DrawProfile(data.FindProperty("MainButtons"));
                    break;
                case 3:
                    StudioFields.Draw(data, "PauseTitle", "IncludeRestart");
                    DrawScene(data.FindProperty("MainMenuScene"), "Main menu scene");
                    DrawScene(data.FindProperty("PauseScene"), "Pause overlay scene");
                    DrawProfile(data.FindProperty("PauseButtons"));
                    break;
                case 4: DrawSettings(data); break;
                case 5: DrawNavigation(data.FindProperty("Navigation")); break;
                case 6:
                    StudioFields.Draw(data, "IncludeCredits");
                    if (data.FindProperty("IncludeCredits").boolValue)
                    {
                        StudioFields.Draw(data, "Credits");
                        StudioFields.Draw(data.FindProperty("Navigation"), "CreditsClose");
                    }
                    break;
                case 7:
                    diagnostics.Clear();
                    Validate(diagnostics);
                    EditorGUILayout.LabelField(diagnostics.Count > 0 ? string.Join("\n", diagnostics) : "No configuration warnings.", EditorStyles.wordWrappedLabel);
                    DrawSceneWarnings();
                    break;
            }
        }
        #endregion

        #region Scene Creation
        /// <summary>Shows the controls to build a menu, connect fades and save a selected menu as a prefab.</summary>
        /// <param name="data">Serialized Menu Preset draft.</param>
        private void DrawCreation(SerializedObject data)
        {
            StudioFields.Draw(data, "ConfirmQuit", "IncludeSettings", "IncludeCredits");
            if (data.FindProperty("IncludeCredits").boolValue)
                StudioFields.Draw(data, "Credits");
            destination = (SceneAsset)StudioGUI.ObjectField(new GUIContent("Scene", "Leave empty to use the active scene. A selected scene opens alongside the current scenes."), destination, typeof(SceneAsset), false);
            kind = (MenuKind)StudioGUI.EnumPopup(new GUIContent("Menu", "Choose Main or Pause structure."), kind);
            assetDirectory = StudioGUI.TextField(new GUIContent("Asset Folder", "Existing or new folder under Assets for saved menu assets."), assetDirectory);
            using (new EditorGUI.DisabledScope(Pending || Source == null))
                if (StudioFields.Button("Create in scene", "Add a new menu root. Review and save the scene after creation."))
                    CreateMenu();
            using (new EditorGUI.DisabledScope(Pending || Source == null || string.IsNullOrWhiteSpace(Preset.PauseScene)))
                if (StudioFields.Button("Connect Pause Scene", "Add or update the pause scene loader in the selected gameplay scene."))
                    ConnectPause();
            if (Preset.PlayFade != null)
                using (new EditorGUI.DisabledScope(Pending || Source == null))
                    if (StudioFields.Button("Connect Play Fade", "Set up Play fades for main menus using this preset in the selected scene."))
                        ConnectPlayFade();
            MenuHost selected = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponent<MenuHost>() : null;
            using (new EditorGUI.DisabledScope(selected == null))
                if (StudioFields.Button("Save selected menu as prefab", "Save the selected menu as a prefab with its current asset references."))
                {
                    string path = EditorUtility.SaveFilePanelInProject("Save menu prefab", selected.name, "prefab", "Choose a prefab destination.");
                    if (!string.IsNullOrEmpty(path))
                    {
                        PrefabUtility.SaveAsPrefabAssetAndConnect(selected.gameObject, AssetDatabase.GenerateUniqueAssetPath(path), InteractionMode.UserAction);
                        SetStatus("Prefab saved. Input and preset references remain project-owned.");
                    }
                }
            EditorGUILayout.LabelField("Apply preset edits before creating. Generation leaves the scene open for inspection and save.", EditorStyles.wordWrappedMiniLabel);
        }

        /// <summary>Checks the asset folder and builds a menu from the applied preset.</summary>
        private void CreateMenu()
        {
            try
            {
                if (!assetDirectory.StartsWith("Assets/", StringComparison.Ordinal) || assetDirectory.Contains("..") || assetDirectory.Contains("\\"))
                {
                    SetStatus("Choose a project-relative folder under Assets using forward slashes.");
                    return;
                }
                string[] segments = assetDirectory.TrimEnd('/').Split('/');
                string folder = "Assets";
                for (int index = 1; index < segments.Length; index++)
                {
                    if (!AssetDatabase.IsValidFolder(folder + "/" + segments[index]))
                        AssetDatabase.CreateFolder(folder, segments[index]);
                    folder += "/" + segments[index];
                }
                Scene scene = ResolveDestination();
                Undo.IncrementCurrentGroup();
                int group = Undo.GetCurrentGroup();
                MenuHost host = MenuSceneFactory.Create((MenuPreset)Source, kind, scene, folder);
                Undo.CollapseUndoOperations(group);
                EditorGUIUtility.PingObject(host);
                SetStatus("Menu created. Review and save the scene. Existing EventSystem settings, when present, are preserved.");
            }
            catch (Exception exception)
            {
                SetStatus(exception.GetBaseException().Message);
            }
        }

        /// <summary>Connects the Play fade on main menus that use the selected preset.</summary>
        private void ConnectPlayFade()
        {
            Scene scene = ResolveDestination();
            int connected = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (MenuHost host in root.GetComponentsInChildren<MenuHost>(true))
                    if (host.Kind == MenuKind.Main && host.Preset == Source)
                    {
                        MenuTransitionAuthoring.Connect(host);
                        connected++;
                    }
            SetStatus(connected > 0 ? "Play fade connected. Review and save the scene." : "No main menu using this preset was found in the selected scene.");
        }

        /// <summary>Uses the active scene or opens the selected scene alongside it.</summary>
        /// <returns>Loaded scene to edit.</returns>
        private Scene ResolveDestination()
        {
            if (destination == null)
                return SceneManager.GetActiveScene();
            string path = AssetDatabase.GetAssetPath(destination);
            Scene scene = SceneManager.GetSceneByPath(path);
            return scene.isLoaded ? scene : EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        }

        /// <summary>Creates or updates the pause scene loader in the selected scene.</summary>
        private void ConnectPause()
        {
            Scene scene = ResolveDestination();
            MenuSceneOverlay overlay = null;
            foreach (GameObject candidate in scene.GetRootGameObjects())
                if (candidate.TryGetComponent(out overlay))
                    break;
            if (overlay == null)
            {
                GameObject root = new GameObject("Pause Menu Scene");
                SceneManager.MoveGameObjectToScene(root, scene);
                Undo.RegisterCreatedObjectUndo(root, "Connect pause scene");
                overlay = Undo.AddComponent<MenuSceneOverlay>(root);
            }
            Undo.RecordObject(overlay, "Connect pause scene");
            overlay.Preset = (MenuPreset)Source;
            EditorSceneManager.MarkSceneDirty(scene);
            SetStatus("Pause loader connected. Save the gameplay scene.");
        }

        /// <summary>Edits the saved runtime path with a scene asset picker.</summary>
        /// <param name="property">Serialized runtime path.</param>
        /// <param name="label">Visible field label.</param>
        private static void DrawScene(SerializedProperty property, string label)
        {
            SceneAsset current = AssetDatabase.LoadAssetAtPath<SceneAsset>(property.stringValue);
            EditorGUI.BeginChangeCheck();
            SceneAsset requested = (SceneAsset)StudioGUI.ObjectField(new GUIContent(label, "Scene to load. Enable it in Build Settings."), current, typeof(SceneAsset), false);
            if (EditorGUI.EndChangeCheck())
                property.stringValue = requested != null ? AssetDatabase.GetAssetPath(requested) : string.Empty;
        }
        #endregion

        #region Conditional Settings
        /// <summary>Shows options for the Settings sections that will be built.</summary>
        /// <param name="data">Serialized Menu Preset draft.</param>
        private static void DrawSettings(SerializedObject data)
        {
            StudioFields.Draw(data, "IncludeSettings");
            if (!data.FindProperty("IncludeSettings").boolValue)
                return;
            SerializedProperty settings = data.FindProperty("Settings");
            StudioFields.Draw(settings, "PreferenceKey", "Audio");
            if (settings.FindPropertyRelative("Audio").boolValue)
                StudioFields.Draw(settings, "UseUnityAudioListener");
                StudioFields.Draw(settings, "DefaultRadioSource");
            StudioFields.Draw(settings, "Video");
            if (settings.FindPropertyRelative("Video").boolValue)
            {
                StudioFields.Draw(settings, "Fullscreen", "Resolution", "VSync", "FrameRate");
                if (settings.FindPropertyRelative("FrameRate").boolValue)
                    StudioFields.Draw(settings, "FrameRates");
            }
            StudioFields.Draw(settings, "Controls");
            if (settings.FindPropertyRelative("Controls").boolValue)
                StudioFields.Draw(data, "ControlsText");
            DrawProfile(data.FindProperty("SettingsButtons"));
        }

        /// <summary>Shows button style fields for the selected content, motion and appearance options.</summary>
        /// <param name="profile">Main, pause or settings button profile.</param>
        private static void DrawProfile(SerializedProperty profile)
        {
            StudioFields.Draw(profile, "Enabled");
            if (!profile.FindPropertyRelative("Enabled").boolValue)
                return;
            StudioFields.Draw(profile, "ContentMode");
            bool image = profile.FindPropertyRelative("ContentMode").enumValueIndex == (int)MenuContentMode.Image;
            if (image)
                StudioFields.Draw(profile, "Images");
            StudioFields.Draw(profile, "Motion");
            MenuMotionMode motion = (MenuMotionMode)profile.FindPropertyRelative("Motion").enumValueIndex;
            bool transforms = motion == MenuMotionMode.Transform || motion == MenuMotionMode.TransformAndClips;
            bool clips = motion == MenuMotionMode.Clips || motion == MenuMotionMode.TransformAndClips;
            if (motion != MenuMotionMode.None)
            {
                StudioFields.Draw(profile, "MotionTarget", "TransitionSeconds", "UnscaledTime");
                if (transforms)
                {
                    StudioFields.Draw(profile, "HoverPulse");
                    if (profile.FindPropertyRelative("HoverPulse").boolValue)
                    {
                        StudioFields.Draw(profile, "PulseSeconds", "LoopPulse");
                        if (!profile.FindPropertyRelative("LoopPulse").boolValue)
                            StudioFields.Draw(profile, "PulseCycles");
                    }
                }
            }
            StudioFields.Draw(profile, "OverrideSprites");
            if (profile.FindPropertyRelative("OverrideSprites").boolValue)
                StudioFields.Draw(profile, "AllowEmptySprites");
            StudioFields.Draw(profile, "OverrideGraphicColors");
            if (!image)
                StudioFields.Draw(profile, "OverrideText");
            // Each state exposes only the fields used by the selected style.
            foreach (string name in new[] { "Normal", "Hover", "Pressed", "Disabled" })
            {
                SerializedProperty state = profile.FindPropertyRelative(name);
                state.isExpanded = EditorGUILayout.Foldout(state.isExpanded, name, true);
                if (!state.isExpanded)
                    continue;
                using StudioFieldLayout.SectionScope entryIndent = new StudioFieldLayout.SectionScope(1);
                if (transforms)
                {
                    StudioFields.Draw(state, "Tween");
                    if (state.FindPropertyRelative("Tween").objectReferenceValue == null)
                    {
                        StudioVectorControls.Draw(state.FindPropertyRelative("Scale"), 0.1f, 3f);
                        StudioVectorControls.Draw(state.FindPropertyRelative("Offset"), -100f, 100f);
                        StudioVectorControls.Draw(state.FindPropertyRelative("Rotation"), -180f, 180f);
                    }
                }
                if (clips)
                    StudioFields.Draw(state, "Clip");
                if (profile.FindPropertyRelative("OverrideSprites").boolValue)
                    StudioFields.Draw(state, "Sprite");
                if (profile.FindPropertyRelative("OverrideGraphicColors").boolValue)
                    StudioFields.Draw(state, "GraphicColor");
                if (!image && profile.FindPropertyRelative("OverrideText").boolValue)
                    StudioFields.Draw(state, "Font", "FontSize", "FontStyle", "TextColor");
            }
            StudioFields.Draw(profile, "HoverCue", "PressCue");
        }

        /// <summary>Shows action overrides, repeat timing and the Settings focus style.</summary>
        /// <param name="navigation">Navigation settings container.</param>
        private static void DrawNavigation(SerializedProperty navigation)
        {
            // Follow Pointer also applies when directional navigation is disabled.
            StudioFields.Draw(navigation, "Enabled", "FollowPointer");
            if (!navigation.FindPropertyRelative("Enabled").boolValue)
                return;
            StudioFields.Draw(navigation, "WrapButtons", "Move", "Submit", "Cancel", "Pause", "PreviousTab", "NextTab", "WrapTabs", "RepeatDelay", "RepeatInterval", "Deadzone", "CustomizeFocus");
            if (!navigation.FindPropertyRelative("CustomizeFocus").boolValue)
                return;
            StudioFields.Draw(navigation, "FocusGraphic");
            if (navigation.FindPropertyRelative("FocusGraphic").boolValue)
                StudioFields.Draw(navigation, "UnselectedGraphic", "SelectedGraphic");
            StudioFields.Draw(navigation, "FocusText");
            if (navigation.FindPropertyRelative("FocusText").boolValue)
                StudioFields.Draw(navigation, "UnselectedText", "SelectedText", "UnselectedStyle", "SelectedStyle");
            StudioFields.Draw(navigation, "FocusScale");
            if (navigation.FindPropertyRelative("FocusScale").boolValue)
                StudioFields.Draw(navigation, "UnselectedScale", "SelectedScale");
            StudioFields.Draw(navigation, "FocusOutline");
            if (navigation.FindPropertyRelative("FocusOutline").boolValue)
                StudioFields.Draw(navigation, "OutlineColor", "OutlineDistance");
        }
        #endregion

        #region Validation
        /// <summary>Collects the draft's warnings for the Validation tab and Apply check.</summary>
        /// <param name="messages">List that receives the warnings.</param>
        protected override void Validate(List<string> messages)
        {
            MenuValidation.Collect(Preset, messages);
        }

        /// <summary>Shows which scene paths are empty or missing from the enabled build scenes.</summary>
        private void DrawSceneWarnings()
        {
            foreach (string path in new[] { Preset.GameplayScene, Preset.MainMenuScene, Preset.PauseScene })
                if (string.IsNullOrEmpty(path))
                    EditorGUILayout.LabelField("A scene command is unassigned. Set destinations in Main and Pause before using those commands.", EditorStyles.wordWrappedMiniLabel);
                else if (!Array.Exists(EditorBuildSettings.scenes, scene => scene.enabled && scene.path == path))
                    EditorGUILayout.LabelField("Add to Build Settings: " + path, EditorStyles.wordWrappedMiniLabel);
        }
        #endregion
        #endregion
    }
}
