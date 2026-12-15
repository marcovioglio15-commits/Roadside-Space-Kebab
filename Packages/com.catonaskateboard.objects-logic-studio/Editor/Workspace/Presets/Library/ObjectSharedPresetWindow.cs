using System;
using System.Collections.Generic;
using CatOnASkateboard.StudioColors.Editor;
using CatOnASkateboard.StudioIdentity.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Edits a shared preset's flags and item settings on a temporary object.</summary>
    internal sealed class ObjectSharedPresetWindow : EditorWindow
    {
        #region Fields

        [Header("Shared Preset")]
        [Tooltip("Shared preset open in this window.")]
        [SerializeField]
        private ObjectSharedPreset preset;
        [Tooltip("Temporary object used by this editor.")]
        [SerializeField]
        private GameObject preview;
        [Tooltip("Saved version used to detect edits from another window.")]
        [SerializeField]
        private string baseline;
        [Tooltip("Component values from the last load or save.")]
        [SerializeField]
        private ObjectComponentPreset[] original;

        #endregion

        #region State

        private string warning = string.Empty;
        private Vector2 scroll;
        private readonly Dictionary<string, Func<StudioPresetContext>> exchangeContexts = new Dictionary<string, Func<StudioPresetContext>>();

        #endregion

        #region Methods

        #region Lifetime

        /// <summary>Opens a shared preset in a standalone window.</summary>
        /// <param name="preset">Preset containing object identity and item settings.</param>
        internal static void Open(ObjectSharedPreset preset)
        {
            ObjectSharedPresetWindow window = CreateInstance<ObjectSharedPresetWindow>();
            window.preset = preset;
            window.titleContent = new GUIContent(preset.name);
            window.minSize = new Vector2(360f, 220f);
            window.Load();
            window.Show();
        }

        /// <summary>Listens for Undo and picker edits so the close prompt stays current.</summary>
        private void OnEnable()
        {
            StudioFieldMenu.Changed += FieldChanged;
            ObjectFlagSelector.SelectionChanged += FieldChanged;
            Undo.undoRedoPerformed += RefreshPending;
            if (preview != null)
                RefreshPending();
        }

        /// <summary>Unhooks editor callbacks before a close or reload.</summary>
        private void OnDisable()
        {
            StudioFieldMenu.Changed -= FieldChanged;
            ObjectFlagSelector.SelectionChanged -= FieldChanged;
            Undo.undoRedoPerformed -= RefreshPending;
        }

        /// <summary>Destroys the temporary object when the window closes.</summary>
        private void OnDestroy()
        {
            if (preview != null)
                DestroyImmediate(preview);
        }

        /// <summary>Loads the saved settings into a new temporary object and keeps the old preview if loading fails.</summary>
        /// <returns>True if the preset could be loaded.</returns>
        private bool Load()
        {
            GameObject next = ObjectPresetCapture.Preview(null);
            try
            {
                // Resolve the saved fields before replacing the current preview.
                foreach (ObjectComponentPreset component in preset.Components)
                {
                    Type type = Type.GetType(component.TypeName, true);
                    Component target = next.GetComponent(type) ?? next.AddComponent(type);
                    using SerializedObject data = new SerializedObject(target);
                    foreach (ObjectPresetValue field in component.Fields)
                    {
                        using SerializedProperty property = data.FindProperty(field.Name);
                        if (property == null)
                            throw new InvalidOperationException("The preset field " + field.Name + " is missing from " + type.Name + ".");
                        field.Apply(property, next.transform);
                    }
                    data.ApplyModifiedPropertiesWithoutUndo();
                }
            }
            catch (Exception exception)
            {
                DestroyImmediate(next);
                warning = exception.Message;
                Repaint();
                return false;
            }
            exchangeContexts.Clear();
            if (preview != null)
                DestroyImmediate(preview);
            preview = next;
            baseline = EditorJsonUtility.ToJson(preset);
            original = Capture();
            warning = string.Empty;
            RefreshPending();
            return true;
        }

        #endregion

        #region Drawing

        /// <summary>Draws the preset fields on the temporary object.</summary>
        private void OnGUI()
        {
            if (preset == null || preview == null)
            {
                EditorGUILayout.LabelField(warning.Length > 0 ? warning : "The shared preset is unavailable.", EditorStyles.wordWrappedMiniLabel);
                return;
            }
            EditorGUILayout.LabelField("Shared settings", EditorStyles.boldLabel);
            using EditorGUI.DisabledScope locked = new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode);
            using (EditorGUILayout.ScrollViewScope view = new EditorGUILayout.ScrollViewScope(scroll))
            {
                scroll = view.scrollPosition;
                foreach (ObjectComponentPreset component in preset.Components)
                {
                    Type type = Type.GetType(component.TypeName, false);
                    if (type == null || !preview.TryGetComponent(type, out Component target))
                        continue;
                    if (!exchangeContexts.TryGetValue(component.TypeName, out Func<StudioPresetContext> exchange))
                        exchangeContexts.Add(component.TypeName, exchange = () => CaptureExchangeContext(component));
                    EditorGUILayout.LabelField(ObjectNames.NicifyVariableName(type.Name), EditorStyles.boldLabel);
                    StudioPresetActions.Draw(preset, exchange);
                    using SerializedObject data = new SerializedObject(target);
                    foreach (ObjectPresetValue field in component.Fields)
                    {
                        using SerializedProperty property = data.FindProperty(field.Name);
                        if (property == null)
                            continue;
                        if (property.name == "flags")
                            ObjectFlagSelector.Draw(property);
                        else
                            StudioFieldGUI.PropertyField(property, new GUIContent(property.name == "m_Enabled" ? "Enabled" : property.displayName, ObjectFieldText.Tooltip(property)), true);
                    }
                    if (data.ApplyModifiedProperties())
                        RefreshPending();
                }
            }
            if (!string.IsNullOrEmpty(warning))
                EditorGUILayout.LabelField(warning, EditorStyles.wordWrappedMiniLabel);
            using StudioButton.RowScope row = new StudioButton.RowScope();
            using (new EditorGUI.DisabledScope(!hasUnsavedChanges))
            {
                if (StudioButton.Footer(new GUIContent("Apply", "Save these shared settings.")))
                    ApplyChanges();
                if (StudioButton.Footer(new GUIContent("Discard", "Reload the saved shared settings.")) && Load())
                    base.DiscardChanges();
            }
        }

        #endregion

        #region Transactions

        /// <summary>Lets preset transfer tools edit one component in the preview.</summary>
        /// <param name="settings">Saved type and field names for the component.</param>
        /// <returns>Transfer context for this component and preset.</returns>
        private StudioPresetContext CaptureExchangeContext(ObjectComponentPreset settings)
        {
            ObjectSharedPreset source = preset;
            Type type = Type.GetType(settings.TypeName, true);
            Component component = preview.GetComponent(type);
            return StudioPresetContext.ForDraft(source, component, this, RefreshPending,
                Array.ConvertAll(settings.Fields, field => field.Name), settings.TypeName,
                () => preset == source && preview != null && preview.GetComponent(type) == component);
        }

        /// <summary>Reads the preview values in the format saved by shared presets.</summary>
        /// <returns>Settings for each component on the temporary object.</returns>
        private ObjectComponentPreset[] Capture()
        {
            List<ObjectComponentPreset> components = new List<ObjectComponentPreset>();
            foreach (ObjectComponentPreset component in preset.Components)
                components.Add(ObjectPresetCapture.Component(preview.GetComponent(Type.GetType(component.TypeName, true)), preview.transform));
            return components.ToArray();
        }

        /// <summary>Updates the close prompt if a picker changed this window's preview.</summary>
        /// <param name="target">Object whose value changed.</param>
        private void FieldChanged(UnityEngine.Object target)
        {
            if (target is Component component && component.gameObject == preview)
                RefreshPending();
        }

        /// <summary>Checks whether the preview differs from the last save or load.</summary>
        private void RefreshPending()
        {
            if (preview == null || preset == null)
                return;
            ObjectComponentPreset[] values = Capture();
            hasUnsavedChanges = original == null || values.Length != original.Length;
            for (int index = 0; !hasUnsavedChanges && index < values.Length; index++)
                hasUnsavedChanges = JsonUtility.ToJson(values[index]) != JsonUtility.ToJson(original[index]);
            saveChangesMessage = "Apply or discard the unsaved shared preset changes.";
            Repaint();
        }

        /// <summary>Saves the preview if the preset has not changed elsewhere.</summary>
        /// <returns>True when the preset was written.</returns>
        private bool ApplyChanges()
        {
            try
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode)
                    throw new InvalidOperationException("Exit Play Mode before applying the shared preset.");
                if (EditorJsonUtility.ToJson(preset) != baseline)
                    throw new InvalidOperationException("This preset changed elsewhere. Discard to reload it.");
                ObjectComponentPreset[] components = Capture();
                StudioAssetWrites.Save(preset, "Apply shared settings", () => preset.Components = components);
                baseline = EditorJsonUtility.ToJson(preset);
                original = components;
                warning = "Shared preset saved.";
                base.SaveChanges();
                Repaint();
                return true;
            }
            catch (Exception exception)
            {
                warning = exception.Message;
                Repaint();
                return false;
            }
        }

        /// <summary>Saves this preset on close and keeps it open if the save fails.</summary>
        public override void SaveChanges()
        {
            if (!ApplyChanges())
                throw new InvalidOperationException(warning);
        }

        /// <summary>Restores the saved fields when the user chooses Discard on close.</summary>
        public override void DiscardChanges()
        {
            if (!Load())
                throw new InvalidOperationException(warning);
            base.DiscardChanges();
        }

        #endregion

        #endregion
    }
}
