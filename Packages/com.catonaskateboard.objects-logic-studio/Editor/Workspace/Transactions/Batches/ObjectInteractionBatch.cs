using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Adds, removes or updates cards on selected prefabs, saving each prefab separately.</summary>
    internal static class ObjectInteractionBatch
    {
        #region Types

        /// <summary>Actions available in the batch interaction tool.</summary>
        internal enum Operation { Add, Remove, ImportPreset }

        /// <summary>Identifies the prefab root or card represented by a result row.</summary>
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

            /// <summary>Saves the file ID and component position needed to find this card again.</summary>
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

        /// <summary>Lists prefab roots that can add the card or existing cards that can be edited.</summary>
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
                // Keep one row per card, even when several share the same type and object.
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

        /// <summary>Applies the operation to checked rows and records the saved files for Undo.</summary>
        /// <param name="rows">Explicitly selected destinations.</param>
        /// <param name="type">Registered interaction type to add, remove or configure.</param>
        /// <param name="operation">Action chosen in the batch tab.</param>
        /// <param name="preset">Common project preset for an import.</param>
        /// <param name="workspace">Main workspace checked for pending changes.</param>
        /// <param name="warnings">List of blocked prefabs and save errors.</param>
        /// <returns>Number of interactions changed on successfully saved prefabs.</returns>
        internal static int Apply(IEnumerable<Row> rows, Type type, Operation operation, ScriptableObject preset,
            ObjectWorkspace workspace, List<string> warnings)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || ObjectInteractionCatalog.Find(type).Type == null
                || operation is not (Operation.Add or Operation.Remove or Operation.ImportPreset)
                || operation == Operation.ImportPreset && (!EditorUtility.IsPersistent(preset) || !ObjectInteractionBatchPreset.Matches(preset, type)))
                return 0;
            List<ObjectInteractionBatchHistory.Change> changes = new List<ObjectInteractionBatchHistory.Change>();
            Row[] selected = rows.ToArray();
            Dictionary<string, string> blocked = operation == Operation.Remove ? ObjectInteractionBatchReferences.Find(selected) : null;
            int changed = 0;
            // Group by prefab so every checked row on that prefab is verified before it is saved.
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

        /// <summary>Checks and edits one prefab, then saves it if every selected change passed.</summary>
        /// <param name="rows">Checked rows belonging to the same prefab GUID.</param>
        /// <param name="type">Exact interaction component type.</param>
        /// <param name="operation">Selected operation.</param>
        /// <param name="preset">Optional settings source.</param>
        /// <param name="workspace">Live Studio draft state.</param>
        /// <param name="changes">List that receives the before and after files for Undo.</param>
        /// <param name="warnings">List that receives the reason a prefab was skipped.</param>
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
                // Check the saved file IDs before using the scan's component indices.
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
                // Restore the original file if Unity reported a failure after starting the save.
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

        /// <summary>Runs the operation inside the loaded prefab contents.</summary>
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
            // Resolve all selected cards before removing or importing any of them.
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

        /// <summary>Finds the component recorded at the scan's child path and index.</summary>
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
            return row.ComponentIndex >= 0 && row.ComponentIndex < components.Length && components[row.ComponentIndex]?.GetType() == type
                ? (ObjectInteraction)components[row.ComponentIndex] : null;
        }

        #endregion
        #endregion
    }
}
