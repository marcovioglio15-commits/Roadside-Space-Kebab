using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.StudioIdentity.Editor
{
    /// <summary>Keeps flag definitions, assignments, and group edits in memory until Apply.</summary>
    internal sealed class ObjectFlagDraftSession : ScriptableObject
    {
        #region Fields

        [Header("Draft")]
        [Tooltip("Draft flag definitions, including flags to create or delete.")]
        [SerializeField]
        private List<ObjectFlagDefinitionDraft> definitions = new List<ObjectFlagDefinitionDraft>();
        [Tooltip("Draft flag assignments and missing references to clean up.")]
        [SerializeField]
        private List<ObjectFlagSelectionDraft> selections = new List<ObjectFlagSelectionDraft>();
        [Tooltip("Draft group names for the Groups tab presets.")]
        [SerializeField]
        private List<ObjectFlagGroupDraft> groups = new List<ObjectFlagGroupDraft>();

        #endregion
        #region State

        private readonly Dictionary<ObjectFlag, ObjectFlagDefinitionDraft> definitionIndex = new Dictionary<ObjectFlag, ObjectFlagDefinitionDraft>();
        private readonly Dictionary<string, ObjectFlagSelectionDraft> selectionIndex = new Dictionary<string, ObjectFlagSelectionDraft>();
        private ObjectFlag[] catalog = Array.Empty<ObjectFlag>();
        private bool catalogDirty = true;
        private readonly HashSet<ObjectFlag> copies = new HashSet<ObjectFlag>();

        #endregion
        #region Properties

        /// <summary>Tells the tabs to reread the draft after an edit or refresh.</summary>
        internal event Action Changed;
        /// <summary>Whether any draft values still differ from the saved project.</summary>
        internal bool HasChanges { get; private set; }
        /// <summary>Counter used to refresh cached labels after draft changes.</summary>
        internal int Revision { get; private set; }
        /// <summary>Version that closes pickers opened on a previous draft.</summary>
        internal int Generation { get; private set; }
        /// <summary>Whether the window has released this draft.</summary>
        internal bool Released { get; private set; }
        /// <summary>Flag definitions being edited, created, or deleted.</summary>
        internal IReadOnlyList<ObjectFlagDefinitionDraft> Definitions => definitions;
        /// <summary>Fields with assignments or cleanup queued for Apply.</summary>
        internal IReadOnlyList<ObjectFlagSelectionDraft> Selections => selections;
        /// <summary>Group lists edited in tab presets.</summary>
        internal IReadOnlyList<ObjectFlagGroupDraft> Groups => groups;
        /// <summary>Flags available in the draft, sorted by their current names.</summary>
        internal IReadOnlyList<ObjectFlag> Flags
        {
            get
            {
                if (catalogDirty)
                {
                    // Blend saved and new flags, then drop flags queued for deletion.
                    catalog = ObjectFlagCatalog.Flags.Concat(definitions.Where(entry => entry.Created).Select(entry => entry.Identity))
                        .Where(flag => flag != null && !IsDeleted(flag)).Distinct()
                        .OrderBy(flag => Definition(flag).DisplayName, StringComparer.OrdinalIgnoreCase).ToArray();
                    catalogDirty = false;
                }
                return catalog;
            }
        }

        #endregion
        #region Methods
        #region Lifecycle

        /// <summary>Rebuilds draft lookups after Undo, Redo, or a script reload.</summary>
        internal void Restore()
        {
            // Close pickers that were opened before the draft was restored.
            Generation++;
            definitionIndex.Clear();
            selectionIndex.Clear();
            foreach (ObjectFlagDefinitionDraft entry in definitions)
                if (entry.Identity != null)
                {
                    definitionIndex[entry.Identity] = entry;
                    copies.Add(entry.Working);
                }
            foreach (ObjectFlagSelectionDraft entry in selections)
                selectionIndex[entry.Field.Key] = entry;
            Notify();
        }

        /// <summary>Updates the pending state and tells the tabs to refresh.</summary>
        internal void Notify()
        {
            HasChanges = definitions.Any(entry => entry.Changed) || selections.Any(entry => entry.Changed) || groups.Any(entry => entry.Changed);
            catalogDirty = true;
            Revision++;
            Changed?.Invoke();
        }

        /// <summary>Refreshes saved values when the draft has no pending edits.</summary>
        internal void RefreshSources()
        {
            if (!HasChanges)
            {
                // Refresh copies in place so Redo can still find the same objects.
                foreach (ObjectFlagDefinitionDraft entry in definitions)
                    if (!entry.Created && entry.Source != null && JsonUtility.ToJson(entry.Source) != entry.Baseline)
                    {
                        entry.Baseline = JsonUtility.ToJson(entry.Source);
                        JsonUtility.FromJsonOverwrite(entry.Baseline, entry.Working);
                    }
                selections.Clear();
                groups.Clear();
                selectionIndex.Clear();
            }
            Notify();
        }

        /// <summary>Drops all uncommitted changes when the user selects Discard.</summary>
        internal void Discard()
        {
            Reset();
        }

        /// <summary>Clears the draft and marks it closed so child windows stop using it.</summary>
        internal void Release()
        {
            Reset();
            Released = true;
        }

        /// <summary>Clears draft Undo and destroys the temporary flag copies after Apply or Discard.</summary>
        internal void Reset()
        {
            Undo.ClearUndo(this);
            // Remove Undo entries for these copies before destroying them.
            foreach (ObjectFlag copy in copies)
                if (copy != null && !EditorUtility.IsPersistent(copy))
                {
                    Undo.ClearUndo(copy);
                    DestroyImmediate(copy);
                }
            copies.Clear();
            definitions.Clear();
            selections.Clear();
            groups.Clear();
            definitionIndex.Clear();
            selectionIndex.Clear();
            Generation++;
            Notify();
        }

        #endregion
        #region Definitions

        /// <summary>Reads the current name, group, and description for a flag.</summary>
        /// <param name="flag">Saved flag or new draft flag.</param>
        /// <returns>The draft copy if present. Otherwise, the original flag.</returns>
        internal ObjectFlag Definition(ObjectFlag flag)
        {
            return flag != null && definitionIndex.TryGetValue(flag, out ObjectFlagDefinitionDraft entry) ? entry.Working : flag;
        }

        /// <summary>Checks whether the draft has queued a flag for deletion.</summary>
        /// <param name="flag">Definition to inspect.</param>
        /// <returns>True when deletion is staged.</returns>
        internal bool IsDeleted(ObjectFlag flag)
        {
            return flag != null && definitionIndex.TryGetValue(flag, out ObjectFlagDefinitionDraft entry) && entry.Deleted;
        }

        /// <summary>Gets a copy for editing the flag while leaving the saved definition in place.</summary>
        /// <param name="flag">Existing or pending flag.</param>
        /// <returns>The working copy stored in the draft.</returns>
        internal ObjectFlag Editable(ObjectFlag flag)
        {
            if (flag == null || IsDeleted(flag))
                throw new InvalidOperationException("This definition is no longer available.");
            if (definitionIndex.TryGetValue(flag, out ObjectFlagDefinitionDraft entry))
                return entry.Working;
            // Save the source values so Apply can detect edits made outside this tool.
            RequireWritable(AssetDatabase.GetAssetPath(flag));
            entry = new ObjectFlagDefinitionDraft { Source = flag, Working = Instantiate(flag), Baseline = JsonUtility.ToJson(flag) };
            entry.Working.hideFlags = HideFlags.HideAndDontSave;
            entry.Working.name = flag.name;
            copies.Add(entry.Working);
            definitions.Add(entry);
            definitionIndex.Add(flag, entry);
            return entry.Working;
        }

        /// <summary>Edits several flag definitions in one Undo step.</summary>
        /// <param name="flags">Definitions selected when the command opened.</param>
        /// <param name="edit">Change to make on each draft copy.</param>
        /// <param name="label">Undo label.</param>
        internal void Edit(IEnumerable<ObjectFlag> flags, Action<ObjectFlag> edit, string label)
        {
            // Get all writable copies before making the first edit.
            ObjectFlag[] working = flags.Where(flag => flag != null).Distinct().Select(Editable).ToArray();
            if (working.Length == 0)
                return;
            Undo.RecordObjects(working, label);
            foreach (ObjectFlag flag in working)
                edit(flag);
            Notify();
        }

        /// <summary>Creates a flag that appears in the draft pickers before it is saved.</summary>
        /// <param name="name">Unique display name.</param>
        /// <param name="group">Initial selector group.</param>
        /// <param name="description">Initial description.</param>
        /// <returns>The temporary flag that Apply will save as an asset.</returns>
        internal ObjectFlag Create(string name, string group, string description)
        {
            if (string.IsNullOrWhiteSpace(name) || Flags.Any(flag => string.Equals(Definition(flag).DisplayName, name.Trim(), StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("Choose a nonempty, unique flag name.");
            Undo.RecordObject(this, "Create identity flag draft");
            ObjectFlag flag = CreateInstance<ObjectFlag>();
            flag.hideFlags = HideFlags.HideAndDontSave;
            flag.DisplayName = name.Trim();
            flag.Group = group ?? string.Empty;
            flag.Description = description ?? string.Empty;
            copies.Add(flag);
            ObjectFlagDefinitionDraft entry = new ObjectFlagDefinitionDraft { Working = flag, Created = true };
            definitions.Add(entry);
            definitionIndex.Add(flag, entry);
            Notify();
            return flag;
        }

        /// <summary>Adds draft flags for Unity tags without a matching flag name.</summary>
        internal void ImportTags()
        {
            foreach (string tag in UnityEditorInternal.InternalEditorUtility.tags)
                if (!Flags.Any(flag => string.Equals(Definition(flag).DisplayName, tag, StringComparison.OrdinalIgnoreCase)))
                    Create(tag, "Imported", "Identity flag imported from " + tag + ".");
        }

        #endregion
        #region Groups

        /// <summary>Reads the current group names for a tab, including any draft edits.</summary>
        /// <param name="source">Preset owning named empty groups.</param>
        /// <returns>Draft names if edited, or names from the preset.</returns>
        internal IReadOnlyList<string> GroupNames(ObjectFlagGroupsPreset source)
        {
            return groups.Find(entry => entry.Source == source)?.Values ?? source.Groups;
        }

        /// <summary>Queues a group name change in one tab preset.</summary>
        /// <param name="source">Preset receiving group definitions on Apply.</param>
        /// <param name="edit">Change to make to the draft group list.</param>
        internal void EditGroups(ObjectFlagGroupsPreset source, Action<List<string>> edit)
        {
            RequireWritable(AssetDatabase.GetAssetPath(source));
            Undo.RecordObject(this, "Edit identity flag groups");
            ObjectFlagGroupDraft entry = groups.Find(candidate => candidate.Source == source);
            if (entry == null)
            {
                // Keep the original list to check again before Apply.
                entry = new ObjectFlagGroupDraft { Source = source, Baseline = new List<string>(source.Groups), Values = new List<string>(source.Groups) };
                groups.Add(entry);
            }
            edit(entry.Values);
            Notify();
        }

        #endregion
        #region Selections and Cleanup

        /// <summary>Reads the field's draft assignment or falls back to the last scan.</summary>
        /// <param name="field">Scanned selection.</param>
        /// <returns>The flags currently shown for the field.</returns>
        internal ObjectFlag[] Values(ObjectFlagField field)
        {
            return selectionIndex.TryGetValue(field.Key, out ObjectFlagSelectionDraft entry) ? entry.Values : field.Flags;
        }

        /// <summary>Counts missing slots still shown after a draft edit.</summary>
        /// <param name="field">Scanned selection.</param>
        /// <returns>Missing count from the draft when edited, or from the scan.</returns>
        internal int Missing(ObjectFlagField field)
        {
            return selectionIndex.ContainsKey(field.Key) ? field.Multiple ? Values(field).Count(flag => flag == null) : 0 : field.Missing;
        }

        /// <summary>Stages an edit to one flag field.</summary>
        /// <param name="field">Field found by the project scan.</param>
        /// <param name="values">Flags to assign on Apply.</param>
        /// <param name="cleanMissing">Whether to record cleanup even when the new flag values look the same.</param>
        internal void SetSelection(ObjectFlagField field, ObjectFlag[] values, bool cleanMissing = false)
        {
            SetSelections(new[] { (field, values, cleanMissing) }, "Edit identity flag selection");
        }

        /// <summary>Checks every edited field and adds the changes to the draft in one Undo step.</summary>
        /// <param name="changes">Fields to edit, flags to assign, and any cleanup requests.</param>
        /// <param name="label">Name of the draft Undo operation.</param>
        internal void SetSelections(IReadOnlyList<(ObjectFlagField Field, ObjectFlag[] Values, bool CleanMissing)> changes, string label)
        {
            if (changes.Count == 0)
                return;
            HashSet<string> checkedPaths = new HashSet<string>();
            // Check each file once before adding any edits.
            foreach ((ObjectFlagField field, ObjectFlag[] _, bool _) in changes)
            {
                if (!field.IsFlag)
                    throw new InvalidOperationException("Only identity flag fields can be edited here.");
                if (checkedPaths.Add(field.AssetPath))
                    RequireWritable(field.AssetPath);
            }
            Undo.RecordObject(this, label);
            foreach ((ObjectFlagField field, ObjectFlag[] values, bool cleanMissing) in changes)
                StoreSelection(field, values, cleanMissing);
            Notify();
        }

        /// <summary>Stores an edit after its field has passed the draft checks.</summary>
        /// <param name="field">Scanned field being changed.</param>
        /// <param name="values">Flags to assign on Apply.</param>
        /// <param name="cleanMissing">Whether this edit also clears broken references.</param>
        private void StoreSelection(ObjectFlagField field, ObjectFlag[] values, bool cleanMissing)
        {
            // Keep the hash from the first edit so later changes cannot hide an outside edit.
            if (!selectionIndex.TryGetValue(field.Key, out ObjectFlagSelectionDraft entry))
            {
                entry = new ObjectFlagSelectionDraft { Field = field, Baseline = field.ContentHash };
                selections.Add(entry);
                selectionIndex.Add(field.Key, entry);
            }
            entry.Values = field.Multiple ? values : new[] { values.FirstOrDefault() };
            entry.CleanMissing |= cleanMissing;
        }

        /// <summary>Queues missing flag references for cleanup from the selected scan results.</summary>
        /// <param name="fields">Validation results selected for cleanup.</param>
        internal void Clean(IEnumerable<ObjectFlagField> fields)
        {
            SetSelections(fields.Where(field => field.IsFlag && Missing(field) > 0)
                .Select(field => (field, Values(field).Where(flag => flag != null).ToArray(), true)).ToArray(), "Clean missing identity flags");
        }

        /// <summary>Finds usages and asks for confirmation before queuing a deletion.</summary>
        /// <param name="flags">Flags selected for removal.</param>
        /// <returns>True when there is nothing to remove or the deletion was added to the draft.</returns>
        internal bool Delete(IEnumerable<ObjectFlag> flags)
        {
            HashSet<ObjectFlag> targets = new HashSet<ObjectFlag>(flags.Where(flag => flag != null));
            if (targets.Count == 0)
                return true;
            ObjectFlagScan scan = ObjectFlagProject.Scan(true, true, false);
            if (!scan.Complete)
                throw new InvalidOperationException("A complete flag reference scan is required before deletion.");
            // Include uses in saved fields and changes already staged on those fields.
            ObjectFlagField[] uses = scan.Fields.Where(field => field.Flags.Any(targets.Contains) || Values(field).Any(targets.Contains)).ToArray();
            foreach (ObjectFlagField field in uses)
                RequireWritable(field.AssetPath);
            foreach (ObjectFlag flag in targets)
                Editable(flag);
            if (!ObjectFlagDeleteWindow.Confirm(targets, uses.ToList()))
                return false;
            StageDeletion(targets, uses);
            return true;
        }

        /// <summary>Queues the confirmed deletion and related field edits together for Undo.</summary>
        /// <param name="flags">Flags approved for removal.</param>
        /// <param name="uses">Fields found during the usage review.</param>
        internal void StageDeletion(IEnumerable<ObjectFlag> flags, IEnumerable<ObjectFlagField> uses)
        {
            HashSet<ObjectFlag> targets = new HashSet<ObjectFlag>(flags);
            foreach (ObjectFlag flag in targets)
                Editable(flag);
            Undo.IncrementCurrentGroup();
            int undo = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Stage identity flag deletion");
            try
            {
                // Remove the flags from saved fields and from any other pending assignments.
                foreach (ObjectFlagField field in uses)
                    SetSelection(field, Values(field).Where(flag => flag != null && !targets.Contains(flag)).ToArray());
                foreach (ObjectFlagSelectionDraft entry in selections.ToArray())
                    if (entry.Values.Any(targets.Contains))
                        SetSelection(entry.Field, entry.Values.Where(flag => flag != null && !targets.Contains(flag)).ToArray());
                Undo.RecordObject(this, "Stage identity flag deletion");
                foreach (ObjectFlag flag in targets)
                    definitionIndex[flag].Deleted = true;
                Notify();
            }
            finally
            {
                Undo.CollapseUndoOperations(undo);
            }
        }

        /// <summary>Stops a draft edit when its source file cannot be written.</summary>
        /// <param name="path">Source asset path.</param>
        private static void RequireWritable(string path)
        {
            if (!ObjectFlagAssetAccess.Writable(path))
                throw new InvalidOperationException("This asset is read-only: " + path);
        }

        #endregion
        #endregion
    }
}
