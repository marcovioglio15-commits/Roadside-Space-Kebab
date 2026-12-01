using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Applies whole-interaction changes on isolated prefab contents, one asset at a time.</summary>
    internal static class ObjectInteractionBatch
    {
        #region Types

        /// <summary>Operation supported by the interaction batch tab.</summary>
        internal enum Operation { Add, Remove, ImportPreset }

        /// <summary>Identifies one eligible prefab root or exact existing component.</summary>
        internal sealed class Row
        {
            internal readonly string Path;
            internal readonly string Guid;
            internal readonly string Route;
            internal readonly long OwnerId;
            internal readonly int ComponentIndex;
            internal readonly GUIContent Label;
            internal readonly string Search;

            #region Methods

            /// <summary>Records the exact component slot in addition to the persistent file ID.</summary>
            /// <param name="path">Saved prefab path.</param>
            /// <param name="guid">Saved prefab identity.</param>
            /// <param name="root">Persistent prefab root.</param>
            /// <param name="feature">Existing component, or null for a root addition.</param>
            /// <param name="index">Exact same-type index in the saved hierarchy.</param>
            internal Row(string path, string guid, GameObject root, ObjectInteraction feature, int index = 0)
            {
                Path = path;
                Guid = guid;
                ComponentIndex = index;
                Route = feature == null ? string.Empty : HoverHierarchy.Path(root.transform, feature.transform);
                OwnerId = feature == null ? 0 : ObjectWorkspaceTarget.FileId(feature);
                string title = feature == null ? root.name : ObjectMassEditIndex.Describe(root.transform, feature);
                Label = new GUIContent(title, path);
                Search = path + " " + title;
            }

            #endregion
        }

        #endregion
        #region Methods
        #region Index

        /// <summary>Finds compatible root additions or existing components for the selected operation.</summary>
        /// <param name="type">Registered interaction type.</param>
        /// <param name="operation">Operation controlling row eligibility.</param>
        /// <returns>Rows in project path and hierarchy order.</returns>
        internal static List<Row> Scan(Type type, Operation operation)
        {
            List<Row> result = new List<Row>();
            foreach (string path in ObjectBatchPrefabs.Paths())
            {
                GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (root == null)
                    continue;
                string guid = AssetDatabase.AssetPathToGUID(path);
                if (operation == Operation.Add)
                {
                    if (root.GetComponent<Canvas>() == null && ObjectStructureChanges.CanAdd(root, type, out _))
                        result.Add(new Row(path, guid, root, null));
                    continue;
                }
                // Multiple components of the same type may have different settings on one branch.
                foreach (Component component in root.GetComponentsInChildren(type, true))
                    if (component is ObjectInteraction feature && feature.GetType() == type && feature.GetComponentInParent<Canvas>(true) == null)
                    {
                        int index = Array.IndexOf(feature.GetComponents(type), feature);
                        Row row = new Row(path, guid, root, feature, index);
                        if (row.OwnerId != 0)
                            result.Add(row);
                    }
            }
            return result;
        }

        #endregion
        #region Apply

        /// <summary>Applies the selected operation and records a single file-backed Undo step.</summary>
        /// <param name="rows">Explicitly selected destinations.</param>
        /// <param name="type">Registered interaction type to add, remove or configure.</param>
        /// <param name="operation">Action chosen in the batch tab.</param>
        /// <param name="preset">Common project preset for an import.</param>
        /// <param name="workspace">Retained workspace checked for unsaved changes.</param>
        /// <param name="warnings">Receives blocked destinations and save errors.</param>
        /// <returns>Number of interactions changed on successfully saved prefabs.</returns>
        internal static int Apply(IEnumerable<Row> rows, Type type, Operation operation, ScriptableObject preset,
            ObjectWorkspace workspace, List<string> warnings)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || ObjectInteractionCatalog.Find(type).Type == null
                || operation == Operation.ImportPreset && (!EditorUtility.IsPersistent(preset) || !ObjectInteractionBatchPreset.Matches(preset, type)))
                return 0;
            List<ObjectInteractionBatchHistory.Change> changes = new List<ObjectInteractionBatchHistory.Change>();
            Row[] selected = rows.ToArray();
            Dictionary<string, string> blocked = operation == Operation.Remove ? ObjectInteractionBatchReferences.Find(selected) : null;
            int changed = 0;
            // Each prefab is committed only after all of its checked rows have passed validation.
            foreach (IGrouping<string, Row> group in selected.GroupBy(row => row.Guid))
            {
                string path = group.First().Path;
                if (blocked != null && blocked.TryGetValue(path, out string reference))
                    warnings.Add(path + ": " + reference);
                else
                    changed += ApplyPrefab(group, type, operation, preset, workspace, changes, warnings);
            }
            if (changes.Count > 0)
            {
                ObjectInteractionBatchHistory.Record(changes);
                StudioSourceChanges.Notify();
            }
            return changed;
        }

        /// <summary>Loads one writable asset into an isolated scene and saves the complete verified result.</summary>
        /// <param name="rows">Checked rows belonging to the same prefab GUID.</param>
        /// <param name="type">Exact interaction component type.</param>
        /// <param name="operation">Selected operation.</param>
        /// <param name="preset">Optional settings source.</param>
        /// <param name="workspace">Live Studio draft state.</param>
        /// <param name="changes">Receives a disk snapshot for Undo after a successful save.</param>
        /// <param name="warnings">Receives the failure if this prefab was skipped.</param>
        /// <returns>Number of rows saved for this prefab.</returns>
        private static int ApplyPrefab(IGrouping<string, Row> rows, Type type, Operation operation, ScriptableObject preset, ObjectWorkspace workspace,
            List<ObjectInteractionBatchHistory.Change> changes, List<string> warnings)
        {
            string path = AssetDatabase.GUIDToAssetPath(rows.Key);
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            GameObject preview = null;
            byte[] baseline = null;
            bool saving = false;
            try
            {
                if (!ObjectAuthoringSave.TryValidate(asset, out string warning))
                    throw new InvalidOperationException(warning);
                if (ObjectBatchPrefabs.Stage(path)?.scene.isDirty == true || EditorUtility.IsDirty(asset) || ObjectPendingChanges.HasForPrefab(workspace, rows.Key))
                    throw new InvalidOperationException("Apply or discard this prefab's pending changes first.");
                // Verify saved slots before opening isolated contents. A changed index cannot redirect a write.
                foreach (Row row in rows)
                {
                    if (row.Path != path)
                        throw new InvalidOperationException("This prefab moved. Refresh the results.");
                    if (operation == Operation.Add)
                        continue;
                    ObjectInteraction feature = Resolve(asset, row, type);
                    if (feature == null || ObjectWorkspaceTarget.FileId(feature) != row.OwnerId || EditorUtility.IsDirty(feature))
                        throw new InvalidOperationException("An interaction changed since the scan. Refresh the results.");
                }
                baseline = File.ReadAllBytes(path);
                preview = PrefabUtility.LoadPrefabContents(path);
                int count = Edit(preview, path, rows, type, operation, preset);
                saving = true;
                PrefabUtility.SaveAsPrefabAsset(preview, path, out bool saved);
                if (!saved)
                    throw new IOException("Unity could not save the modified prefab.");
                byte[] result = File.ReadAllBytes(path);
                if (baseline.AsSpan().SequenceEqual(result))
                    return 0;
                changes.Add(new ObjectInteractionBatchHistory.Change(rows.Key, baseline, result));
                return count;
            }
            catch (Exception exception)
            {
                string message = exception.Message;
                // Unity can finish part of a write before reporting an importer error.
                if (saving && baseline != null)
                    try
                    {
                        ObjectInteractionBatchHistory.Restore(path, baseline);
                    }
                    catch (Exception recovery)
                    {
                        message += " Recovery failed: " + recovery.Message;
                    }
                warnings.Add((path.Length == 0 ? rows.First().Path : path) + ": " + message);
                return 0;
            }
            finally
            {
                if (preview != null)
                    PrefabUtility.UnloadPrefabContents(preview);
            }
        }

        /// <summary>Applies one operation entirely inside the isolated prefab hierarchy.</summary>
        /// <param name="root">Loaded prefab contents.</param>
        /// <param name="path">Original asset path for destination bindings.</param>
        /// <param name="rows">Verified component identities.</param>
        /// <param name="type">Selected catalog type.</param>
        /// <param name="operation">Operation to execute.</param>
        /// <param name="preset">Asset used by Import Preset.</param>
        /// <returns>Number of components edited.</returns>
        private static int Edit(GameObject root, string path, IEnumerable<Row> rows, Type type, Operation operation, ScriptableObject preset)
        {
            if (operation == Operation.Add)
            {
                if (!ObjectStructureChanges.CanAdd(root, type, out string warning))
                    throw new InvalidOperationException(warning);
                ObjectInteractionBatchPreset.Prepare(ObjectStructureChanges.Create(root, type, false), path);
                return 1;
            }
            HashSet<ObjectInteraction> targets = new HashSet<ObjectInteraction>();
            foreach (Row row in rows)
            {
                ObjectInteraction feature = Resolve(root, row, type);
                if (feature == null)
                    throw new InvalidOperationException("A selected interaction could not be resolved in the prefab.");
                targets.Add(feature);
            }
            if (operation == Operation.Remove && !ObjectStructureChanges.CanRemove(root, targets, out string reason))
                throw new InvalidOperationException(reason);
            foreach (ObjectInteraction target in targets)
                if (operation == Operation.ImportPreset)
                    ObjectInteractionBatchPreset.Apply(preset, target, path);
                else
                {
                    UnityEngine.Object.DestroyImmediate(target);
                    if (target != null)
                        throw new InvalidOperationException("Unity blocked removal of a required interaction.");
                }
            return targets.Count;
        }

        /// <summary>Locates the same-type component at the verified sibling route.</summary>
        /// <param name="root">Saved or isolated prefab root.</param>
        /// <param name="row">Selected route and component index.</param>
        /// <param name="type">Exact component type requested by the operation.</param>
        /// <returns>The component, or null when the route no longer matches.</returns>
        private static ObjectInteraction Resolve(GameObject root, Row row, Type type)
        {
            Transform node = HoverHierarchy.Resolve(root.transform, row.Route);
            if (node == null)
                return null;
            Component[] components = node.GetComponents(type);
            return row.ComponentIndex < components.Length && components[row.ComponentIndex]?.GetType() == type
                ? (ObjectInteraction)components[row.ComponentIndex] : null;
        }

        #endregion
        #endregion
    }
}
