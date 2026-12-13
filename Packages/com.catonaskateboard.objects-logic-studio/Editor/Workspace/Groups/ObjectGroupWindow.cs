using System;
using CatOnASkateboard.StudioIdentity.Editor;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Edits one settings group or its preset in a separate window.</summary>
    internal sealed class ObjectGroupWindow : EditorWindow
    {
        #region Fields

        [Header("Group")]
        [Tooltip("ID of the workspace draft that receives these edits.")]
        [SerializeField]
        private string sourceKey;
        [Tooltip("Settings group opened in this window.")]
        [SerializeField]
        private ObjectGroupInfo group;
        [Tooltip("Draft edited by this window.")]
        [SerializeField]
        private ObjectWorkspace document;
        [Tooltip("Group values at the last open, save or reload.")]
        [SerializeField]
        private string baseline;
        [Tooltip("Shared draft from the last open or save. Used to check for conflicts.")]
        [SerializeReference]
        private ObjectWorkspaceDraft opening;
        [Tooltip("Preset linked to this group before editing.")]
        [SerializeField]
        private ObjectGroupPreset originalPreset;
        [Tooltip("Preset selected for this group.")]
        [SerializeField]
        private ObjectGroupPreset preset;
        [Tooltip("Saved preset version used to check for conflicts.")]
        [SerializeField]
        private string presetBaseline;
        [Tooltip("Scroll position in this group editor.")]
        [SerializeField]
        private Vector2 scroll;
        [Tooltip("Edit the saved preset directly.")]
        [SerializeField]
        private bool assetOnly;
        [Tooltip("Show preset commands. Edit the fields in the parent window.")]
        [SerializeField]
        private bool presetOptionsOnly;
        [Tooltip("Temporary object used to preview this preset.")]
        [SerializeField]
        private GameObject preview;
        [Tooltip("Interaction used to preview this preset's object links.")]
        [SerializeField]
        private ObjectInteraction sample;
        [Tooltip("Allow saving once the preset's links have resolved.")]
        [SerializeField]
        private bool canSavePreset = true;
        [Tooltip("Setting selected from the tree preview.")]
        [SerializeField]
        private string focusPath = string.Empty;
        [Tooltip("Caption selected from the settings tree.")]
        [SerializeField]
        private string focusLabel = string.Empty;

        #endregion

        #region State

        private SerializedObject data;
        private string status = string.Empty;
        private readonly ObjectFieldFocus fieldFocus = new ObjectFieldFocus();
        private bool focusPending;
        private bool pendingChanges;
        private Func<StudioPresetContext> exchangeContext;

        #endregion

        #region Properties

        /// <summary>Whether this draft still has a component to edit.</summary>
        internal bool CanEdit => document != null && ObjectWorkspaceDrafts.Selected(document) != null;

        /// <summary>Whether the group or its preset link has unsaved edits.</summary>
        internal bool HasChanges => pendingChanges;

        #endregion

        #region Methods

        #region Lifetime

        /// <summary>Focuses an open group window or opens a draft for that group.</summary>
        /// <param name="state">Workspace with the current interaction draft.</param>
        /// <param name="settings">Group to edit.</param>
        /// <param name="field">Optional setting selected from the tree.</param>
        /// <param name="label">Selected field or section caption.</param>
        /// <param name="optionsOnly">Show preset commands only.</param>
        internal static void Open(ObjectWorkspace state, ObjectGroupInfo settings, string field = null, string label = null, bool optionsOnly = false)
        {
            // The preset commands and full group editor can be open at the same time.
            foreach (ObjectGroupWindow existing in Resources.FindObjectsOfTypeAll<ObjectGroupWindow>())
                if (existing.sourceKey == state.DraftKey && existing.group?.Key == settings.Key
                    && existing.presetOptionsOnly == optionsOnly && existing.TryFocus(field, label))
                    return;
            ObjectGroupWindow window = CreateInstance<ObjectGroupWindow>();
            window.sourceKey = state.DraftKey;
            window.presetOptionsOnly = optionsOnly;
            window.group = ObjectWorkspace.Copy(settings);
            window.document = CreateInstance<ObjectWorkspace>();
            window.opening = ObjectWorkspaceDraft.Capture(state);
            window.opening.Restore(window.document);
            window.baseline = ObjectGroupPresetStore.Stamp(state, settings);
            window.preset = ObjectGroupPresetStore.Assignment(state, settings)?.Preset;
            window.originalPreset = window.preset;
            window.presetBaseline = window.preset != null ? ObjectGroupPresetStore.AssetStamp(window.preset) : string.Empty;
            window.data = new SerializedObject(window.document);
            window.titleContent = new GUIContent(ObjectInteractionCatalog.Name(ObjectWorkspaceDrafts.Selected(state)) + " · " + settings.Title
                + (optionsOnly ? " · Preset" : string.Empty));
            window.minSize = new Vector2(370f, 260f);
            window.SetFocus(field, label);
            window.RefreshChanges();
            state.Navigation.Recent.Remove(settings.Key);
            state.Navigation.Recent.Insert(0, settings.Key);
            if (state.Navigation.Recent.Count > 12)
                state.Navigation.Recent.RemoveAt(state.Navigation.Recent.Count - 1);
            state.Persist();
            window.Show();
        }

        /// <summary>Restores the view and listens for Undo, preset writes and picker edits.</summary>
        private void OnEnable()
        {
            exchangeContext = CaptureExchangeContext;
            Undo.undoRedoPerformed += RefreshChanges;
            StudioSourceChanges.Changed += SourcesChanged;
            StudioFieldMenu.Changed += FieldChanged;
            ObjectFlagSelector.SelectionChanged += FieldChanged;
            if (document != null)
            {
                data = new SerializedObject(document);
                fieldFocus.Configure(data, focusPath);
                RefreshChanges();
            }
        }

        /// <summary>Unhooks editor callbacks before a close or script reload.</summary>
        private void OnDisable()
        {
            Undo.undoRedoPerformed -= RefreshChanges;
            StudioSourceChanges.Changed -= SourcesChanged;
            StudioFieldMenu.Changed -= FieldChanged;
            ObjectFlagSelector.SelectionChanged -= FieldChanged;
            data?.Dispose();
            data = null;
        }

        /// <summary>Releases the draft and sample unless a layout window still needs them.</summary>
        private void OnDestroy()
        {
            if (assetOnly && ObjectLayoutSource.KeepPreset(document, preview, preset, group, presetBaseline, canSavePreset))
                return;
            if (document != null)
                DestroyImmediate(document);
            if (preview != null)
            {
                ObjectPreviewIdentity.Unregister(preview);
                DestroyImmediate(preview);
            }
        }

        /// <summary>Opens a group preset on a temporary component so it can be edited directly.</summary>
        /// <param name="preset">Group preset to edit.</param>
        internal static void OpenPreset(ObjectGroupPreset preset)
        {
            foreach (ObjectGroupWindow existing in Resources.FindObjectsOfTypeAll<ObjectGroupWindow>())
                if (existing.assetOnly && existing.preset == preset && existing.TryFocus())
                    return;
            Type type = ObjectStructureChanges.ResolveType(preset.Group.TypeName);
            if (type == null)
                return;
            ObjectGroupWindow window = CreateInstance<ObjectGroupWindow>();
            window.assetOnly = true;
            window.preset = preset;
            window.group = ObjectWorkspace.Copy(preset.Group);
            window.presetBaseline = ObjectGroupPresetStore.AssetStamp(preset);
            window.preview = ObjectPresetCapture.Preview(null);
            ObjectInteraction feature = (ObjectInteraction)window.preview.AddComponent(type);
            feature.enabled = false;
            ObjectPreviewIdentity.Register(window.preview);
            window.document = ObjectPresetCapture.Document(feature);
            window.data = new SerializedObject(window.document);
            try
            {
                ObjectPresetContext.Apply(preset, window.document);
                ObjectGroupPresetStore.Import(preset, window.document, preset.Group);
            }
            catch (Exception exception)
            {
                window.canSavePreset = false;
                window.status = exception.Message + " Open this group from a matching object to edit its links.";
            }
            window.baseline = ObjectGroupPresetStore.Stamp(window.document, window.group);
            window.titleContent = new GUIContent(preset.name);
            window.minSize = new Vector2(370f, 260f);
            window.RefreshChanges();
            window.Show();
        }

        #endregion

        #region Drawing

        /// <summary>Draws the preset controls, available fields and save actions.</summary>
        private void OnGUI()
        {
            if (document == null || group == null)
                return;
            EditorGUI.BeginChangeCheck();
            data ??= new SerializedObject(document);
            using ObjectStudioFieldLayout layout = new ObjectStudioFieldLayout(180f);
            using StudioFieldRenderScope render = new StudioFieldRenderScope(ObjectFieldFocus.Draw);
            bool locked = EditorApplication.isPlayingOrWillChangePlaymode;
            EditorGUILayout.LabelField(group.Title, EditorStyles.boldLabel);
            EditorGUILayout.LabelField(document.Target.ObjectName + " / " + group.Title, EditorStyles.miniLabel);
            if (assetOnly)
            {
                EditorGUI.BeginChangeCheck();
                ObjectInteraction selected = (ObjectInteraction)StudioFieldGUI.ObjectField(new GUIContent("Sample interaction", "Use a matching interaction to resolve this preset's links."), sample,
                    ObjectStructureChanges.ResolveType(group.TypeName) ?? typeof(ObjectInteraction), true);
                if (EditorGUI.EndChangeCheck() && selected != null)
                {
                    if (ObjectLayoutSource.PendingPreset(document) != null)
                        status = "Apply or discard the open layout before changing the sample.";
                    else
                        Run(() => LoadSample(selected));
                }
            }
            using (EditorGUILayout.ScrollViewScope content = new EditorGUILayout.ScrollViewScope(scroll))
            {
                scroll = content.scrollPosition;
                if (ObjectWorkspaceGUI.Foldout(document, "Preset." + group.Key, group.Title, group.Tooltip))
                {
                    using (new EditorGUI.DisabledScope(locked))
                        DrawPreset();
                    if (!presetOptionsOnly)
                        DrawSettings(locked);
                }
            }
            if (!string.IsNullOrEmpty(status))
                EditorGUILayout.LabelField(status, EditorStyles.wordWrappedMiniLabel);
            if (EditorGUI.EndChangeCheck())
                RefreshChanges();
            using (new EditorGUI.DisabledScope(locked || !HasChanges))
            using (new StudioButton.RowScope())
            {
                using (new EditorGUI.DisabledScope(!CanEdit))
                    if (StudioButton.Footer(new GUIContent("Apply", "Save the settings and preset link for this group.")))
                        ApplyChanges();
                if (StudioButton.Footer(new GUIContent("Discard", "Restore the saved settings for this group.")))
                    Reload();
            }
        }

        /// <summary>Draws the group and links to the control that makes a hidden field available.</summary>
        /// <param name="locked">Whether Play Mode prevents editing.</param>
        private void DrawSettings(bool locked)
        {
            Rect selection = default;
            if (!string.IsNullOrEmpty(focusLabel))
            {
                selection = EditorGUILayout.GetControlRect(false);
                EditorGUI.LabelField(selection, "Selected · " + focusLabel, EditorStyles.miniLabel);
            }
            string requirement = ObjectGroupAvailability.Requirement(data, group, out string control);
            if (!string.IsNullOrEmpty(requirement))
            {
                EditorGUILayout.LabelField(requirement, EditorStyles.wordWrappedMiniLabel);
                if (!assetOnly && GUILayout.Button(new GUIContent("Open prerequisite", "Open the group that controls this setting.")))
                    ObjectWorkspaceDrafts.Edit(ObjectWorkspace.instance, sourceKey, () =>
                    {
                        using SerializedObject source = new SerializedObject(ObjectWorkspace.instance);
                        ObjectGroupInfo prerequisite = ObjectInteractionPanel.Groups(ObjectWorkspace.instance, source).Find(candidate => candidate.Contains(control));
                        if (prerequisite != null)
                            Open(ObjectWorkspace.instance, prerequisite);
                    });
            }
            using (new EditorGUI.DisabledScope(locked || !CanEdit))
            using (ObjectFieldFocus.Scope focus = new ObjectFieldFocus.Scope(fieldFocus))
            using (ObjectGroupScope scope = new ObjectGroupScope(group))
                ObjectInteractionPanel.Draw(document, data);
            if (!string.IsNullOrEmpty(focusLabel) && !fieldFocus.Found)
                ObjectFieldFocus.Accent(selection);
            if (focusPending && fieldFocus.Found)
            {
                scroll.y = Mathf.Max(0f, fieldFocus.Rect.y - 30f);
                GUI.FocusControl("ObjectSetting." + focusPath);
                focusPending = false;
                Repaint();
            }
        }

        /// <summary>Lets preset transfer tools read and edit this group's fields.</summary>
        /// <returns>Transfer context for the current group and preset.</returns>
        private StudioPresetContext CaptureExchangeContext()
        {
            ObjectGroupPreset source = preset;
            string key = group.Key;
            return StudioPresetContext.ForDraft(source, document, this, ExchangeChanged, group.Paths, key,
                () => preset == source && group.Key == key);
        }

        /// <summary>Refreshes the group after a preset transfer edits its draft.</summary>
        private void ExchangeChanged()
        {
            data?.Update();
            RefreshChanges();
        }

        /// <summary>Draws preset selection, import, save and comparison actions.</summary>
        private void DrawPreset()
        {
            EditorGUI.BeginChangeCheck();
            preset = (ObjectGroupPreset)StudioFieldGUI.ObjectField(new GUIContent("Preset", "Choose a preset for this group."), preset, typeof(ObjectGroupPreset), false);
            if (EditorGUI.EndChangeCheck())
                presetBaseline = preset != null ? ObjectGroupPresetStore.AssetStamp(preset) : string.Empty;
            StudioPresetActions.Draw(preset, exchangeContext);
            using EditorGUILayout.HorizontalScope row = new EditorGUILayout.HorizontalScope();
            using (new EditorGUI.DisabledScope(preset == null))
            {
                if (GUILayout.Button(new GUIContent("Import", "Copy this preset into the group.")))
                    Run(() => { ObjectGroupPresetStore.Import(preset, document, group); status = "Preset copied to this group."; });
                if (GUILayout.Button(new GUIContent("Update", "Save this group into the selected preset.")))
                    Run(UpdatePreset);
                if (GUILayout.Button(new GUIContent("Compare", "Check which fields differ from the preset.")))
                    ObjectGroupCompareWindow.Open(document, group, preset);
            }
            using (new EditorGUI.DisabledScope(!canSavePreset))
            if (GUILayout.Button(new GUIContent("Save as", "Save a new preset for this group.")))
            {
                ObjectGroupPreset saved = ObjectGroupPresetStore.SaveAs(document, group);
                if (saved != null)
                {
                    preset = saved;
                    presetBaseline = ObjectGroupPresetStore.AssetStamp(preset);
                    status = "Group preset saved.";
                    RefreshChanges();
                }
            }
        }

        #endregion

        #region Transactions

        /// <summary>Updates the save buttons and close prompt after an edit.</summary>
        internal void RefreshChanges()
        {
            // Check whether the prefab fields or the preset asset have unsaved edits.
            pendingChanges = document != null && group != null && (assetOnly
                ? ObjectGroupPresetStore.Stamp(document, group) != baseline
                : preset != originalPreset || ObjectSectionChanges.HasPending(document, group.Paths));
            hasUnsavedChanges = pendingChanges;
            saveChangesMessage = "Apply or discard the unsaved changes in " + group?.Title + ".";
            Repaint();
        }

        /// <summary>Reloads saved data if neither window has pending edits to this group.</summary>
        private void SourcesChanged()
        {
            if (document == null || group == null)
                return;
            RefreshChanges();
            ObjectWorkspace state = ObjectWorkspace.instance;
            if (!pendingChanges && (assetOnly || state.DraftKey == sourceKey && !ObjectSectionChanges.HasPending(state, group.Paths)))
                Reload();
        }

        /// <summary>Refreshes the group if a picker changed its draft.</summary>
        /// <param name="edited">Draft changed by the picker.</param>
        private void FieldChanged(UnityEngine.Object edited)
        {
            if (edited == document)
                RefreshChanges();
        }

        /// <summary>Checks for unsaved groups before replacing or removing a component.</summary>
        /// <param name="prefabGuid">Prefab containing the component.</param>
        /// <param name="componentId">Exact component, or zero for the whole prefab.</param>
        /// <returns>True when a group would lose its source.</returns>
        internal static bool HasPendingFor(string prefabGuid, long componentId)
        {
            foreach (ObjectGroupWindow window in Resources.FindObjectsOfTypeAll<ObjectGroupWindow>())
                if (!window.assetOnly && window.HasChanges && window.document != null
                    && window.document.Target.PrefabGuid == prefabGuid && (componentId == 0 || window.document.Navigation.SelectedId == componentId))
                    return true;
            return ObjectBranchWindow.HasPendingFor(prefabGuid, componentId);
        }

        /// <summary>Refreshes the owner of a draft changed by a layout window.</summary>
        /// <param name="changed">Draft changed by the layout.</param>
        internal static void RefreshDocument(ObjectWorkspace changed)
        {
            ObjectBranchWindow.RefreshDocument(changed);
            foreach (ObjectGroupWindow window in Resources.FindObjectsOfTypeAll<ObjectGroupWindow>())
                if (window.document == changed)
                {
                    window.data?.Update();
                    window.RefreshChanges();
                }
            ObjectsLogicStudioWindow.RefreshOpen();
        }

        /// <summary>Focuses an open group and closes it if its draft is missing.</summary>
        /// <param name="field">Optional setting selected from the tree.</param>
        /// <param name="label">Selected field or section caption.</param>
        /// <returns>True if the window was focused.</returns>
        private bool TryFocus(string field = null, string label = null)
        {
            if (document == null)
            {
                Close();
                return false;
            }
            SetFocus(field, label);
            Focus();
            return true;
        }

        /// <summary>Opens the foldouts needed to focus a setting from the tree.</summary>
        /// <param name="path">Field path or empty for normal group editing.</param>
        /// <param name="label">Selected field or section caption.</param>
        private void SetFocus(string path, string label)
        {
            focusPath = path ?? string.Empty;
            focusLabel = label ?? (focusPath.Length > 0 ? ObjectNames.NicifyVariableName(focusPath.Substring(focusPath.LastIndexOf('.') + 1)) : string.Empty);
            focusPending = !string.IsNullOrEmpty(focusPath);
            if (focusPending)
            {
                document.Navigation.Collapsed.RemoveAll(key => key.StartsWith("Group.", StringComparison.Ordinal));
                document.Navigation.Collapsed.Remove("Preset." + group.Key);
            }
            if (data != null)
                fieldFocus.Configure(data, focusPath);
        }

        /// <summary>Saves this group's fields and preset link to the original interaction.</summary>
        private void ApplyChanges()
        {
            if (assetOnly)
            {
                Run(UpdatePreset);
                return;
            }
            Run(() =>
            {
                ObjectWorkspace state = ObjectWorkspace.instance;
                if (!ObjectWorkspaceDrafts.Edit(state, sourceKey, () =>
                {
                    if (ObjectGroupPresetStore.Stamp(state, group) == baseline)
                    {
                        if (!ObjectSectionChanges.Apply(document, state, group.Paths, out string warning))
                            throw new InvalidOperationException(warning);
                    }
                    else
                        ApplyReconciled(state);
                    ObjectGroupPresetStore.Assign(state, group, preset);
                    ReadOpening(state);
                    originalPreset = preset;
                }))
                    throw new InvalidOperationException("The interaction is no longer available.");
                status = "Group saved.";
                ObjectsLogicStudioWindow.RefreshOpen();
            });
        }

        /// <summary>Merges the group's edits into the latest workspace draft before saving.</summary>
        /// <param name="state">Workspace holding the latest draft for the interaction.</param>
        private void ApplyReconciled(ObjectWorkspace state)
        {
            if (opening == null)
                throw new InvalidOperationException("This group changed in another window. Review that draft or use Discard to reload.");
            ObjectWorkspace combined = CreateInstance<ObjectWorkspace>();
            try
            {
                ObjectWorkspaceDraft.Capture(state).Restore(combined);
                ObjectSectionChanges.Combine(opening, document, combined, group.Paths);
                if (!ObjectSectionChanges.Apply(combined, state, group.Paths, out string warning))
                    throw new InvalidOperationException(warning);
                ObjectSectionChanges.CopyFields(combined, document, group.Paths);
            }
            finally
            {
                DestroyImmediate(combined);
            }
        }

        /// <summary>Records the shared draft for the next conflict check.</summary>
        /// <param name="state">Workspace with the latest draft.</param>
        private void ReadOpening(ObjectWorkspace state)
        {
            opening = ObjectWorkspaceDraft.Capture(state);
            baseline = ObjectGroupPresetStore.Stamp(state, group);
        }

        /// <summary>Restores saved values for this group from its prefab or preset.</summary>
        private void Reload()
        {
            if (assetOnly)
            {
                Run(() =>
                {
                    ObjectPresetContext.Apply(preset, document);
                    ObjectGroupPresetStore.Import(preset, document, group);
                    baseline = ObjectGroupPresetStore.Stamp(document, group);
                    presetBaseline = ObjectGroupPresetStore.AssetStamp(preset);
                    status = string.Empty;
                });
                return;
            }
            Run(() =>
            {
                ObjectWorkspace state = ObjectWorkspace.instance;
                if (CanEdit && ObjectWorkspaceDrafts.Edit(state, sourceKey, () =>
                {
                    ObjectSectionChanges.Reload(state, group.Paths);
                    ObjectSectionChanges.CopyFields(state, document, group.Paths);
                    ReadOpening(state);
                    preset = originalPreset = ObjectGroupPresetStore.Assignment(state, group)?.Preset;
                }))
                {
                    status = string.Empty;
                    ObjectsLogicStudioWindow.RefreshOpen();
                    return;
                }
                // Discard can still close the window if its component was removed.
                CloseAfterDiscard();
            });
        }

        /// <summary>Releases the draft when the user discards edits for a missing component.</summary>
        private void CloseAfterDiscard()
        {
            data?.Dispose();
            data = null;
            DestroyImmediate(document);
            document = null;
            base.DiscardChanges();
        }

        /// <summary>Saves the group on close and keeps it open if the save fails.</summary>
        public override void SaveChanges()
        {
            ApplyChanges();
            if (HasChanges)
                throw new InvalidOperationException(status);
            base.SaveChanges();
        }

        /// <summary>Reloads this group when the user chooses Discard on close.</summary>
        public override void DiscardChanges()
        {
            Reload();
            if (HasChanges)
                throw new InvalidOperationException(status);
            base.DiscardChanges();
        }

        /// <summary>Updates the group's draft view and conflict check after a layout saves.</summary>
        /// <param name="changed">Draft that opened the layout window.</param>
        /// <param name="available">Updated shared draft.</param>
        internal static void LayoutSaved(ObjectWorkspace changed, ObjectWorkspace available)
        {
            ObjectBranchWindow.LayoutSaved(changed, available);
            foreach (ObjectGroupWindow window in Resources.FindObjectsOfTypeAll<ObjectGroupWindow>())
                if (window.document == changed)
                {
                    window.ReadOpening(available);
                    window.data?.Update();
                    window.RefreshChanges();
                }
        }

        /// <summary>Saves just the layout fields to the group preset.</summary>
        /// <param name="document">Preset draft that opened the layout.</param>
        /// <param name="proposal">Draft with the layout edits.</param>
        /// <param name="paths">Fields this layout can save.</param>
        /// <param name="fillThreshold">Container threshold that the layout edits, if any.</param>
        internal static void SavePresetLayout(ObjectWorkspace document, ObjectWorkspace proposal, string[] paths, int fillThreshold)
        {
            foreach (ObjectGroupWindow window in Resources.FindObjectsOfTypeAll<ObjectGroupWindow>())
                if (window.document == document && window.assetOnly)
                {
                    window.presetBaseline = ObjectGroupPresetStore.WriteLayout(window.preset, window.group, document, proposal,
                        paths, fillThreshold, window.presetBaseline, window.canSavePreset, out window.baseline);
                    return;
                }
            throw new InvalidOperationException("Reopen the layout from its preset window.");
        }

        /// <summary>Saves the group into its preset if the asset has not changed elsewhere.</summary>
        private void UpdatePreset()
        {
            presetBaseline = ObjectGroupPresetStore.Write(preset, group, document, presetBaseline, canSavePreset);
            if (assetOnly)
                baseline = ObjectGroupPresetStore.Stamp(document, group);
            status = "Group preset updated.";
        }

        /// <summary>Copies the sample hierarchy so the preset can resolve its local links.</summary>
        /// <param name="selected">Interaction picked as the new sample.</param>
        private void LoadSample(ObjectInteraction selected)
        {
            string path = AnimationUtility.CalculateTransformPath(selected.transform, selected.transform.root);
            Type type = selected.GetType();
            int index = Array.IndexOf(selected.GetComponents(type), selected);
            GameObject next = ObjectPresetCapture.Preview(selected.transform.root.gameObject);
            Transform node = ObjectPresetHierarchy.Find(next.transform, path);
            Component[] matches = node != null ? node.GetComponents(type) : Array.Empty<Component>();
            if (index < 0 || index >= matches.Length || matches[index] is not ObjectInteraction feature)
            {
                DestroyImmediate(next);
                throw new InvalidOperationException("Choose a sample with a matching interaction path.");
            }
            // Keep the old preview until the sample component has been found.
            data?.Dispose();
            if (document != null)
                DestroyImmediate(document);
            if (preview != null)
            {
                ObjectPreviewIdentity.Unregister(preview);
                DestroyImmediate(preview);
            }
            preview = next;
            sample = selected;
            document = ObjectPresetCapture.Document(feature);
            data = new SerializedObject(document);
            canSavePreset = false;
            ObjectPresetContext.Apply(preset, document);
            ObjectGroupPresetStore.Import(preset, document, group);
            baseline = ObjectGroupPresetStore.Stamp(document, group);
            canSavePreset = true;
            status = string.Empty;
        }

        /// <summary>Finishes field edits, runs a command and shows any error in the window.</summary>
        /// <param name="operation">Group or preset command to run.</param>
        private void Run(Action operation)
        {
            try
            {
                // Commit GUI field edits before a command reads or replaces the draft.
                data?.ApplyModifiedProperties();
                operation();
            }
            catch (Exception exception)
            {
                status = exception.Message;
            }
            finally
            {
                data?.Update();
                RefreshChanges();
            }
        }

        #endregion

        #endregion
    }
}
