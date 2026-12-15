using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace CatOnASkateboard.StudioColors.Editor
{
    /// <summary>Provides preset selection, draft editing and Apply and Discard for Studio windows.</summary>
    public abstract class StudioWindow : EditorWindow
    {
        #region Fields
        [Header("Workspace")]
        [Tooltip("Keeps the open preset, its pending edits and its recovery data.")]
        [SerializeField]
        private StudioAssetSession session = new StudioAssetSession();
        [Tooltip("Tab to reopen when this window reloads.")]
        [SerializeField]
        private int tab;
        private SerializedObject serialized;
        private Label status;
        private Button apply;
        private Button discard;
        private ObjectField selector;
        private readonly List<string> warnings = new List<string>();
        private Func<StudioPresetContext> exchangeContext;
        #endregion

        #region Properties
        protected abstract Type PresetType { get; }
        protected abstract string[] Tabs { get; }
        protected ScriptableObject Draft => session.Draft;
        protected ScriptableObject Source => session.Source;
        protected int Tab => tab;
        protected bool Pending => session.HasChanges;
        #endregion

        #region Methods
        #region Lifecycle
        /// <summary>Reopens the draft and listens for Undo, field changes and changes to saved assets.</summary>
        protected virtual void OnEnable()
        {
            exchangeContext = CaptureExchangeContext;
            minSize = new Vector2(360f, 360f);
            Undo.undoRedoPerformed += HandleUndo;
            StudioFieldMenu.Changed += FieldChanged;
            EditorApplication.projectChanged += HandleUndo;
            StudioSourceChanges.Changed += HandleUndo;
            session.Restore();
            if (session.Draft != null)
                serialized = new SerializedObject(session.Draft);
        }

        /// <summary>Refreshes Apply after the field menu changes this window's draft.</summary>
        /// <param name="edited">Object changed by Paste.</param>
        private void FieldChanged(UnityEngine.Object edited)
        {
            // Delayed Paste callbacks run after the form's change check.
            if (edited == session.Draft)
                RefreshActions();
        }

        /// <summary>Retains the draft and removes callbacks when the window is disabled or scripts reload.</summary>
        protected virtual void OnDisable()
        {
            Undo.undoRedoPerformed -= HandleUndo;
            session.Retain();
            EditorApplication.projectChanged -= HandleUndo;
            StudioSourceChanges.Changed -= HandleUndo;
            StudioFieldMenu.Changed -= FieldChanged;
            serialized?.Dispose();
            serialized = null;
        }

        /// <summary>Saves recovery data and releases the temporary copy when the window closes.</summary>
        protected virtual void OnDestroy()
        {
            session.Retain();
            session.Release();
        }

        /// <summary>Builds the preset toolbar, scrolling fields and fixed Apply and Discard buttons.</summary>
        public void CreateGUI()
        {
            rootVisualElement.Clear();
            Toolbar toolbar = new Toolbar();
            toolbar.style.flexWrap = Wrap.Wrap;
            toolbar.style.height = StyleKeyword.Auto;
            toolbar.style.flexShrink = 0f;
            selector = new ObjectField { objectType = PresetType, value = session.Source, allowSceneObjects = false, tooltip = "Select the preset to edit." };
            StudioFieldMenu.Attach(selector, value => value == null || PresetType.IsInstanceOfType(value) && EditorUtility.IsPersistent(value));
            selector.style.flexGrow = 1f;
            selector.style.minWidth = 160f;
            selector.RegisterValueChangedCallback(evt => SelectPreset(evt.newValue as ScriptableObject));
            toolbar.Add(selector);
            toolbar.Add(ActionButton("New", "Create an empty project preset.", () => CreatePreset(false)));
            toolbar.Add(ActionButton("Duplicate", "Copy the selected preset to a new asset.", () => CreatePreset(true)));
            rootVisualElement.Add(toolbar);
            rootVisualElement.Add(new IMGUIContainer(() => StudioPresetActions.Draw(session.Source, exchangeContext)));

            if (Tabs.Length > 1)
                DrawTabs();
            ScrollView content = new ScrollView(ScrollViewMode.Vertical);
            content.style.flexGrow = 1f;
            content.style.flexShrink = 1f;
            content.style.flexBasis = 0f;
            content.style.minHeight = 0f;
            content.style.paddingLeft = 6f;
            content.style.paddingRight = 6f;
            content.Add(new IMGUIContainer(() => DrawContent(content.contentViewport.contentRect.width)));
            rootVisualElement.Add(content);

            BuildFooter();
            RefreshActions();
        }

        /// <summary>Connects Excel actions to the draft currently open in this window.</summary>
        /// <returns>Context that can read or update this draft while its source stays selected.</returns>
        private StudioPresetContext CaptureExchangeContext()
        {
            ScriptableObject source = session.Source;
            return StudioPresetContext.ForDraft(source, session.Draft, this, RefreshActions,
                current: () => session.Source == source);
        }

        /// <summary>Adds buttons for switching tabs above the scrolling form.</summary>
        private void DrawTabs()
        {
            VisualElement tabs = new VisualElement();
            tabs.style.flexDirection = FlexDirection.Row;
            tabs.style.flexWrap = Wrap.Wrap;
            tabs.style.flexShrink = 0f;
            for (int index = 0; index < Tabs.Length; index++)
            {
                int requested = index;
                tabs.Add(ActionButton(Tabs[index], "Show " + Tabs[index] + ".", () => { tab = requested; Repaint(); }));
            }
            rootVisualElement.Add(tabs);
        }

        /// <summary>Pins Apply, Discard and status below the scrolling fields.</summary>
        private void BuildFooter()
        {
            VisualElement footer = new VisualElement();
            footer.style.flexShrink = 0f;
            footer.style.paddingLeft = footer.style.paddingRight = 6f;
            footer.style.paddingTop = footer.style.paddingBottom = 5f;
            status = new Label { tooltip = "Current validation or operation result." };
            status.style.height = 18f;
            status.style.flexShrink = 0f;
            status.style.whiteSpace = WhiteSpace.NoWrap;
            status.style.overflow = Overflow.Hidden;
            status.style.textOverflow = TextOverflow.Ellipsis;
            footer.Add(status);

            VisualElement actions = new VisualElement();
            actions.style.flexDirection = FlexDirection.Row;
            actions.style.flexShrink = 0f;
            apply = ActionButton("Apply", "Check and save the draft to the selected preset.", SaveChanges);
            discard = ActionButton("Discard", "Reload the source preset and discard pending edits.", DiscardChanges);
            apply.style.flexGrow = discard.style.flexGrow = 1f;
            apply.style.flexBasis = discard.style.flexBasis = 0f;
            apply.style.minHeight = discard.style.minHeight = 26f;
            actions.Add(apply);
            actions.Add(discard);
            footer.Add(actions);
            rootVisualElement.Add(footer);
        }
        #endregion

        #region Window Controls
        /// <summary>Creates a button and registers it under the window's Studio Colors style key.</summary>
        /// <param name="label">Visible action name.</param>
        /// <param name="tooltip">Operation explained on hover.</param>
        /// <param name="action">Explicit user action.</param>
        /// <returns>The configured button.</returns>
        protected Button ActionButton(string label, string tooltip, Action action)
        {
            Button button = new Button(action) { text = label, tooltip = tooltip };
            ToolColors.Register(button, GetType().Name + "." + label);
            return button;
        }

        /// <summary>Draws the active tab with the draft and refreshes the footer after edits.</summary>
        /// <param name="width">Available width inside the scrolling editor panel.</param>
        private void DrawContent(float width)
        {
            if (session.Draft == null)
            {
                EditorGUILayout.LabelField("Select a preset or create a new one.", EditorStyles.wordWrappedLabel);
                return;
            }
            using StudioFieldLayout.WidthScope pane = new StudioFieldLayout.WidthScope(width);
            if (serialized == null || serialized.targetObject != session.Draft)
            {
                serialized?.Dispose();
                serialized = new SerializedObject(session.Draft);
            }
            serialized.UpdateIfRequiredOrScript();
            if (Tabs.Length > 1)
                EditorGUILayout.LabelField(Tabs[tab], EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
                DrawTab(serialized);
            bool guiChanged = EditorGUI.EndChangeCheck();
            if (serialized.ApplyModifiedProperties() || guiChanged)
                RefreshActions();
        }

        /// <summary>Draws the selected tab's fields in the current window.</summary>
        /// <param name="data">Serialized working copy shown by the tab.</param>
        protected abstract void DrawTab(SerializedObject data);

        /// <summary>Collects warnings for the draft before Apply saves it.</summary>
        /// <param name="messages">List that receives the validation warnings.</param>
        protected abstract void Validate(List<string> messages);

        /// <summary>Shows the latest result in the footer and keeps the full text on hover.</summary>
        /// <param name="message">Status or warning to display.</param>
        protected void SetStatus(string message)
        {
            if (status == null)
                return;
            status.text = message;
            status.tooltip = message;
        }

        /// <summary>Saves draft recovery and updates Apply and Discard after an edit or selection change.</summary>
        protected void RefreshActions()
        {
            hasUnsavedChanges = Pending;
            session.Retain();
            if (session.RecoveryWarning.Length > 0)
                SetStatus(session.RecoveryWarning);
            saveChangesMessage = "Apply the pending preset changes?";
            apply?.SetEnabled(session.Source != null && Pending && !EditorApplication.isPlayingOrWillChangePlaymode);
            discard?.SetEnabled(session.Source != null);
        }

        /// <summary>Refreshes the window after Undo, project imports or changes to its saved source.</summary>
        private void HandleUndo()
        {
            // A clean draft can follow an outside write. Keep edited drafts for the conflict check.
            if (!Pending && session.SourceChanged)
            {
                session.Refresh();
                RefreshActions();
            }
            else
                RefreshActions();
            Repaint();
        }
        #endregion

        #region Presets
        /// <summary>Opens another preset when the current one has no pending edits.</summary>
        /// <param name="requested">New source asset.</param>
        protected void SelectPreset(ScriptableObject requested)
        {
            if (Pending)
            {
                selector?.SetValueWithoutNotify(session.Source);
                SetStatus("Apply or Discard before changing presets.");
                return;
            }
            serialized?.Dispose();
            serialized = null;
            session.Select(requested, out string warning);
            SetStatus(warning);
            selector?.SetValueWithoutNotify(session.Source);
            RefreshActions();
        }

        /// <summary>Creates or duplicates a preset at a user-selected project location.</summary>
        /// <param name="duplicate">Copy the current source instead of using defaults.</param>
        private void CreatePreset(bool duplicate)
        {
            if (Pending || duplicate && session.Source == null)
            {
                SetStatus("Apply or Discard first; Duplicate also needs a selected preset.");
                return;
            }
            string path = EditorUtility.SaveFilePanelInProject("Save preset", PresetType.Name, "asset", "Choose a project asset path.");
            if (string.IsNullOrEmpty(path))
                return;
            ScriptableObject created = duplicate ? Instantiate(session.Source) : CreateInstance(PresetType);
            created.name = System.IO.Path.GetFileNameWithoutExtension(path);
            AssetDatabase.CreateAsset(created, AssetDatabase.GenerateUniqueAssetPath(path));
            AssetDatabase.SaveAssets();
            SelectPreset(created);
            selector?.SetValueWithoutNotify(session.Source);
        }

        /// <summary>Checks and saves Apply, or shows why the draft could not be written.</summary>
        public override void SaveChanges()
        {
            RefreshActions();
            if (!session.CanSave(out string warning))
            {
                SetStatus(warning);
                return;
            }
            warnings.Clear();
            Validate(warnings);
            if (warnings.Count > 0)
            {
                SetStatus(string.Join("\n", warnings));
                return;
            }
            if (session.Save("Apply " + PresetType.Name, out warning))
            {
                base.SaveChanges();
                SetStatus("Preset saved.");
            }
            else
                SetStatus(warning);
            RefreshActions();
        }

        /// <summary>Deletes the draft recovery and reloads the selected source.</summary>
        public override void DiscardChanges()
        {
            session.Discard();
            base.DiscardChanges();
            SetStatus(string.Empty);
            RefreshActions();
            Repaint();
        }
        #endregion
        #endregion
    }
}
