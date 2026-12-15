using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.StudioIdentity.Editor
{
    /// <summary>Saves the Studio Identity draft across assets and records it as one Undo step.</summary>
    internal static class ObjectFlagDraftCommit
    {
        #region Methods
        #region Apply

        /// <summary>Saves edits from all tabs together and keeps the draft available on failure.</summary>
        /// <param name="session">Draft to save.</param>
        /// <param name="warning">Explains validation, save, or recovery problems.</param>
        /// <returns>True when there is nothing to write or all edits were saved.</returns>
        internal static bool Apply(ObjectFlagDraftSession session, out string warning)
        {
            warning = string.Empty;
            if (!session.HasChanges)
                return true;
            ObjectFlagCommitSnapshot before = null;
            try
            {
                Validate(session);
                // Save the old files and field values before writing any edits.
                Dictionary<ObjectFlag, string> paths = NewPaths(session);
                string[] affected = AffectedPaths(session).Concat(paths.Values).Distinct().ToArray();
                ObjectFlagField[] fields = session.Selections.Where(entry => entry.Changed).Select(entry => entry.Field).ToArray();
                before = ObjectFlagCommitSnapshot.Capture(affected, fields);
                Dictionary<ObjectFlag, ObjectFlag> created = CreateDefinitions(session, paths);
                WriteDefinitions(session);
                WriteSelections(session, created);
                // Save group names separately from the flags assigned to them.
                foreach (ObjectFlagGroupDraft group in session.Groups.Where(entry => entry.Changed))
                {
                    group.Source.Groups = new List<string>(group.Values);
                    EditorUtility.SetDirty(group.Source);
                    ObjectFlagAssetAccess.Save(group.Source);
                }
                DeleteDefinitions(session);
                // Keep both states for Undo and Redo before clearing the draft.
                ObjectFlagCommitSnapshot after = ObjectFlagCommitSnapshot.Capture(affected, fields);
                ObjectFlagCommitHistory.Record(before, after);
                session.Reset();
                ObjectFlagCatalog.Invalidate();
                CatOnASkateboard.StudioColors.Editor.StudioSourceChanges.Notify();
                return true;
            }
            catch (Exception exception)
            {
                warning = "Apply failed. The draft is available: " + exception.Message;
                // A failed write may have already changed files. Put back the saved state.
                if (before != null)
                    try
                    {
                        before.Restore();
                    }
                    catch (Exception recovery)
                    {
                        warning += " Recovery failed: " + recovery.Message;
                    }
                return false;
            }
        }

        /// <summary>Checks names, write access, and source changes before saving the draft.</summary>
        /// <param name="session">Draft to check.</param>
        private static void Validate(ObjectFlagDraftSession session)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop Play mode before applying flag changes.");
            // Check the final names, then compare each type of edit with its saved source state.
            HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (ObjectFlag flag in session.Flags)
                if (!session.Definition(flag).TryValidate(out string issue) || !names.Add(session.Definition(flag).DisplayName))
                    throw new InvalidOperationException(issue.Length > 0 ? issue : "Flag names must be unique.");
            foreach (ObjectFlagDefinitionDraft entry in session.Definitions.Where(entry => entry.Changed && !entry.Created))
                if (entry.Source == null || JsonUtility.ToJson(entry.Source) != entry.Baseline)
                    throw new InvalidOperationException("A flag changed outside this tool. Discard to reload its current values.");
            foreach (ObjectFlagGroupDraft entry in session.Groups.Where(entry => entry.Changed))
                if (entry.Source == null || !entry.Source.Groups.SequenceEqual(entry.Baseline))
                    throw new InvalidOperationException("Group definitions changed outside this tool. Discard to reload them.");
            foreach (string path in AffectedPaths(session))
                if (!ObjectFlagAssetAccess.Writable(path))
                    throw new InvalidOperationException("This asset is read-only: " + path);
            foreach (ObjectFlagSelectionDraft entry in session.Selections.Where(entry => entry.Changed))
                if (!entry.Field.Visit((owner, property) =>
                {
                    if (property.contentHash.ToString() != entry.Baseline || ObjectFlagLabels.Path(property, entry.Field.Portable) != entry.Field.Label)
                        throw new InvalidOperationException("A flag selection changed outside this tool: " + entry.Field.Location);
                    ObjectFlagPrefabStage.Validate(entry.Field, property);
                    return false;
                }))
                    throw new InvalidOperationException("An edited field no longer exists: " + entry.Field.Location);
            HashSet<ObjectFlag> deleted = new HashSet<ObjectFlag>(session.Definitions.Where(entry => entry.Deleted && !entry.Created).Select(entry => entry.Source));
            if (deleted.Count > 0)
            {
                // Scan again in case a reference appeared after the user reviewed deletion.
                ObjectFlagScan scan = ObjectFlagProject.Scan(true, true, false);
                if (!scan.Complete || scan.Fields.Any(field => session.Values(field).Any(deleted.Contains)))
                    throw new InvalidOperationException("Flag uses changed after deletion was staged. Refresh and review the deletion again.");
            }
            // Taking a main asset to the trash also removes its subassets.
            foreach (ObjectFlag flag in deleted)
                if (AssetDatabase.IsMainAsset(flag) && AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(flag))
                    .Any(asset => asset != null && (asset is not ObjectFlag definition || !deleted.Contains(definition))))
                    throw new InvalidOperationException("The flag file contains unselected subassets: " + AssetDatabase.GetAssetPath(flag));
        }

        /// <summary>Lists existing files Apply needs to check and back up.</summary>
        /// <param name="session">Draft about to be saved.</param>
        /// <returns>Distinct project-relative paths.</returns>
        private static IEnumerable<string> AffectedPaths(ObjectFlagDraftSession session)
        {
            return session.Definitions.Where(entry => entry.Changed && !entry.Created).Select(entry => AssetDatabase.GetAssetPath(entry.Source))
                .Concat(session.Selections.Where(entry => entry.Changed).Select(entry => entry.Field.AssetPath))
                .Concat(session.Groups.Where(entry => entry.Changed).Select(entry => AssetDatabase.GetAssetPath(entry.Source))).Distinct();
        }

        /// <summary>Chooses a different save path for each new flag before taking the snapshot.</summary>
        /// <param name="session">Draft containing new flags.</param>
        /// <returns>Asset path for each temporary flag.</returns>
        private static Dictionary<ObjectFlag, string> NewPaths(ObjectFlagDraftSession session)
        {
            Dictionary<ObjectFlag, string> paths = new Dictionary<ObjectFlag, string>();
            HashSet<string> reserved = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (ObjectFlagDefinitionDraft entry in session.Definitions.Where(entry => entry.Created && !entry.Deleted))
            {
                string path = ObjectFlagCatalog.NewAssetPath(entry.Working.DisplayName);
                string candidate = path;
                // Unity knows existing files. Also check paths reserved by this Apply.
                for (int suffix = 2; !reserved.Add(candidate); suffix++)
                    candidate = AssetDatabase.GenerateUniqueAssetPath(Path.GetDirectoryName(path).Replace('\\', '/') + "/"
                        + Path.GetFileNameWithoutExtension(path) + " " + suffix + ".asset");
                paths.Add(entry.Identity, candidate);
            }
            return paths;
        }

        #endregion
        #region Writing

        /// <summary>Creates new flag assets from draft copies so references can be saved.</summary>
        /// <param name="session">Draft containing new flags.</param>
        /// <param name="paths">Reserved paths.</param>
        /// <returns>Saved assets indexed by the temporary flags they replace.</returns>
        private static Dictionary<ObjectFlag, ObjectFlag> CreateDefinitions(ObjectFlagDraftSession session, Dictionary<ObjectFlag, string> paths)
        {
            Dictionary<ObjectFlag, ObjectFlag> created = new Dictionary<ObjectFlag, ObjectFlag>();
            foreach (ObjectFlagDefinitionDraft entry in session.Definitions.Where(entry => entry.Created && !entry.Deleted))
            {
                ObjectFlag flag = UnityEngine.Object.Instantiate(entry.Working);
                flag.hideFlags = HideFlags.None;
                flag.name = Path.GetFileNameWithoutExtension(paths[entry.Identity]);
                AssetDatabase.CreateAsset(flag, paths[entry.Identity]);
                ObjectFlagAssetAccess.Save(flag);
                created.Add(entry.Identity, flag);
            }
            return created;
        }

        /// <summary>Updates the saved definitions in place so their references still work.</summary>
        /// <param name="session">Draft containing definition edits.</param>
        private static void WriteDefinitions(ObjectFlagDraftSession session)
        {
            foreach (ObjectFlagDefinitionDraft entry in session.Definitions.Where(entry => entry.Changed && !entry.Created && !entry.Deleted))
            {
                JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(entry.Working), entry.Source);
                EditorUtility.SetDirty(entry.Source);
                ObjectFlagAssetAccess.Save(entry.Source);
            }
        }

        /// <summary>Saves field edits by asset and replaces draft flags with their saved references.</summary>
        /// <param name="session">Draft containing field edits.</param>
        /// <param name="created">Saved assets for flags created by this Apply.</param>
        private static void WriteSelections(ObjectFlagDraftSession session, Dictionary<ObjectFlag, ObjectFlag> created)
        {
            foreach (IGrouping<string, ObjectFlagSelectionDraft> asset in session.Selections.Where(entry => entry.Changed).GroupBy(entry => entry.Field.AssetPath))
            {
                // Open each asset once and apply all changed fields on each owner together.
                Dictionary<string, ObjectFlagSelectionDraft[]> owners = asset.GroupBy(entry => entry.Field.OwnerId).ToDictionary(group => group.Key, group => group.ToArray());
                int resolved = 0;
                ObjectFlagAssetAccess.Visit(asset.Key, owner =>
                {
                    if (!owners.TryGetValue(ObjectFlagAssetAccess.Id(owner), out ObjectFlagSelectionDraft[] entries))
                        return false;
                    using SerializedObject data = new SerializedObject(owner);
                    foreach (ObjectFlagSelectionDraft entry in entries)
                    {
                        SerializedProperty property = data.FindProperty(entry.Field.PropertyPath);
                        if (property == null)
                            throw new InvalidOperationException("An edited field no longer exists: " + entry.Field.Location);
                        ObjectFlag[] values = entry.Values.Select(flag => flag != null && created.TryGetValue(flag, out ObjectFlag replacement) ? replacement : flag).ToArray();
                        ObjectFlagStorage.Write(property, entry.Field.Portable, values);
                        // Keep an open Prefab Stage up to date with the field just saved.
                        ObjectFlagPrefabStage.Write(entry.Field, owner, values);
                        resolved++;
                    }
                    return data.ApplyModifiedPropertiesWithoutUndo();
                }, true);
                if (resolved != asset.Count())
                    throw new InvalidOperationException("An edited owner no longer exists: " + asset.Key);
            }
        }

        /// <summary>Removes definitions only after every staged reference update has been saved.</summary>
        /// <param name="session">Draft that lists the definitions to remove.</param>
        private static void DeleteDefinitions(ObjectFlagDraftSession session)
        {
            foreach (IGrouping<string, ObjectFlagDefinitionDraft> asset in session.Definitions.Where(entry => entry.Deleted && !entry.Created)
                .GroupBy(entry => AssetDatabase.GetAssetPath(entry.Source)))
                if (asset.Any(entry => AssetDatabase.IsMainAsset(entry.Source)))
                {
                    if (!AssetDatabase.MoveAssetToTrash(asset.Key))
                        throw new IOException("Could not remove flag file: " + asset.Key);
                }
                else
                {
                    // Remove selected subassets in place when the main asset stays.
                    foreach (ObjectFlagDefinitionDraft entry in asset)
                    {
                        AssetDatabase.RemoveObjectFromAsset(entry.Source);
                        UnityEngine.Object.DestroyImmediate(entry.Source, true);
                    }
                    UnityEngine.Object main = AssetDatabase.LoadMainAssetAtPath(asset.Key);
                    EditorUtility.SetDirty(main);
                    ObjectFlagAssetAccess.Save(main);
                }
        }

        #endregion
        #endregion
    }
}
