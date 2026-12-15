using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Loads card drafts, checks their settings and saves them to the prefab.</summary>
    internal static class ObjectWorkspaceSession
    {
        #region Methods

        #region Selection

        /// <summary>Reloads clean drafts when their saved prefab changes.</summary>
        /// <param name="state">Workspace holding the drafts and source selection.</param>
        internal static void RefreshSources(ObjectWorkspace state)
        {
            GameObject target = state.Target.Resolve();
            if (target == null)
                return;
            if (!state.Single.HasChanges)
                state.Single.Read(target);
            if (!state.Extended.HasChanges)
                state.Extended.Read(target);
            if (!state.InteractionChanged)
                ReadHover(state);
            state.Persist();
        }

        /// <summary>Loads the selected object's cards after the previous edits have been handled.</summary>
        /// <param name="state">Durable workspace.</param>
        /// <param name="target">Object selected in a prefab stage or asset.</param>
        /// <param name="index">Hover index on the selected object.</param>
        /// <param name="warning">Pending edits or invalid target that blocks selection.</param>
        /// <param name="requireWritable">Whether this selection opens an editable draft.</param>
        /// <returns>True when the selection was accepted.</returns>
        internal static bool Select(ObjectWorkspace state, GameObject target, int index, out string warning, bool requireWritable = true)
        {
            warning = string.Empty;
            if (state.PrefabChanged)
            {
                warning = "Apply or Discard before changing objects or interactions.";
                return false;
            }
            if (target != null && !ObjectAuthoringSave.TryValidate(target, out warning, requireWritable))
                return false;
            state.Target.Capture(target, index, requireWritable);
            state.Prefab = target != null
                ? AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(state.Target.PrefabGuid)) : null;
            state.Single.ComponentId = 0;
            state.Single.Read(target);
            state.Extended.ComponentId = 0;
            state.Extended.Read(target);
            ReadHover(state);
            state.Persist();
            return true;
        }

        /// <summary>Finds the Hover card by its saved index on the selected object.</summary>
        /// <param name="state">Workspace containing the object and card selection.</param>
        /// <returns>Selected Hover card, or null if it is missing.</returns>
        internal static ObjectHover Resolve(ObjectWorkspace state)
        {
            GameObject target = state.Target.Resolve();
            ObjectHover[] hovers = target != null ? target.GetComponents<ObjectHover>() : Array.Empty<ObjectHover>();
            return state.Target.InteractionIndex >= 0 && state.Target.InteractionIndex < hovers.Length
                ? hovers[state.Target.InteractionIndex] : null;
        }

        /// <summary>Discards pending edits and reloads the card settings from the prefab.</summary>
        /// <param name="state">Workspace whose active drafts will be reloaded.</param>
        /// <param name="includeScene">True to discard pending Scene Setup changes too.</param>
        /// <param name="recordUndo">True to make the discard available through Undo.</param>
        internal static void Discard(ObjectWorkspace state, bool includeScene = true, bool recordUndo = true)
        {
            if (recordUndo)
                Undo.RecordObject(state, "Discard object interaction draft");
            ReadHover(state);
            if (includeScene)
                state.Observer.Discard();
            GameObject target = state.Target.Resolve();
            state.Single.Read(target);
            state.Extended.Read(target);
            state.Persist();
        }

        #endregion

        #region Validation

        /// <summary>Loads the selected Hover card and records its settings for later comparison.</summary>
        /// <param name="state">Workspace retaining the current hover selection.</param>
        private static void ReadHover(ObjectWorkspace state)
        {
            ObjectHover hover = Resolve(state);
            state.HasBinding = hover != null;
            state.Binding = HoverBindingDraft.Capture(hover);
            state.OriginalBinding = ObjectWorkspace.Copy(state.Binding);
            state.Hierarchy = hover != null ? HoverHierarchy.Signature(hover.transform) : string.Empty;
            if (hover != null)
                state.Draft = ObjectWorkspace.Copy(hover.Configuration);
            state.Baseline = ObjectWorkspace.Copy(state.Draft);
        }

        /// <summary>Checks pending card and binding changes against the saved prefab.</summary>
        /// <param name="state">Workspace containing drafts and saved copies.</param>
        /// <param name="warning">First missing reference, outside edit or invalid value to fix.</param>
        /// <returns>True when the prefab edits can be applied.</returns>
        internal static bool TryValidate(ObjectWorkspace state, out string warning)
        {
            warning = string.Empty;
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                warning = "Exit Play Mode before applying object settings.";
                return false;
            }
            // Validate every pending card before any writes to the prefab.
            GameObject target = state.Target.Resolve();
            if ((state.Single.HasChanges || state.Extended.HasChanges || state.HasBinding && state.InteractionChanged)
                && !ObjectAuthoringSave.TryValidate(target, out warning))
                return false;
            if (!state.Single.TryValidate(target, out warning) || !state.Extended.TryValidate(target, out warning))
                return false;
            if (!state.InteractionChanged)
                return true;
            if (!state.HasBinding)
            {
                warning = "Select a Hover interaction before Apply, or use Update or Export to save the preset.";
                return false;
            }
            if (!state.Draft.TryValidate(out warning))
                return false;
            if (warning.Length > 0)
                return false;
            ObjectHover hover = Resolve(state);
            if (state.HasBinding && hover != null && (!state.Binding.ToolRequirement.TryValidate(out warning) || !state.Binding.FlagChange.TryValidate(hover.gameObject, out warning)
                || state.Binding.Enabled && (!state.Binding.VisualEffect.TryValidate(false, out warning)
                    || !HoverInteractionText.TryValidate(state.Binding.InteractionText, hover.gameObject, out warning))))
                return false;
            if (state.HasBinding)
            {
                // Check the saved values and hierarchy again before applying a Hover change.
                if (hover == null
                    || JsonUtility.ToJson(hover.Configuration) != JsonUtility.ToJson(state.Baseline)
                    || JsonUtility.ToJson(HoverBindingDraft.Capture(hover)) != JsonUtility.ToJson(state.OriginalBinding)
                    || HoverHierarchy.Signature(hover.transform) != state.Hierarchy)
                    warning = "The selected interaction or its hierarchy changed. Discard to reload it.";
                else if (state.Binding.AnchorPath != "-" && HoverHierarchy.Resolve(hover.transform, state.Binding.AnchorPath) == null)
                    warning = "The proposed anchor is no longer inside the selected object.";
                else if (state.Draft.Settings.TargetMode != HoverTargetMode.ViewCenter && hover.GetComponentInChildren<Collider>(true) == null
                    && hover.GetComponent<ObjectAssemblyProduct>() == null)
                    warning = "Collider hover requires an existing 3D collider on the object or its children.";
                else if (EditorUtility.IsPersistent(hover) && !AssetDatabase.IsOpenForEdit(hover))
                    warning = "The selected prefab is not writable.";
            }
            return warning.Length == 0;
        }

        #endregion

        #region Confirmation

        /// <summary>Applies the validated card drafts and saves all affected prefabs in one Undo group.</summary>
        /// <param name="state">Workspace holding the pending card settings.</param>
        /// <param name="warning">First validation or save failure.</param>
        /// <returns>True if the prefab and any spawn source were saved.</returns>
        internal static bool Apply(ObjectWorkspace state, out string warning)
        {
            if (!TryValidate(state, out warning))
                return false;
            bool prepareSpawn = state.Extended.HasChanges && state.Extended.Kind == ExtendedInteractionKind.SpawnManagement
                && state.Extended.Draft.Enabled;
            // Open the manager's stage so it can also save changes to a separate spawn source.
            if (prepareSpawn && !state.Target.IsOpen && state.Extended.Draft.SpawnManagement.SourcePrefab is GameObject source
                && PrefabStageUtility.GetCurrentPrefabStage() is PrefabStage stage && stage.assetPath == AssetDatabase.GetAssetPath(source))
            {
                warning = "Open the spawn manager's prefab before applying changes to its source bindings.";
                return false;
            }
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Apply object interaction");
            GameObject target = state.Target.Resolve();
            SpawnSourceAuthoring spawnSources = new SpawnSourceAuthoring();
            bool savePrefab = state.Single.HasChanges || state.Extended.HasChanges || state.HasBinding && state.InteractionChanged;
            try
            {
                // Apply on the object saves card settings to their prefab.
                ObjectHover hover = state.HasBinding ? Resolve(state) : null;
                if (state.InteractionChanged && hover != null)
                    ApplyHover(state, hover);

                state.Single.Apply(target);
                state.Extended.Apply(target);
                if (prepareSpawn && state.Extended.Resolve(target) is ObjectSpawnManager manager)
                    spawnSources.Prepare(manager.Settings);
                if (savePrefab)
                    ObjectAuthoringSave.Save(target);
                spawnSources.Save();
                Undo.FlushUndoRecordObjects();
                Discard(state, includeScene: false, recordUndo: false);
                Undo.CollapseUndoOperations(group);
                return true;
            }
            catch (Exception exception)
            {
                // Undo the component edits and save the restored values back to disk.
                Undo.RevertAllDownToGroup(group);
                warning = "Apply failed: " + exception.Message;
                try
                {
                    spawnSources.Save();
                    if (savePrefab && target != null)
                        ObjectAuthoringSave.Save(target);
                }
                catch (Exception rollback)
                {
                    warning += " Restoring saved data also failed: " + rollback.Message;
                }
                return false;
            }
        }

        /// <summary>Saves the Hover settings, anchor and label rules on the existing card.</summary>
        /// <param name="state">Validated Hover settings and object bindings.</param>
        /// <param name="hover">Hover card receiving the new values.</param>
        /// <param name="recordUndo">True when applying to a real prefab or stage object.</param>
        internal static void ApplyHover(ObjectWorkspace state, ObjectHover hover, bool recordUndo = true)
        {
            using (SerializedObject data = new SerializedObject(hover))
            {
                data.FindProperty("interactionName").stringValue = state.Binding.Name;
                data.FindProperty("m_Enabled").boolValue = state.Binding.Enabled;
                data.FindProperty("drawGizmos").boolValue = state.Binding.DrawGizmos;
                data.FindProperty("anchor").objectReferenceValue = HoverHierarchy.Resolve(hover.transform, state.Binding.AnchorPath);
                // Copy each label rule into the array saved on the card.
                SerializedProperty labels = data.FindProperty("interactionText");
                labels.arraySize = state.Binding.InteractionText.Length;
                for (int index = 0; index < labels.arraySize; index++)
                    labels.GetArrayElementAtIndex(index).boxedValue = state.Binding.InteractionText[index];
                if (recordUndo)
                    data.ApplyModifiedProperties();
                else
                    data.ApplyModifiedPropertiesWithoutUndo();
            }
            if (recordUndo)
                Undo.RecordObject(hover, "Apply hover flag change");
            JsonUtility.FromJsonOverwrite("{\"configuration\":" + JsonUtility.ToJson(state.Draft)
                + ",\"flagChange\":" + JsonUtility.ToJson(state.Binding.FlagChange)
                + ",\"visualEffect\":" + JsonUtility.ToJson(state.Binding.VisualEffect)
                + ",\"toolRequirement\":" + JsonUtility.ToJson(state.Binding.ToolRequirement) + "}", hover);
            EditorUtility.SetDirty(hover);
            if (!EditorUtility.IsPersistent(hover))
                PrefabUtility.RecordPrefabInstancePropertyModifications(hover);

        }

        #endregion

        #endregion
    }
}
