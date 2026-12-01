using System;
using System.Collections.Generic;
using CatOnASkateboard.StudioColors.Editor;
using CatOnASkateboard.StudioIdentity;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Applies one field to matching prefab interactions with native Undo and per-target validation.</summary>
    [InitializeOnLoad]
    internal static class ObjectFieldBatch
    {
        #region Methods
        #region Menu

        /// <summary>Registers prefab operations on the common Studio field menu.</summary>
        static ObjectFieldBatch()
        {
            // Other tools keep Copy/Paste even when a field has no interaction mapping.
            StudioFieldMenu.Populate += Populate;
            StudioFieldGroup.Populate += Populate;
        }

        /// <summary>Adds batch commands only for fields that map to an interaction component.</summary>
        /// <param name="menu">Shared field menu.</param>
        /// <param name="property">Clicked draft, preset or component field.</param>
        private static void Populate(GenericMenu menu, SerializedProperty property)
        {
            ObjectFieldTarget target = ObjectFieldTarget.Create(property);
            if (target == null)
                return;
            Func<bool> guard = StudioFieldMenu.Guard(property.serializedObject.targetObject, property.propertyPath);
            PopulatePreset(menu, target, guard);
            PopulateMassEdit(menu, target, guard, property.tooltip);
        }

        /// <summary>Adds atomic batch operations for a section or complete interaction.</summary>
        /// <param name="menu">Context menu receiving update commands.</param>
        /// <param name="properties">All fields represented by the clicked header.</param>
        private static void Populate(GenericMenu menu, SerializedProperty[] properties)
        {
            // Resolution happens only when opening the context menu, never during ordinary repaint.
            ObjectFieldTarget target = ObjectFieldTarget.Create(properties);
            if (target == null)
                return;
            Func<bool>[] guards = Array.ConvertAll(properties, property => StudioFieldMenu.Guard(property.serializedObject.targetObject, property.propertyPath));
            Func<bool> guard = () => Array.TrueForAll(guards, check => check());
            PopulatePreset(menu, target, guard);
            if (properties.Length == 1)
                PopulateMassEdit(menu, target, guard, properties[0].tooltip);
        }

        /// <summary>Opens a single property with its captured value and matching prefab scope.</summary>
        /// <param name="menu">Context menu receiving the property action.</param>
        /// <param name="target">Resolved serialized field.</param>
        /// <param name="guard">Original selection check for the delayed menu callback.</param>
        /// <param name="tooltip">Original field explanation shown inside the batch editor.</param>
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

        /// <summary>Keeps preset propagation available for individual fields and complete sections.</summary>
        /// <param name="menu">Context menu receiving the preset command.</param>
        /// <param name="target">Resolved field or section.</param>
        /// <param name="guard">Original source selection check.</param>
        private static void PopulatePreset(GenericMenu menu, ObjectFieldTarget target, Func<bool> guard)
        {
            if (GUI.enabled && !EditorApplication.isPlayingOrWillChangePlaymode && target.Preset != null)
                menu.AddItem(new GUIContent("Update Same Preset", "Copy only this field to matching interactions using the selected preset."), false,
                    () => Run(target, guard));
            else
                menu.AddDisabledItem(new GUIContent("Update Same Preset", "Import a settings-group preset for this field first."));
        }

        /// <summary>Runs a delayed field update only while its original source is still selected.</summary>
        /// <param name="target">Captured field and interaction identity.</param>
        /// <param name="guard">Source selection lifetime check.</param>
        private static void Run(ObjectFieldTarget target, Func<bool> guard)
        {
            // A stale context menu must never redirect writes to a newly selected interaction.
            if (!guard() || EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            List<string> skipped = new List<string>();
            int changed = Apply(target, skipped);
            string message = "Updated " + changed + " interaction fields.";
            if (skipped.Count > 0)
                Debug.LogWarning(message + " Skipped " + skipped.Count + " incompatible or unwritable targets:\n" + string.Join("\n", skipped));
            else
                Debug.Log(message);
            StudioFieldMenu.Notify(ObjectWorkspace.instance);
        }

        #endregion
        #region Batch

        /// <summary>Changes matching fields without importing presets or replacing other component settings.</summary>
        /// <param name="target">Source field and target component type.</param>
        /// <param name="skipped">Receives precise reasons for rejected targets.</param>
        /// <returns>The number of components whose field changed.</returns>
        private static int Apply(ObjectFieldTarget target, List<string> skipped)
        {
            // Persistent prefab objects support native Undo without keeping isolated prefab scenes loaded.
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Update Same Preset Field");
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
                    if (AssetDatabase.GetAssetPath(ObjectWorkspace.instance.Target.Resolve()) == path)
                        ObjectFieldWorkspace.Rebase(ObjectWorkspace.instance, target);
                }
            }
            finally
            {
                // One native Undo step covers this field update, including any open stage mirrors.
                Undo.CollapseUndoOperations(group);
                UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
            }
            return changed;
        }

        /// <summary>Validates a field proposal before recording its final persistent edit.</summary>
        /// <param name="target">Typed source value and reference context.</param>
        /// <param name="feature">Destination interaction.</param>
        /// <param name="changed">Whether the saved value actually differs.</param>
        /// <param name="warning">Reason the field could not be transferred.</param>
        /// <param name="checkPrepared">Whether to require prefab dependencies already prepared by the workspace.</param>
        /// <returns>True when the destination accepted the field.</returns>
        internal static bool TryApply(ObjectFieldTarget target, Component feature, out bool changed, out string warning, bool checkPrepared = false)
        {
            // Missing array rows remain untouched; mass updates never grow an unrelated recipe implicitly.
            changed = false;
            warning = string.Empty;
            using SerializedObject data = new SerializedObject(feature);
            using SerializedObject original = new SerializedObject(feature);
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
                // Trial writes are restored even when reference mapping or component validation fails.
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
                    // Copy native data back, including missing reference metadata that resolves as null in C#.
                    data.Update();
                    foreach (ObjectFieldTarget field in target.Fields)
                        data.CopyFromSerializedProperty(original.FindProperty(field.Path));
                    data.ApplyModifiedPropertiesWithoutUndo();
                    if (!dirty && EditorUtility.IsPersistent(feature))
                        EditorUtility.ClearDirty(feature);
                }
            }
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

        /// <summary>Checks the same feature dependencies used by ordinary Apply.</summary>
        /// <param name="feature">Destination after its trial field update.</param>
        /// <param name="warning">First validation failure.</param>
        /// <returns>True when the interaction remains valid or is explicitly disabled.</returns>
        internal static bool Validate(Component feature, out string warning)
        {
            // Identity membership remains a saved configuration even when its component is disabled.
            if (feature is ObjectIdentity identity)
                return ObjectFlagRules.TryValidate(identity.AuthoredFlags, true, out warning);
            // Disabled unfinished configurations remain editable through the same rules as the tool.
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

        /// <summary>Checks dependencies normally prepared by the single-prefab Apply path.</summary>
        /// <param name="owner">Component holding the trial value.</param>
        /// <param name="warning">Receives the first dependency requiring preparation.</param>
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
                    // Spawn conditions depend on IDs written to both the manager and its source prefab.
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

        /// <summary>Remaps references inside the source prefab to the equivalent destination hierarchy.</summary>
        /// <param name="reference">Captured object or asset reference.</param>
        /// <param name="source">Interaction owning local source references.</param>
        /// <param name="destination">Interaction receiving the field.</param>
        /// <returns>The original external asset or an unambiguous local counterpart.</returns>
        internal static UnityEngine.Object MapReference(UnityEngine.Object reference, Component source, Component destination)
        {
            // Asset references such as flags, meshes, materials and output prefabs retain their identity.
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
            // Reject repeated sibling names rather than redirecting a local reference to the first match.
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

        /// <summary>Mirrors only the changed field into an open prefab stage while preserving pending workspace proposals.</summary>
        /// <param name="path">Prefab asset just saved.</param>
        /// <param name="target">Transferred field.</param>
        /// <param name="skipped">Receives incompatible stage-only configurations.</param>
        private static void RefreshStage(string path, ObjectFieldTarget target, List<string> skipped)
        {
            // Stage objects have different instance identities from the saved prefab asset.
            PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage == null || stage.assetPath != path)
                return;
            foreach (ObjectInteraction feature in stage.prefabContentsRoot.GetComponentsInChildren<ObjectInteraction>(true))
                if (feature.GetType() == target.Type && ObjectFieldTarget.PresetOf(feature, expected: target.Preset) == target.Preset
                    && !TryApply(target, feature, out bool changed, out string warning))
                    skipped.Add(path + " (open stage): " + warning);
            ObjectFieldWorkspace.Rebase(ObjectWorkspace.instance, target);
        }

        #endregion
        #endregion
    }
}
