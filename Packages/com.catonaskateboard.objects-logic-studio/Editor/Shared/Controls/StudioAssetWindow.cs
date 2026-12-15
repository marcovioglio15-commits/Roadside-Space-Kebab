using System;
using StudioGUI = CatOnASkateboard.StudioColors.Editor.StudioFieldGUI;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Opens a shared asset draft with Apply, Discard and recovery after editor reloads.</summary>
    public abstract class StudioAssetWindow : EditorWindow
    {
        #region Fields

        [Header("Editing")]
        [Tooltip("Asset selection, pending edits and recovery state for this window.")]
        [SerializeField]
        private StudioAssetSession session = new StudioAssetSession();
        private UnityEditor.Editor inspector;
        private Vector2 scroll;
        private string warning = string.Empty;
        private readonly ObjectFieldFocus fieldFocus = new ObjectFieldFocus();
        private string focusPath = string.Empty;
        private string focusLabel = string.Empty;
        private bool focusPending;
        private bool focusConfigured;
        private Func<StudioPresetContext> exchangeContext;

        #endregion
        #region Properties

        /// <summary>Accepted asset type for the source picker.</summary>
        protected abstract System.Type AssetType { get; }
        /// <summary>True when the window should scroll the Inspector. Graph editors handle their own scrolling.</summary>
        protected virtual bool ScrollInspector => true;

        #endregion
        #region Methods
        #region Window

        /// <summary>Restores pending edits and listens for asset, Undo and field menu changes.</summary>
        protected virtual void OnEnable()
        {
            exchangeContext = CaptureExchangeContext;
            session.Restore();
            EditorApplication.projectChanged += RefreshSource;
            StudioSourceChanges.Changed += RefreshSource;
            Undo.undoRedoPerformed += RefreshSource;
            StudioFieldMenu.Changed += FieldChanged;
            UpdatePending();
        }

        /// <summary>Opens the selected asset's draft when the current session can switch.</summary>
        /// <param name="asset">Saved asset to open.</param>
        protected void Select(ScriptableObject asset)
        {
            ReleaseInspector();
            session.Select(asset, out warning);
            focusPath = string.Empty;
            focusLabel = string.Empty;
            focusPending = false;
            focusConfigured = false;
            UpdatePending();
            minSize = new Vector2(480f, 360f);
            Show();
        }

        /// <summary>Draws the asset picker, draft fields, warnings and save controls.</summary>
        protected virtual void OnGUI()
        {
            // Resolve pending edits before opening a different asset.
            using (new EditorGUI.DisabledScope(session.HasChanges))
            {
                EditorGUI.BeginChangeCheck();
                ScriptableObject selected = (ScriptableObject)StudioGUI.ObjectField(new GUIContent("Asset", "Asset to edit in this window."),
                    session.Source, AssetType, false);
                if (EditorGUI.EndChangeCheck())
                    Select(selected);
            }
            StudioPresetActions.Draw(session.Source, exchangeContext);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                Rect selection = default;
                if (focusLabel.Length > 0)
                {
                    selection = EditorGUILayout.GetControlRect(false);
                    EditorGUI.LabelField(selection, "Selected · " + focusLabel, EditorStyles.miniLabel);
                }
                if (ScrollInspector)
                    using (EditorGUILayout.ScrollViewScope view = new EditorGUILayout.ScrollViewScope(scroll))
                    {
                        scroll = view.scrollPosition;
                        DrawContent();
                    }
                else
                    DrawContent();
                if (focusLabel.Length > 0 && !fieldFocus.Found)
                    ObjectFieldFocus.Accent(selection);
                UpdatePending();
                string message = session.RecoveryWarning.Length > 0 ? session.RecoveryWarning : warning;
                DrawWarning(message);
                using (new StudioButton.RowScope())
                {
                    using (new EditorGUI.DisabledScope(!session.HasChanges))
                        if (StudioButton.Draw(new GUIContent("Apply", "Check the changes and save them to the asset."), expandWidth: true, minimumHeight: 26f))
                            ApplyChanges();
                    using (new EditorGUI.DisabledScope(session.Source == null || !session.HasChanges))
                        if (StudioButton.Draw(new GUIContent("Discard", "Drop pending edits and reload the saved asset."), expandWidth: true, minimumHeight: 26f))
                            DiscardChanges();
                }
            }
        }

        /// <summary>Connects Excel Exchange to the asset and draft open in this window.</summary>
        /// <returns>Export source and import callback for the current editing session.</returns>
        private StudioPresetContext CaptureExchangeContext()
        {
            ScriptableObject source = session.Source;
            return StudioPresetContext.ForDraft(source, session.Draft, this, UpdatePending,
                current: () => session.Source == source,
                validate: proposal => Validate((ScriptableObject)proposal, out string issue) ? string.Empty : issue);
        }

        /// <summary>Draws the draft Inspector. Asset windows can add their own context.</summary>
        /// <param name="editor">Inspector for the current draft.</param>
        protected virtual void DrawInspector(UnityEditor.Editor editor)
        {
            editor.OnInspectorGUI();
        }

        /// <summary>Shows the current validation or conflict message.</summary>
        /// <param name="message">Current issue, or empty after it has been resolved.</param>
        protected virtual void DrawWarning(string message)
        {
            if (!string.IsNullOrEmpty(message))
                EditorGUILayout.LabelField(message, EditorStyles.wordWrappedMiniLabel);
        }

        /// <summary>Draws the cached draft Inspector and brings the requested field into view.</summary>
        private void DrawContent()
        {
            if (session.Draft == null)
                return;
            UnityEditor.Editor.CreateCachedEditor(session.Draft, null, ref inspector);
            // Resolve the requested field once after opening the draft.
            if (focusPending && !focusConfigured)
            {
                fieldFocus.Configure(inspector.serializedObject, focusPath);
                focusConfigured = true;
            }
            fieldFocus.RevealSections = focusPending;
            using (new StudioFieldRenderScope(ObjectFieldFocus.Draw))
            using (new ObjectFieldFocus.Scope(fieldFocus))
                DrawInspector(inspector);
            if (!focusPending || !fieldFocus.Found)
                return;
            scroll.y = Mathf.Max(0f, fieldFocus.Rect.y - 30f);
            GUI.FocusControl("ObjectSetting." + focusPath);
            focusPending = false;
            Repaint();
        }

        /// <summary>Focuses a field in the window editing the given asset.</summary>
        /// <param name="asset">Source asset opened by its specialized editor.</param>
        /// <param name="path">Serialized field path to focus.</param>
        /// <param name="label">Name of the field shown in the window.</param>
        internal static void FocusSetting(ScriptableObject asset, string path, string label)
        {
            foreach (StudioAssetWindow window in Resources.FindObjectsOfTypeAll<StudioAssetWindow>())
                if (window.session.Source == asset)
                {
                    window.focusPath = path;
                    window.focusLabel = label;
                    window.focusPending = !string.IsNullOrEmpty(path);
                    window.focusConfigured = false;
                    window.Focus();
                    window.Repaint();
                    return;
                }
        }

        /// <summary>Saves recovery data and releases the Inspector and listeners.</summary>
        protected virtual void OnDisable()
        {
            session.Retain();
            EditorApplication.projectChanged -= RefreshSource;
            StudioSourceChanges.Changed -= RefreshSource;
            Undo.undoRedoPerformed -= RefreshSource;
            StudioFieldMenu.Changed -= FieldChanged;
            ReleaseInspector();
        }

        /// <summary>Keeps recovery data before releasing the temporary draft.</summary>
        protected virtual void OnDestroy()
        {
            session.Retain();
            session.Release();
        }

        /// <summary>Releases the cached Inspector before the draft changes.</summary>
        private void ReleaseInspector()
        {
            if (inspector != null)
                DestroyImmediate(inspector);
            inspector = null;
        }

        /// <summary>Checks the saved asset again after imports, Undo or edits in another window.</summary>
        private void RefreshSource()
        {
            session.Refresh();
            UpdatePending();
            Repaint();
        }

        /// <summary>Updates pending state as soon as a field menu edits this draft.</summary>
        /// <param name="edited">Object written by a field or group menu.</param>
        private void FieldChanged(Object edited)
        {
            if (edited != session.Draft)
                return;
            UpdatePending();
            Repaint();
        }

        /// <summary>Updates the close prompt and records pending edits for recovery.</summary>
        private void UpdatePending()
        {
            hasUnsavedChanges = session.HasChanges;
            saveChangesMessage = "Apply or discard the pending " + titleContent.text + " changes.";
            session.Retain();
        }

        #endregion
        #region Transaction

        /// <summary>Checks the draft's settings before Apply.</summary>
        /// <param name="proposal">Draft asset to check.</param>
        /// <param name="issue">First setting to fix, or an empty string when valid.</param>
        /// <returns>True if the settings can be saved.</returns>
        protected abstract bool Validate(ScriptableObject proposal, out string issue);

        /// <summary>Applies changes when Unity asks the window to save before closing.</summary>
        public override void SaveChanges()
        {
            if (!ApplyChanges())
                throw new InvalidOperationException(warning);
        }

        /// <summary>Checks for conflicts, validates the draft and saves the asset.</summary>
        /// <returns>True if the draft was saved.</returns>
        private bool ApplyChanges()
        {
            UpdatePending();
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                warning = "Exit Play Mode before applying the shared asset.";
                return false;
            }
            bool saved = session.CanSave(out warning) && Validate(session.Draft, out warning)
                && session.Save("Apply " + titleContent.text, out warning);
            if (saved)
                base.SaveChanges();
            UpdatePending();
            Repaint();
            return saved;
        }

        /// <summary>Discards the draft changes and reloads the saved asset.</summary>
        public override void DiscardChanges()
        {
            session.Discard();
            warning = string.Empty;
            base.DiscardChanges();
            UpdatePending();
        }

        #endregion
        #endregion
    }
}
