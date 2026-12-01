using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Saves one property on explicitly selected prefab components and mirrors it to a clean open stage.</summary>
    [InitializeOnLoad]
    internal static class ObjectMassEditTransaction
    {
        #region State

        private const string UndoLabel = "Apply bulk object settings";
        private static readonly Dictionary<int, (Type Type, string Path, List<ObjectMassEditIndex.Row> Rows)> history
            = new Dictionary<int, (Type, string, List<ObjectMassEditIndex.Row>)>();

        #endregion
        #region Methods
        #region Applying

        /// <summary>Persists native Undo and Redo for closed prefabs even after the Studio window closes.</summary>
        static ObjectMassEditTransaction()
        {
            Undo.undoRedoEvent += SaveUndo;
        }

        /// <summary>Validates and writes selected fields in a single Undo group.</summary>
        /// <param name="target">Exact property and proposed value.</param>
        /// <param name="rows">Selected rows from the current filter.</param>
        /// <param name="workspace">Single-prefab workspace whose pending drafts must be protected.</param>
        /// <param name="warnings">Receives reasons skipped prefabs or fields could not be saved.</param>
        /// <returns>Number of fields saved to disk.</returns>
        internal static int Apply(ObjectFieldTarget target, IEnumerable<ObjectMassEditIndex.Row> rows, ObjectWorkspace workspace, List<string> warnings)
        {
            // Each prefab has a nested rollback point. Successful saves become one user-visible Undo step.
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(UndoLabel);
            List<ObjectMassEditIndex.Row> changed = new List<ObjectMassEditIndex.Row>();
            try
            {
                foreach (IGrouping<string, ObjectMassEditIndex.Row> prefab in rows.GroupBy(row => row.AssetPath))
                    ApplyPrefab(target, prefab, workspace, changed, warnings);
            }
            finally
            {
                Undo.CollapseUndoOperations(group);
                Undo.IncrementCurrentGroup();
                if (changed.Count > 0)
                {
                    history[group] = (target.Type, target.Path, changed);
                    StudioSourceChanges.Notify();
                }
            }
            return changed.Count;
        }

        /// <summary>Saves all compatible selected rows belonging to one prefab.</summary>
        /// <param name="target">Property transfer shared by the batch.</param>
        /// <param name="rows">Selected component rows grouped by prefab path.</param>
        /// <param name="workspace">Single-prefab session retaining pending drafts.</param>
        /// <param name="changed">Receives only successfully saved rows.</param>
        /// <param name="warnings">Receives precise conflict and save diagnostics.</param>
        private static void ApplyPrefab(ObjectFieldTarget target, IGrouping<string, ObjectMassEditIndex.Row> rows, ObjectWorkspace workspace,
            List<ObjectMassEditIndex.Row> changed, List<string> warnings)
        {
            string path = rows.Key;
            GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            PrefabStage stage = ObjectBatchPrefabs.Stage(path);
            if (!StudioAssetWrites.CanWrite(root, out string warning) || stage != null && stage.scene.isDirty || EditorUtility.IsDirty(root))
            {
                warnings.Add(path + ": " + (warning.Length > 0 ? warning : "Save existing prefab edits before applying the batch."));
                return;
            }
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            List<ObjectMassEditIndex.Row> written = new List<ObjectMassEditIndex.Row>();
            byte[] baseline = null;
            try
            {
                Dictionary<long, Component> stageOwners = stage != null ? Owners(stage.prefabContentsRoot, target.Type) : null;
                string guid = AssetDatabase.AssetPathToGUID(path);
                List<ObjectMassEditIndex.Row> eligible = new List<ObjectMassEditIndex.Row>();
                // Check the prefab's initial state before any write can mark it dirty.
                foreach (ObjectMassEditIndex.Row row in rows)
                {
                    if (!CheckRow(target, row, workspace, guid, out warning))
                        warnings.Add(row.Label.text + " · " + path + ": " + warning);
                    else if (stageOwners != null && !stageOwners.ContainsKey(row.OwnerId))
                        warnings.Add(row.Label.text + " · " + path + ": The component is missing in Prefab Mode.");
                    else
                        eligible.Add(row);
                }
                // Stable component IDs protect sibling objects and repeated interactions of the same type.
                foreach (ObjectMassEditIndex.Row row in eligible)
                    if (!ObjectFieldBatch.TryApply(target, row.Owner, out bool modified, out warning, checkPrepared: true))
                        warnings.Add(row.Label.text + " · " + path + ": " + warning);
                    else if (modified)
                        written.Add(row);
                if (written.Count == 0)
                    return;
                // Mirror exact rows only. A mapping failure reverts this prefab before it reaches disk.
                if (stageOwners != null)
                    foreach (ObjectMassEditIndex.Row row in written)
                        if (!ObjectFieldBatch.TryApply(target, stageOwners[row.OwnerId], out _, out warning, checkPrepared: true))
                            throw new InvalidOperationException(warning);
                baseline = File.ReadAllBytes(path);
                Undo.FlushUndoRecordObjects();
                ObjectAuthoringSave.Save(root);
                stage?.ClearDirtiness();
                changed.AddRange(written);
            }
            catch (Exception exception)
            {
                Undo.RevertAllDownToGroup(group);
                stage?.ClearDirtiness();
                warning = exception.Message;
                try
                {
                    // A save can fail after modifying the prefab file. Restore its exact previous bytes.
                    if (baseline != null && !File.ReadAllBytes(path).AsSpan().SequenceEqual(baseline))
                    {
                        File.WriteAllBytes(path, baseline);
                        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                    }
                }
                catch (Exception recovery)
                {
                    warning += " Prefab recovery failed: " + recovery.Message;
                }
                warnings.Add(path + ": " + warning);
            }
        }

        /// <summary>Rejects changed, missing or concurrently edited destinations before trial updates.</summary>
        /// <param name="target">Exact field selected in the batch.</param>
        /// <param name="row">Indexed destination and expected saved value.</param>
        /// <param name="workspace">Single-prefab session holding active and parked drafts.</param>
        /// <param name="guid">Containing prefab identity.</param>
        /// <param name="warning">Receives the reason this row was excluded.</param>
        /// <returns>True when the same editable property still exists and matches the scan.</returns>
        private static bool CheckRow(ObjectFieldTarget target, ObjectMassEditIndex.Row row, ObjectWorkspace workspace, string guid, out string warning)
        {
            warning = "The property changed since the scan. Refresh the prefab results.";
            // A reimport or hierarchy edit must never redirect a previously checked row to a different component.
            if (row.Owner == null || AssetDatabase.GetAssetPath(row.Owner) != row.AssetPath
                || ObjectWorkspaceTarget.FileId(row.Owner) != row.OwnerId || EditorUtility.IsDirty(row.Owner))
                return false;
            if (ObjectPendingChanges.HasInteractionChanges(workspace, guid, row.OwnerId)
                || workspace.Structure.Exists(change => !change.Add && change.Target.PrefabGuid == guid && change.ComponentId == row.OwnerId))
            {
                warning = "Apply or discard this component's pending Single Prefab edits first.";
                return false;
            }
            using SerializedObject data = new SerializedObject(row.Owner);
            using SerializedProperty property = data.FindProperty(target.Path);
            if (property == null || property.contentHash != row.Hash || !ObjectMassEditVisibility.IsApplicable(property))
                return false;
            warning = string.Empty;
            return true;
        }

        #endregion
        #region Undo and Stage Resolution

        /// <summary>Persists the exact prefab assets changed by the native Undo or Redo step.</summary>
        /// <param name="info">Identity of the completed native history operation.</param>
        private static void SaveUndo(in UndoRedoInfo info)
        {
            if (info.undoName != UndoLabel || !history.TryGetValue(info.undoGroup, out (Type Type, string Path, List<ObjectMassEditIndex.Row> Rows) entry))
                return;
            // The edit may have been committed with no stage, or in a stage that has since been reopened.
            foreach (IGrouping<string, ObjectMassEditIndex.Row> prefab in entry.Rows.GroupBy(row => row.AssetPath))
            {
                try
                {
                    GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>(prefab.Key);
                    ObjectAuthoringSave.Save(root);
                    PrefabStage stage = ObjectBatchPrefabs.Stage(prefab.Key);
                    if (stage == null || stage.scene.isDirty)
                        continue;
                    Dictionary<long, Component> assets = Owners(root, entry.Type);
                    Dictionary<long, Component> mirrors = Owners(stage.prefabContentsRoot, entry.Type);
                    // Reconnect only the exact stage fields and keep a clean stage clean after synchronization.
                    foreach (ObjectMassEditIndex.Row row in prefab)
                        if (assets.TryGetValue(row.OwnerId, out Component source) && mirrors.TryGetValue(row.OwnerId, out Component mirror))
                            Mirror(entry.Path, source, mirror);
                    stage.ClearDirtiness();
                }
                catch (Exception exception)
                {
                    Debug.LogWarning("Could not save bulk edit Undo for " + prefab.Key + ": " + exception.Message);
                }
            }
            StudioSourceChanges.Notify();
        }

        /// <summary>Copies one restored field without adding a separate native history entry.</summary>
        /// <param name="path">Exact property in the Undo step.</param>
        /// <param name="source">Saved prefab component.</param>
        /// <param name="mirror">Stage component with the same local file ID.</param>
        private static void Mirror(string path, Component source, Component mirror)
        {
            using SerializedObject data = new SerializedObject(source);
            using SerializedObject stage = new SerializedObject(mirror);
            using SerializedProperty from = data.FindProperty(path);
            using SerializedProperty to = stage.FindProperty(path);
            if (from == null || to == null)
                return;
            new StudioPropertyValue(from).Apply(to, reference => ObjectFieldBatch.MapReference(reference, source, mirror));
            stage.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Indexes components of the requested type by their real local file IDs.</summary>
        /// <param name="root">Saved prefab or open stage root.</param>
        /// <param name="type">Exact component type selected by the batch.</param>
        /// <returns>Components keyed by nonzero local IDs.</returns>
        private static Dictionary<long, Component> Owners(GameObject root, Type type)
        {
            Dictionary<long, Component> result = new Dictionary<long, Component>();
            foreach (Component component in root.GetComponentsInChildren(type, true))
            {
                if (component.GetType() != type)
                    continue;
                long id = ObjectWorkspaceTarget.FileId(component);
                if (id != 0)
                    result.Add(id, component);
            }
            return result;
        }

        #endregion
        #endregion
    }
}
