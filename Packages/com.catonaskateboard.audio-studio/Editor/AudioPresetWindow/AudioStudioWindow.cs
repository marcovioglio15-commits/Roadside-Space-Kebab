using StudioGUI = CatOnASkateboard.StudioColors.Editor.StudioFieldGUI;
using System;
using System.Collections.Generic;
using System.IO;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.AudioStudio.Editor
{
    /// <summary>Edits Audio Presets, connects FMOD and previews events from the loaded banks.</summary>
    public sealed class AudioStudioWindow : StudioWindow
    {
        #region Fields
        private static readonly string[] sections = { "Setup", "Catalog", "Events", "Playback", "Routing", "Music", "Limits", "Validation", "Menu" };
        private readonly List<FmodCatalogEntry> catalog = new List<FmodCatalogEntry>();
        private readonly List<FmodCatalogEntry> filtered = new List<FmodCatalogEntry>();
        private readonly Dictionary<string, float> previewParameters = new Dictionary<string, float>();
        private readonly List<string> diagnostics = new List<string>();
        private FmodCatalogEntry selected;
        private string search = string.Empty;
        private int eventIndex;
        private int musicIndex;
        private float previewVolume = 0.7f;
        private Vector2 catalogScroll;
        private ScriptableObject selectedSource;
        #endregion

        #region Properties
        protected override Type PresetType => typeof(AudioPreset);
        protected override string[] Tabs => sections;
        private AudioPreset Preset => (AudioPreset)Draft;
        #endregion

        #region Methods
        #region Lifecycle
        /// <summary>Opens Audio Studio from the Tools menu.</summary>
        [MenuItem("Tools/Audio Studio")]
        public static void Open()
        {
            GetWindow<AudioStudioWindow>("Audio Studio");
        }

        /// <summary>Restores the last preset if the shared editor session has no source.</summary>
        protected override void OnEnable()
        {
            base.OnEnable();
            if (Source == null && AudioStudioSelection.Load() is AudioPreset previous)
                SelectPreset(previous);
        }

        /// <summary>Stops the preview and saves the open preset when the window closes or reloads.</summary>
        protected override void OnDisable()
        {
            FmodEditorBridge.Stop();
            AudioStudioSelection.Save(Source as AudioPreset);
            base.OnDisable();
        }
        #endregion

        #region Tabs
        /// <summary>Draws the selected tab and clears the old catalog when the source changes.</summary>
        /// <param name="data">Serialized Audio Preset draft.</param>
        protected override void DrawTab(SerializedObject data)
        {
            // Catalog results and preview values belong to the preset they were loaded from.
            if (selectedSource != Source)
            {
                selectedSource = Source;
                AudioStudioSelection.Save(Source as AudioPreset);
                FmodEditorBridge.Stop();
                catalog.Clear();
                filtered.Clear();
                previewParameters.Clear();
                selected = null;
            }
            switch (Tab)
            {
                case 0: DrawSetup(data); break;
                case 1: DrawCatalog(data); break;
                case 2: DrawEvents(data, false); break;
                case 3: DrawPlayback(data); break;
                case 4: StudioFields.Draw(data, "Routing"); break;
                case 5: DrawMusic(data); break;
                case 6: DrawEvents(data, true); break;
                case 7:
                    diagnostics.Clear();
                    Validate(diagnostics);
                    EditorGUILayout.LabelField(diagnostics.Count == 0 ? "No configuration warnings." : string.Join("\n", diagnostics), EditorStyles.wordWrappedLabel);
                    break;
                case 8: AudioMenuControls.Draw(data.FindProperty("Menu"), Preset.Events); break;
            }
        }

        /// <summary>Shows the FMOD source fields and connects the applied preset to the integration.</summary>
        /// <param name="data">Serialized Audio Preset draft.</param>
        private void DrawSetup(SerializedObject data)
        {
            StudioFields.Draw(data, "Description", "Version");
            SerializedProperty connection = data.FindProperty("Connection");
            StudioFields.Draw(connection, "UseStudioProject");
            bool project = connection.FindPropertyRelative("UseStudioProject").boolValue;
            StudioFields.Draw(connection, project ? "ProjectPath" : "BankPath");
            if (StudioFields.Button(project ? "Browse Studio project" : "Browse banks", "Choose the FMOD source on disk."))
            {
                string path = project ? EditorUtility.OpenFilePanel("FMOD Studio project", string.Empty, "fspro")
                    : EditorUtility.OpenFolderPanel("FMOD banks", string.Empty, string.Empty);
                if (!string.IsNullOrEmpty(path))
                    connection.FindPropertyRelative(project ? "ProjectPath" : "BankPath").stringValue = path.Replace('\\', '/');
            }
            if (!project)
                StudioFields.Draw(connection, "BanksHavePlatforms");
            StudioFields.Draw(connection, "AutomaticBankLoading");
            EditorGUILayout.LabelField(FmodEditorBridge.Available ? "FMOD integration detected" : "Metadata browsing available; FMOD integration not installed", EditorStyles.wordWrappedMiniLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (StudioFields.Button("Connect FMOD", "Copy the applied preset's source to the FMOD integration."))
                {
                    data.ApplyModifiedProperties();
                    SetStatus(Pending ? "Apply the preset before connecting FMOD." : FmodEditorBridge.Connect(Preset.Connection));
                }
                if (StudioFields.Button("Refresh banks", "Ask FMOD to refresh its bank cache."))
                    SetStatus(FmodEditorBridge.Refresh());
            }
            if (!FmodEditorBridge.Available && StudioFields.Button("Official FMOD integration", "Open FMOD's official Unity integration guide."))
                Application.OpenURL("https://www.fmod.com/docs/2.03/unity/user-guide.html");
        }

        /// <summary>Shows volume and distance controls when playback is enabled.</summary>
        /// <param name="data">Serialized Audio Preset draft.</param>
        private void DrawPlayback(SerializedObject data)
        {
            SerializedProperty playback = data.FindProperty("Playback");
            StudioFields.Draw(playback, "Enabled");
            if (playback.FindPropertyRelative("Enabled").boolValue)
                StudioFields.Draw(playback, "MasterVolume", "MinimumDistance", "MaximumDistance", "LogMissingEvents");
        }
        #endregion

        #region Catalog
        /// <summary>Loads and searches FMOD events, then previews or assigns a selected event.</summary>
        /// <param name="data">Draft that receives new event assignments.</param>
        private void DrawCatalog(SerializedObject data)
        {
            // Read the catalog on demand. Search uses the events already loaded.
            if (StudioFields.Button("Load catalog", "Read the selected Studio project or current built-bank cache."))
            {
                data.ApplyModifiedProperties();
                selected = null;
                previewParameters.Clear();
                FmodEditorBridge.Stop();
                SetStatus(FmodCatalog.Load(Preset.Connection, catalog));
                FilterCatalog();
            }
            string requested = StudioGUI.TextField(new GUIContent("Search", "Filter event paths and bank names."), search);
            if (requested != search)
            {
                search = requested;
                FilterCatalog();
            }
            catalogScroll = EditorGUILayout.BeginScrollView(catalogScroll, GUILayout.Height(160f));
            foreach (FmodCatalogEntry entry in filtered)
                if (GUILayout.Toggle(selected == entry, new GUIContent(entry.Path, string.Join(", ", entry.Banks)), EditorStyles.miniButton))
                    if (selected != entry)
                    {
                        selected = entry;
                        previewParameters.Clear();
                        // Start the preview with FMOD defaults and apply the matching binding's overrides.
                        foreach (FmodCatalogParameter parameter in entry.Parameters)
                            previewParameters[parameter.Name] = parameter.Default;
                        AudioBinding configured = Preset.Events.Find(binding => binding.EventPath == entry.Path);
                        if (configured != null)
                            foreach (AudioParameter parameter in configured.Parameters)
                                if (previewParameters.ContainsKey(parameter.Name))
                                    previewParameters[parameter.Name] = parameter.Value;
                    }
            EditorGUILayout.EndScrollView();
            if (selected == null)
                return;
            EditorGUILayout.SelectableLabel(selected.Path, GUILayout.Height(18f));
            StudioGUI.ReadOnly("Banks", string.Join(", ", selected.Banks));
            EditorGUILayout.SelectableLabel(selected.Guid, GUILayout.Height(18f));
            if (selected.Source != null)
                EditorGUILayout.LabelField(selected.Spatial ? "3D" : "2D", selected.OneShot ? "One-shot" : "Sustained");
            using (new EditorGUILayout.HorizontalScope())
            {
                if (StudioFields.Button("Copy path", "Copy the selected FMOD event path."))
                    EditorGUIUtility.systemCopyBuffer = selected.Path;
                if (StudioFields.Button("New event", "Add the selected FMOD event to this preset's event list."))
                {
                    data.ApplyModifiedProperties();
                    Undo.RecordObject(Draft, "Add audio binding");
                    Preset.Events.Add(new AudioBinding { Key = UniqueKey(selected.Path), DisplayName = Path.GetFileName(selected.Path), EventPath = selected.Path, EventGuid = selected.Guid, Spatialize = selected.Spatial });
                    data.Update();
                    RefreshActions();
                }
            }
            DrawAssignments(data);
            foreach (FmodCatalogParameter parameter in selected.Parameters)
                if (parameter.Labels.Length > 0)
                    previewParameters[parameter.Name] = parameter.Minimum + StudioGUI.Popup(new GUIContent(parameter.Name,
                        "FMOD label used by the next preview."),
                        Mathf.RoundToInt(previewParameters[parameter.Name] - parameter.Minimum), parameter.Labels);
                else
                    previewParameters[parameter.Name] = StudioGUI.Slider(new GUIContent(parameter.Name,
                        parameter.Global ? "Global preview parameter." : "Event preview parameter."), previewParameters[parameter.Name], parameter.Minimum, parameter.Maximum);
            previewVolume = StudioGUI.Slider(new GUIContent("Preview volume", "Volume used by the editor preview."), previewVolume, 0f, 1f);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (StudioFields.Button("Play preview", "Play the event from the current banks with these parameter values."))
                    SetStatus(FmodEditorBridge.Play(selected, previewParameters, previewVolume));
                if (StudioFields.Button("Stop", "Stop the current Audio Studio preview."))
                    FmodEditorBridge.Stop();
            }
        }

        /// <summary>Assigns the selected catalog event to existing bindings or music contexts.</summary>
        /// <param name="data">Draft that receives the event paths, IDs and bank names.</param>
        private void DrawAssignments(SerializedObject data)
        {
            // Assignments preserve volume, rate limits and other configured tuning.
            if (Preset.Events.Count > 0)
            {
                eventIndex = StudioGUI.Popup(new GUIContent("Event target", "Existing event binding to update."), Mathf.Min(eventIndex, Preset.Events.Count - 1), Preset.Events.ConvertAll(binding => binding.Key).ToArray());
                if (StudioFields.Button("Assign event", "Replace only this binding's FMOD path and GUID."))
                {
                    SerializedProperty binding = data.FindProperty("Events").GetArrayElementAtIndex(eventIndex);
                    binding.FindPropertyRelative("EventPath").stringValue = selected.Path;
                    binding.FindPropertyRelative("EventGuid").stringValue = selected.Guid;
                }
            }
            if (Preset.Music.Count > 0)
            {
                musicIndex = StudioGUI.Popup(new GUIContent("Music target", "Existing music context to update."), Mathf.Min(musicIndex, Preset.Music.Count - 1), Preset.Music.ConvertAll(music => music.Context).ToArray());
                if (StudioFields.Button("Assign music", "Set this music context's event and first assigned bank."))
                {
                    SerializedProperty music = data.FindProperty("Music").GetArrayElementAtIndex(musicIndex);
                    music.FindPropertyRelative("EventPath").stringValue = selected.Path;
                    music.FindPropertyRelative("EventGuid").stringValue = selected.Guid;
                    music.FindPropertyRelative("Bank").stringValue = selected.Banks.Count > 0 ? selected.Banks[0] : string.Empty;
                }
            }
        }

        /// <summary>Shows loaded events whose path or bank name matches the search.</summary>
        private void FilterCatalog()
        {
            filtered.Clear();
            foreach (FmodCatalogEntry entry in catalog)
                if (entry.Path.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0 || entry.Banks.Exists(bank => bank.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0))
                    filtered.Add(entry);
        }

        /// <summary>Uses the event name as the new key and adds a number if it is taken.</summary>
        /// <param name="path">Selected Studio event path.</param>
        /// <returns>First unused key based on the event name.</returns>
        private string UniqueKey(string path)
        {
            string basis = Path.GetFileName(path);
            string key = basis;
            int suffix = 2;
            while (Preset.Events.Exists(binding => binding.Key == key))
                key = basis + suffix++;
            return key;
        }
        #endregion

        #region Event Editing
        /// <summary>Draws event bindings on the Events tab and their rate settings on the Limits tab.</summary>
        /// <param name="data">Serialized Audio Preset draft.</param>
        /// <param name="limitsOnly">True when drawing the Limits tab.</param>
        private void DrawEvents(SerializedObject data, bool limitsOnly)
        {
            SerializedProperty events = data.FindProperty("Events");
            if (!limitsOnly && StudioFields.Button("Add event", "Add an empty event binding to the draft."))
            {
                data.ApplyModifiedProperties();
                Undo.RecordObject(Draft, "Add audio event");
                Preset.Events.Add(new AudioBinding { Key = UniqueKey("event:/NewEvent") });
                data.Update();
                RefreshActions();
            }
            for (int index = 0; index < events.arraySize; index++)
            {
                SerializedProperty binding = events.GetArrayElementAtIndex(index);
                binding.isExpanded = EditorGUILayout.Foldout(binding.isExpanded, binding.FindPropertyRelative("Key").stringValue, true);
                if (!binding.isExpanded)
                    continue;
                using StudioFieldLayout.SectionScope entryIndent = new StudioFieldLayout.SectionScope(1);
                if (!limitsOnly)
                {
                    StudioFields.Draw(binding, "Key", "DisplayName", "Description", "EventPath", "EventGuid", "Volume", "Pitch", "Spatialize");
                    if (binding.FindPropertyRelative("Spatialize").boolValue)
                    {
                        StudioFields.Draw(binding, "OverrideDistances");
                        if (binding.FindPropertyRelative("OverrideDistances").boolValue)
                            StudioFields.Draw(binding, "MinimumDistance", "MaximumDistance");
                    }
                    StudioFields.Draw(binding, "SingleInstance", "PauseWithGameplay", "FinishOnSceneExit");
                    FmodParameterControls.Draw(binding, catalog);
                }
                StudioFields.Draw(binding, "LimitRate");
                if (binding.FindPropertyRelative("LimitRate").boolValue)
                    StudioFields.Draw(binding, "MaxPlays", "WindowSeconds");
                if (!limitsOnly && StudioFields.Button("Remove event", "Remove this binding from the draft."))
                {
                    events.DeleteArrayElementAtIndex(index);
                    break;
                }
            }
        }

        /// <summary>Edits the named music contexts stored in the preset.</summary>
        /// <param name="data">Serialized Audio Preset draft.</param>
        private void DrawMusic(SerializedObject data)
        {
            StudioFields.Draw(data, "MusicCrossfadeSeconds");
            if (StudioFields.Button("Add music context", "Add a named music setup to the draft."))
            {
                data.ApplyModifiedProperties();
                Undo.RecordObject(Draft, "Add music context");
                Preset.Music.Add(new AudioMusic());
                data.Update();
                RefreshActions();
            }
            SerializedProperty music = data.FindProperty("Music");
            for (int index = 0; index < music.arraySize; index++)
            {
                SerializedProperty item = music.GetArrayElementAtIndex(index);
                item.isExpanded = EditorGUILayout.Foldout(item.isExpanded, item.FindPropertyRelative("Context").stringValue, true);
                if (!item.isExpanded)
                    continue;
                using StudioFieldLayout.SectionScope entryIndent = new StudioFieldLayout.SectionScope(1);
                StudioFields.Draw(item, "Context", "Enabled");
                if (item.FindPropertyRelative("Enabled").boolValue)
                    StudioFields.Draw(item, "EventPath", "EventGuid", "Bank", "Volume", "AutoStart", "RestartWhenPathChanges", "StopWhenDisabled");
                if (StudioFields.Button("Remove music", "Remove this music setup from the draft."))
                {
                    music.DeleteArrayElementAtIndex(index);
                    break;
                }
            }
        }

        /// <summary>Collects the draft's audio warnings for the Validation tab and Apply check.</summary>
        /// <param name="messages">List that receives the warnings.</param>
        protected override void Validate(List<string> messages)
        {
            AudioValidation.Collect(Preset, messages);
        }
        #endregion
        #endregion
    }
}
