using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatOnASkateboard.StudioIdentity.Editor
{
    /// <summary>Saves the files and loaded values needed for Apply recovery, Undo, and Redo.</summary>
    internal sealed class ObjectFlagCommitSnapshot
    {
        #region Types

        /// <summary>Stores one asset or metadata file as it was on disk.</summary>
        private sealed class FileState
        {
            internal readonly string Path;
            internal readonly byte[] Bytes;

            #region Methods

            /// <summary>Reads the file or records its absence for restoration.</summary>
            /// <param name="path">Path relative to the project root.</param>
            internal FileState(string path)
            {
                Path = path;
                Bytes = File.Exists(path) ? File.ReadAllBytes(path) : null;
            }

            #endregion
        }

        /// <summary>Stores an owner's loaded values and save state, including unsaved edits.</summary>
        private sealed class OwnerState
        {
            internal readonly string Path;
            internal readonly string Id;
            internal readonly string Json;
            internal readonly bool Dirty;
            internal readonly UnityEngine.Object LiveOwner;
            internal readonly bool StageDirty;
            internal readonly List<SelectionState> Selections = new List<SelectionState>();

            #region Methods

            /// <summary>Saves a loaded object or component so recovery can restore its current values.</summary>
            /// <param name="path">Asset or scene path.</param>
            /// <param name="owner">Loaded object or component.</param>
            /// <param name="live">Whether this is the copy in the open Prefab Stage.</param>
            internal OwnerState(string path, UnityEngine.Object owner, bool live = false)
            {
                Path = path;
                Id = ObjectFlagAssetAccess.Id(owner);
                Json = EditorJsonUtility.ToJson(owner);
                Dirty = EditorUtility.IsDirty(owner);
                LiveOwner = live ? owner : null;
                StageDirty = live && owner is Component component && component.gameObject.scene.isDirty;
            }

            #endregion
        }

        /// <summary>Stores the flag IDs needed to reconnect references after restoring their assets.</summary>
        private sealed class SelectionState
        {
            internal readonly ObjectFlagField Field;
            internal readonly string[] References;
            internal readonly EntityId[] Identifiers;

            #region Methods

            /// <summary>Records the saved flag IDs and the stored reference IDs for each slot.</summary>
            /// <param name="field">Flag field in this Apply step.</param>
            /// <param name="property">Current property on the loaded owner.</param>
            internal SelectionState(ObjectFlagField field, SerializedProperty property)
            {
                Field = field;
                References = ObjectFlagStorage.Read(property, field.Portable).Select(flag => flag != null
                    ? GlobalObjectId.GetGlobalObjectIdSlow(flag).ToString() : string.Empty).ToArray();
                // Keep Unity's raw reference IDs for slots without a valid flag.
                Identifiers = new EntityId[References.Length];
                for (int index = 0; index < Identifiers.Length; index++)
                    Identifiers[index] = ObjectFlagStorage.Reference(property, field.Portable, index)?.objectReferenceEntityIdValue ?? default;
            }

            #endregion
        }

        #endregion
        #region State

        private readonly List<FileState> files = new List<FileState>();
        private readonly List<OwnerState> owners = new List<OwnerState>();
        private readonly HashSet<string> selectionPrefabs = new HashSet<string>();

        #endregion
        #region Methods
        #region Capture

        /// <summary>Saves affected files and loaded objects before or after Apply.</summary>
        /// <param name="paths">Asset paths touched by Apply, including new ones.</param>
        /// <param name="fields">Flag fields changed by Apply.</param>
        /// <returns>Snapshot of the files and the loaded values needed for recovery.</returns>
        internal static ObjectFlagCommitSnapshot Capture(IEnumerable<string> paths, ObjectFlagField[] fields)
        {
            ObjectFlagCommitSnapshot snapshot = new ObjectFlagCommitSnapshot();
            foreach (string path in paths.Distinct())
            {
                snapshot.files.Add(new FileState(path));
                snapshot.files.Add(new FileState(path + ".meta"));
                ObjectFlagField[] selections = fields.Where(field => field.AssetPath == path).ToArray();
                // For ordinary prefab references, restore just the edited fields when possible.
                if (path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase) && selections.Length > 0
                    && selections.All(field => !field.Portable && field.Missing == 0
                        && (!field.Multiple || field.Flags.All(flag => flag != null)))
                    && !AssetDatabase.LoadAllAssetsAtPath(path).Any(asset => asset is ObjectFlag))
                    snapshot.selectionPrefabs.Add(path);
                Scene scene = SceneManager.GetSceneByPath(path);
                // Closed scenes already have all their state on disk.
                if (!File.Exists(path) || path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase) && (!scene.IsValid() || !scene.isLoaded))
                    continue;
                ObjectFlagAssetAccess.Visit(path, owner =>
                {
                    OwnerState state = new OwnerState(path, owner);
                    using SerializedObject data = new SerializedObject(owner);
                    foreach (ObjectFlagField field in fields.Where(field => field.AssetPath == path && field.OwnerId == state.Id))
                    {
                        SerializedProperty property = data.FindProperty(field.PropertyPath);
                        if (property != null)
                            state.Selections.Add(new SelectionState(field, property));
                    }
                    snapshot.owners.Add(state);
                    ObjectFlagField[] controlled = fields.Where(field => field.AssetPath == path && field.OwnerId == state.Id).ToArray();
                    // Track the open Prefab Stage copy as well as the saved object.
                    if (controlled.Length > 0 && ObjectFlagPrefabStage.Resolve(owner, path) is Component mirror)
                    {
                        OwnerState live = new OwnerState(path, mirror, true);
                        using SerializedObject stage = new SerializedObject(mirror);
                        foreach (ObjectFlagField field in controlled)
                            if (stage.FindProperty(field.PropertyPath) is SerializedProperty property)
                                live.Selections.Add(new SelectionState(field, property));
                        snapshot.owners.Add(live);
                    }
                    return false;
                });
            }
            return snapshot;
        }

        /// <summary>Checks whether Undo or Redo still starts from the expected files and prefab fields.</summary>
        /// <returns>True when the files or edited fields match the snapshot.</returns>
        internal bool MatchesFiles()
        {
            return files.All(state => selectionPrefabs.Contains(state.Path) ? File.Exists(state.Path)
                : state.Bytes == null ? !File.Exists(state.Path)
                    : File.Exists(state.Path) && File.ReadAllBytes(state.Path).AsSpan().SequenceEqual(state.Bytes))
                && selectionPrefabs.All(MatchesSelections);
        }

        /// <summary>Checks the saved flag fields in prefabs that can be restored field by field.</summary>
        /// <param name="path">Prefab to check.</param>
        /// <returns>True when every changed field still has the expected location and values.</returns>
        private bool MatchesSelections(string path)
        {
            Dictionary<string, OwnerState> expected = owners.Where(state => state.Path == path
                && ReferenceEquals(state.LiveOwner, null) && state.Selections.Count > 0).ToDictionary(state => state.Id);
            int resolved = 0;
            bool matches = true;
            ObjectFlagAssetAccess.Visit(path, owner =>
            {
                if (!expected.TryGetValue(ObjectFlagAssetAccess.Id(owner), out OwnerState state))
                    return false;
                using SerializedObject data = new SerializedObject(owner);
                // Compare exact locations, slot counts, and reference IDs.
                foreach (SelectionState selection in state.Selections)
                {
                    SerializedProperty property = data.FindProperty(selection.Field.PropertyPath);
                    if (property == null || ObjectFlagLabels.Path(property) != selection.Field.Label)
                    {
                        matches = false;
                        continue;
                    }
                    List<ObjectFlag> values = ObjectFlagStorage.Read(property, false);
                    if (values.Count != selection.References.Length)
                    {
                        matches = false;
                        continue;
                    }
                    for (int index = 0; index < values.Count; index++)
                        matches &= values[index] != null
                            ? GlobalObjectId.GetGlobalObjectIdSlow(values[index]).ToString() == selection.References[index]
                            : selection.References[index].Length == 0
                                && ObjectFlagStorage.Reference(property, false, index).objectReferenceEntityIdValue == selection.Identifiers[index];
                }
                resolved++;
                return false;
            });
            return matches && resolved == expected.Count;
        }

        #endregion
        #region Restore

        /// <summary>Restores the saved files, then reconnects the loaded objects and stage copies.</summary>
        internal void Restore()
        {
            HashSet<string> imported = new HashSet<string>();
            // Restore metadata with each file so recreated flags keep their GUIDs.
            foreach (FileState state in files)
                if (selectionPrefabs.Contains(state.Path))
                    continue;
                else if (state.Bytes == null)
                {
                    if (File.Exists(state.Path))
                        File.Delete(state.Path);
                    imported.Add(state.Path.EndsWith(".meta", StringComparison.Ordinal) ? state.Path.Substring(0, state.Path.Length - 5) : state.Path);
                }
                else if (!File.Exists(state.Path) || !File.ReadAllBytes(state.Path).AsSpan().SequenceEqual(state.Bytes))
                {
                    File.WriteAllBytes(state.Path, state.Bytes);
                    imported.Add(state.Path.EndsWith(".meta", StringComparison.Ordinal) ? state.Path.Substring(0, state.Path.Length - 5) : state.Path);
                }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            // Import restored assets before looking up the flags they contain.
            foreach (string path in imported.Where(File.Exists))
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
            foreach (IGrouping<string, OwnerState> asset in owners.Where(state => ReferenceEquals(state.LiveOwner, null)).GroupBy(state => state.Path))
            {
                Scene scene = SceneManager.GetSceneByPath(asset.Key);
                if (asset.Key.EndsWith(".unity", StringComparison.OrdinalIgnoreCase) && (!scene.IsValid() || !scene.isLoaded))
                    continue;
                ObjectFlagAssetAccess.Visit(asset.Key, owner =>
                {
                    OwnerState state = asset.FirstOrDefault(candidate => candidate.Id == ObjectFlagAssetAccess.Id(owner));
                    if (state == null)
                        return false;
                    if (selectionPrefabs.Contains(asset.Key))
                        return RestoreSelections(state, owner);
                    // Import already restored clean prefabs, including their unresolved references.
                    if (!state.Dirty && asset.Key.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                        return false;
                    RestoreOwner(state, owner);
                    return false;
                }, selectionPrefabs.Contains(asset.Key));
            }
            foreach (OwnerState state in owners.Where(state => state.LiveOwner != null))
                if (selectionPrefabs.Contains(state.Path))
                {
                    RestoreSelections(state, state.LiveOwner);
                    RestoreStageState(state, (Component)state.LiveOwner);
                }
                else
                    RestoreOwner(state, state.LiveOwner);
            ObjectFlagCatalog.Invalidate();
            CatOnASkateboard.StudioColors.Editor.StudioSourceChanges.Notify();
        }

        /// <summary>Restores only the flag fields changed by this step in a prefab.</summary>
        /// <param name="state">Saved flag values for the owner.</param>
        /// <param name="owner">Saved prefab component or its open stage copy.</param>
        /// <returns>True when the restored fields changed the owner.</returns>
        private static bool RestoreSelections(OwnerState state, UnityEngine.Object owner)
        {
            if (state.Selections.Count == 0)
                return false;
            using SerializedObject data = new SerializedObject(owner);
            foreach (SelectionState selection in state.Selections)
            {
                SerializedProperty property = data.FindProperty(selection.Field.PropertyPath);
                if (property == null)
                    throw new InvalidOperationException("An Undo flag field no longer exists: " + selection.Field.Location);
                ObjectFlagStorage.Write(property, false, selection.References.Select(reference =>
                    GlobalObjectId.TryParse(reference, out GlobalObjectId identity)
                        ? GlobalObjectId.GlobalObjectIdentifierToObjectSlow(identity) as ObjectFlag : null).ToArray());
                // Preserve the saved raw ID for slots that had no resolved flag.
                for (int index = 0; index < selection.References.Length; index++)
                    if (selection.References[index].Length == 0)
                        ObjectFlagStorage.Reference(property, false, index).objectReferenceEntityIdValue = selection.Identifiers[index];
            }
            return data.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Restores all saved values on a loaded owner and reconnects its flag assets.</summary>
        /// <param name="state">Saved owner values and flag references.</param>
        /// <param name="owner">Still-loaded destination.</param>
        private static void RestoreOwner(OwnerState state, UnityEngine.Object owner)
        {
            EditorJsonUtility.FromJsonOverwrite(state.Json, owner);
            using SerializedObject data = new SerializedObject(owner);
            // Resolve flags again by global ID because recovery may have recreated their assets.
            foreach (SelectionState selection in state.Selections)
            {
                SerializedProperty property = data.FindProperty(selection.Field.PropertyPath);
                if (property == null)
                    continue;
                for (int index = 0; index < selection.References.Length; index++)
                    if (GlobalObjectId.TryParse(selection.References[index], out GlobalObjectId identity))
                        ObjectFlagStorage.Reference(property, selection.Field.Portable, index).objectReferenceValue
                            = GlobalObjectId.GlobalObjectIdentifierToObjectSlow(identity);
            }
            data.ApplyModifiedPropertiesWithoutUndo();
            if (owner is Component component && !EditorUtility.IsPersistent(owner))
                RestoreStageState(state, component);
            else if (state.Dirty)
                EditorUtility.SetDirty(owner);
            else
                EditorUtility.ClearDirty(owner);
        }

        /// <summary>Restores the stage's saved or dirty state after restoring its flag fields.</summary>
        /// <param name="state">Saved owner and stage state.</param>
        /// <param name="owner">Loaded scene or stage component.</param>
        private static void RestoreStageState(OwnerState state, Component owner)
        {
            if (!ReferenceEquals(state.LiveOwner, null) && !state.StageDirty
                && PrefabStageUtility.GetPrefabStage(owner.gameObject) is PrefabStage stage)
                stage.ClearDirtiness();
            else
                EditorSceneManager.MarkSceneDirty(owner.gameObject.scene);
        }

        #endregion
        #endregion
    }
}
