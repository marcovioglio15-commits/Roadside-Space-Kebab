using System;
using System.Collections.Generic;
using CatOnASkateboard.StudioColors.Editor;
using CatOnASkateboard.StudioIdentity;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Applies fields to matching prefab cards with validation and Unity Undo.</summary>
    [InitializeOnLoad]
    internal static class ObjectFieldBatch
    {
        #region Methods
        #region Menu

        /// <summary>Adds batch commands to the shared field and group menus.</summary>
        static ObjectFieldBatch()
        {
            StudioFieldMenu.Populate += Populate;
            StudioFieldGroup.Populate += Populate;
        }

        /// <summary>Adds batch commands if a field can be found on a saved card.</summary>
        /// <param name="menu">Shared field menu.</param>
        /// <param name="property">Field selected in the draft or Inspector.</param>
        private static void Populate(GenericMenu menu, SerializedProperty property)
        {
            ObjectFieldTarget target = ObjectFieldTarget.Create(property);
            if (target == null)
                return;
            Func<bool> guard = StudioFieldMenu.Guard(property.serializedObject.targetObject, property.propertyPath);
            PopulatePreset(menu, target, guard);
            PopulateMassEdit(menu, target, guard, property.tooltip);
        }

        /// <summary>Adds commands to apply a whole section or interaction to several objects.</summary>
        /// <param name="menu">Context menu receiving update commands.</param>
        /// <param name="properties">All fields represented by the clicked header.</param>
        private static void Populate(GenericMenu menu, SerializedProperty[] properties)
        {
            ObjectFieldTarget target = ObjectFieldTarget.Create(properties);
            if (target == null)
                return;
            Func<bool>[] guards = Array.ConvertAll(properties, property => StudioFieldMenu.Guard(property.serializedObject.targetObject, property.propertyPath));
            Func<bool> guard = () => Array.TrueForAll(guards, check => check());
            PopulatePreset(menu, target, guard);
            if (properties.Length == 1)
                PopulateMassEdit(menu, target, guard, properties[0].tooltip);
        }

        /// <summary>Adds a command to edit this field on several prefabs.</summary>
        /// <param name="menu">Context menu receiving the property action.</param>
        /// <param name="target">Resolved serialized field.</param>
        /// <param name="guard">Check that the original field is still selected.</param>
        /// <param name="tooltip">Field hint shown in the batch editor.</param>
        private static void PopulateMassEdit(GenericMenu menu, ObjectFieldTarget target, Func<bool> guard, string tooltip)
        {
            GUIContent label = new GUIContent("Mass Edit", "Open this property across matching prefab interactions.");
            if (GUI.enabled && !EditorApplication.isPlayingOrWillChangePlaymode)
                menu.AddItem(label, false, () =>
                {
                    if (guard() && !EditorApplication.isPlayingOrWillChangePlaymode)
                        ObjectMassEditWindow.Open(target, tooltip);
                });
            else
                menu.AddDisabledItem(label);
        }

        /// <summary>Adds Update Same Preset for a field or section assigned to a group preset.</summary>
        /// <param name="menu">Context menu receiving the preset command.</param>
        /// <param name="target">Resolved field or section.</param>
        /// <param name="guard">Check that the original field or section is still selected.</param>
        private static void PopulatePreset(GenericMenu menu, ObjectFieldTarget target, Func<bool> guard)
        {
            if (GUI.enabled && !EditorApplication.isPlayingOrWillChangePlaymode && target.Preset != null)
                menu.AddItem(new GUIContent("Update Same Preset", "Copy these settings to matching cards that use this preset."), false,
                    () => Run(target, guard));
            else
                menu.AddDisabledItem(new GUIContent("Update Same Preset", "Import a settings-group preset for this field first."));
        }

        /// <summary>Runs the preset update if its original field is still selected.</summary>
        /// <param name="target">Captured field and interaction identity.</param>
        /// <param name="guard">Check that the menu still points to its original card.</param>
        private static void Run(ObjectFieldTarget target, Func<bool> guard)
        {
            if (!guard() || EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            List<string> skipped = new List<string>();
            int changed = Apply(target, skipped);
            string message = "Updated " + changed + " interaction cards.";
            if (skipped.Count > 0)
                Debug.LogWarning(message + " Skipped " + skipped.Count + " incompatible or unwritable targets:\n" + string.Join("\n", skipped));
            else
                Debug.Log(message);
            StudioFieldMenu.Notify(ObjectWorkspace.instance);
        }

        #endregion
        #region Batch

        /// <summary>Writes the selected fields to cards of the same type using the same preset.</summary>
        /// <param name="target">Copied settings and the card type and preset to match.</param>
        /// <param name="skipped">Reasons why individual cards could not be updated.</param>
        /// <returns>Number of cards that changed.</returns>
        private static int Apply(ObjectFieldTarget target, List<string> skipped)
        {
            // Group the asset changes and the open prefab stage in one Undo step.
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Update Same Preset Field");
            ObjectWorkspace workspace = ObjectWorkspace.instance;
            int changed = 0;
            try
            {
                foreach (string path in ObjectBatchPrefabs.Paths())
                {
                    GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (root == null)
                        continue;
                    bool dirty = false;
                    foreach (ObjectInteraction feature in root.GetComponentsInChildren<ObjectInteraction>(true))
                    {
                        if (feature.GetType() != target.Type || ObjectFieldTarget.PresetOf(feature, expected: target.Preset) != target.Preset)
                            continue;
                        if (!AssetDatabase.IsOpenForEdit(path))
                        {
                            skipped.Add(path + ": prefab is not writable.");
                            break;
                        }
                        if (TryApply(target, feature, out bool modified, out string warning))
                        {
                            dirty |= modified;
                            if (modified)
                                changed++;
                        }
                        else
                            skipped.Add(path + " / " + feature.InteractionName + ": " + warning);
                    }
                    if (!dirty)
                        continue;
                    Undo.FlushUndoRecordObjects();
                    PrefabUtility.SavePrefabAsset(root, out bool saved);
                    if (!saved)
                        throw new InvalidOperationException("Unity could not save " + path + ".");
                    RefreshStage(path, target, skipped);
                    if (workspace.Target.PrefabGuid == AssetDatabase.AssetPathToGUID(path))
                        ObjectFieldWorkspace.Rebase(workspace, target);
                }
            }
            finally
            {
                Undo.CollapseUndoOperations(group);
                UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
            }
            return changed;
        }

        /// <summary>Tries the new fields, checks the card, and saves the values only after validation.</summary>
        /// <param name="target">Copied values and their source references.</param>
        /// <param name="feature">Destination interaction.</param>
        /// <param name="changed">Whether the saved value actually differs.</param>
        /// <param name="warning">Reason the field could not be transferred.</param>
        /// <param name="checkPrepared">True to require that any helper components already exist.</param>
        /// <returns>True when the destination accepted the field.</returns>
        internal static bool TryApply(ObjectFieldTarget target, Component feature, out bool changed, out string warning, bool checkPrepared = false)
        {
            changed = false;
            warning = string.Empty;
            using SerializedObject data = new SerializedObject(feature);
            using SerializedObject original = new SerializedObject(feature);
            // This edit can only target fields and rows the card already has.
            foreach (ObjectFieldTarget field in target.Fields)
            {
                using SerializedProperty property = original.FindProperty(field.Path);
                if (!field.Value.Accepts(property))
                {
                    warning = "The corresponding field or array row is missing or has a different type: " + field.Path;
                    return false;
                }
            }
            bool trial = false;
            bool dirty = EditorUtility.IsDirty(feature);
            try
            {
                // Try the proposed values before creating an Undo record.
                foreach (ObjectFieldTarget field in target.Fields)
                    field.Value.Apply(data.FindProperty(field.Path), reference => MapReference(reference, target.Source, feature));
                trial = data.ApplyModifiedPropertiesWithoutUndo();
                if (!trial)
                    return true;
                if (!Validate(feature, out warning) || checkPrepared && !ValidatePrepared(feature, out warning))
                    return false;
            }
            catch (Exception exception)
            {
                warning = exception.Message;
                return false;
            }
            finally
            {
                if (trial)
                {
                    // Copy the original serialized values back, including broken object links.
                    data.Update();
                    foreach (ObjectFieldTarget field in target.Fields)
                        data.CopyFromSerializedProperty(original.FindProperty(field.Path));
                    data.ApplyModifiedPropertiesWithoutUndo();
                    if (!dirty && EditorUtility.IsPersistent(feature))
                        EditorUtility.ClearDirty(feature);
                }
            }
            // The trial was valid. Apply the same fields with Undo.
            Undo.RegisterCompleteObjectUndo(feature, "Update Interaction Field");
            data.Update();
            foreach (ObjectFieldTarget field in target.Fields)
                field.Value.Apply(data.FindProperty(field.Path), reference => MapReference(reference, target.Source, feature));
            changed = data.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(feature);
            if (!EditorUtility.IsPersistent(feature))
                PrefabUtility.RecordPrefabInstancePropertyModifications(feature);
            return true;
        }

        /// <summary>Validates the trial value using the same checks as workspace Apply.</summary>
        /// <param name="feature">Destination after its trial field update.</param>
        /// <param name="warning">First validation failure.</param>
        /// <returns>True when the interaction remains valid or is explicitly disabled.</returns>
        internal static bool Validate(Component feature, out string warning)
        {
            // Always check saved flags, even on a disabled Object Identity.
            if (feature is ObjectIdentity identity)
                return ObjectFlagRules.TryValidate(identity.AuthoredFlags, true, out warning);
            warning = string.Empty;
            if (feature is Behaviour behaviour && !behaviour.enabled)
                return true;
            return feature switch
            {
                ObjectSingleInteraction single => SingleInteractionDraft.Capture(single).TryValidate(single, out warning),
                ObjectExtendedInteraction extended => ExtendedInteractionDraft.Capture(extended).TryValidate(extended, out warning),
                ObjectHover hover => hover.TryValidate(out warning) && hover.ToolRequirement.TryValidate(out warning)
                    && hover.FlagChange.TryValidate(hover.gameObject, out warning) && hover.VisualEffect.TryValidate(false, out warning),
                _ => false
            };
        }

        #endregion
        #region Validation

        /// <summary>Checks for helpers and links added by Apply in Single Prefab.</summary>
        /// <param name="owner">Component holding the trial value.</param>
        /// <param name="warning">First dependency to prepare before the update.</param>
        /// <returns>True when this field can be saved using the existing prefab setup.</returns>
        internal static bool ValidatePrepared(Component owner, out string warning)
        {
            warning = string.Empty;
            if (owner is not ObjectInteraction feature || !feature.enabled)
                return true;
            switch (feature)
            {
                case ObjectEject eject when eject.Settings.Behavior == EjectBehavior.Impulse && eject.Settings.SelfEject
                    && eject.Settings.TemporaryPhysics && eject.GetComponent<Rigidbody>() == null:
                    warning = "Apply Temporary Physics in Single Prefab to prepare the required Rigidbody.";
                    return false;
                case ObjectOutline outline:
                    return outline.TryValidate(out warning);
                case ObjectSpawnManager manager:
                    if (!manager.TryValidate(out warning))
                        return false;
                    if (manager.Settings.Mode != SpawnManagementMode.CompletionRules)
                        return true;
                    // Completion bindings must already agree on the manager and its source prefab.
                    string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(manager.Settings.SourcePrefab));
                    foreach (SpawnCondition condition in manager.Settings.Conditions)
                        if (condition.SourceId != guid + ":" + ObjectWorkspaceTarget.FileId(condition.Source)
                            || !condition.Source.TryResolveCompletionRoot(condition.SourceId, out _))
                        {
                            warning = "Apply the spawn source and conditions in Single Prefab to prepare their completion bindings.";
                            return false;
                        }
                    return true;
                default:
                    return true;
            }
        }

        #endregion

        #region Local References

        /// <summary>Looks up the corresponding local reference on the destination prefab.</summary>
        /// <param name="reference">Captured object or asset reference.</param>
        /// <param name="source">Interaction owning local source references.</param>
        /// <param name="destination">Interaction receiving the field.</param>
        /// <returns>The original external asset or an unambiguous local counterpart.</returns>
        internal static UnityEngine.Object MapReference(UnityEngine.Object reference, Component source, Component destination)
        {
            // Keep shared assets and references outside the source root.
            Transform origin = reference switch { GameObject item => item.transform, Component component => component.transform, _ => null };
            if (reference == null || source == null || origin == null || !origin.IsChildOf(source.transform.root))
                return reference;
            if (destination == null)
                throw new InvalidOperationException("Save the prefab before copying its local references.");
            if (reference == source)
                return destination;
            Transform sourceRoot = source.transform.root;
            Transform destinationRoot = destination.transform.root;
            if (sourceRoot == destinationRoot)
                return reference;
            string sourcePath = PrefabStageUtility.GetPrefabStage(source.gameObject)?.assetPath ?? AssetDatabase.GetAssetPath(source);
            string destinationPath = PrefabStageUtility.GetPrefabStage(destination.gameObject)?.assetPath ?? AssetDatabase.GetAssetPath(destination);
            bool samePrefab = sourcePath.Length > 0 && sourcePath == destinationPath;
            // Within one prefab, the stage and asset share the same child order and file IDs.
            Transform mapped = samePrefab
                ? HoverHierarchy.Resolve(destinationRoot, HoverHierarchy.Path(sourceRoot, origin))
                : MatchBranch(origin, sourceRoot, destinationRoot);
            if (mapped == null)
                throw new InvalidOperationException("No unique local hierarchy for " + AnimationUtility.CalculateTransformPath(origin, sourceRoot) + ".");
            if (reference is GameObject)
                return mapped.gameObject;
            if (reference is Transform)
                return mapped;
            Component[] matches = mapped.GetComponents(reference.GetType());
            if (samePrefab)
            {
                long id = ObjectWorkspaceTarget.FileId(reference);
                foreach (Component candidate in matches)
                    if (id != 0 && ObjectWorkspaceTarget.FileId(candidate) == id)
                        return candidate;
            }
            else if (reference is ObjectInteraction interaction)
            {
                ObjectInteraction selected = null;
                foreach (Component candidate in matches)
                    if (candidate is ObjectInteraction other && other.InteractionName == interaction.InteractionName)
                    {
                        if (selected != null)
                            throw new InvalidOperationException("Ambiguous local interaction: " + interaction.InteractionName);
                        selected = other;
                    }
                if (selected != null)
                    return selected;
            }
            else if (matches.Length == 1)
                return matches[0];
            throw new InvalidOperationException("No unique local counterpart for " + reference.name + ".");
        }

        /// <summary>Finds one matching branch at each hierarchy level on a different prefab.</summary>
        /// <param name="origin">Transform owning the reference.</param>
        /// <param name="sourceRoot">Source prefab root.</param>
        /// <param name="destinationRoot">Destination prefab root.</param>
        /// <returns>Unique named counterpart, or null when the path is missing or ambiguous.</returns>
        private static Transform MatchBranch(Transform origin, Transform sourceRoot, Transform destinationRoot)
        {
            if (origin == sourceRoot)
                return destinationRoot;
            Transform parent = MatchBranch(origin.parent, sourceRoot, destinationRoot);
            if (parent == null)
                return null;
            // The name must identify exactly one child at this level.
            Transform match = null;
            for (int index = 0; index < parent.childCount; index++)
            {
                Transform child = parent.GetChild(index);
                if (child.name != origin.name)
                    continue;
                if (match != null)
                    return null;
                match = child;
            }
            return match;
        }

        /// <summary>Applies the same fields to matching cards if the saved prefab is open.</summary>
        /// <param name="path">Prefab asset just saved.</param>
        /// <param name="target">Transferred field.</param>
        /// <param name="skipped">Receives incompatible stage-only configurations.</param>
        private static void RefreshStage(string path, ObjectFieldTarget target, List<string> skipped)
        {
            PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage == null || stage.assetPath != path)
                return;
            foreach (ObjectInteraction feature in stage.prefabContentsRoot.GetComponentsInChildren<ObjectInteraction>(true))
                if (feature.GetType() == target.Type && ObjectFieldTarget.PresetOf(feature, expected: target.Preset) == target.Preset
                    && !TryApply(target, feature, out _, out string warning))
                    skipped.Add(path + " (open stage): " + warning);
        }

        #endregion
        #endregion
    }
}
