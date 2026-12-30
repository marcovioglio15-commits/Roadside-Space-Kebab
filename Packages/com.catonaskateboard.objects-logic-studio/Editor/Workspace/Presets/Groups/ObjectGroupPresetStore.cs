using System;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Reads, imports and saves the values covered by a settings-group preset.</summary>
    internal static class ObjectGroupPresetStore
    {
        #region Methods

        #region Values

        /// <summary>Records the preset values and preview settings used to detect outside edits.</summary>
        /// <param name="preset">Group asset and its optional shared preview context.</param>
        /// <returns>Serialized preset and preview state, or an empty string for a missing preset.</returns>
        internal static string AssetStamp(ObjectGroupPreset preset)
        {
            return preset == null ? string.Empty : EditorJsonUtility.ToJson(preset) + (preset.Context != null ? EditorJsonUtility.ToJson(preset.Context) : string.Empty);
        }

        /// <summary>Copies the group's draft fields and records their local references.</summary>
        /// <param name="state">Workspace or group draft that supplies the settings.</param>
        /// <param name="group">Group listing the fields to copy.</param>
        /// <param name="localRoot">Root to use for local links when capturing a master, if supplied.</param>
        /// <returns>Preset values in the same order as the group's field paths.</returns>
        internal static ObjectPresetValue[] Capture(ObjectWorkspace state, ObjectGroupInfo group, Transform localRoot = null)
        {
            using SerializedObject data = new SerializedObject(state);
            Transform root = localRoot != null ? localRoot : state.Target.Resolve()?.transform.root;
            return Array.ConvertAll(group.Paths, path => ObjectPresetValue.Capture(data.FindProperty(path), root));
        }

        /// <summary>Checks that a preset has fields for the exact interaction section being edited.</summary>
        /// <param name="preset">Candidate group preset.</param>
        /// <param name="group">Destination group, including the interaction type.</param>
        /// <returns>True when the preset has a usable set of fields for this group.</returns>
        internal static bool Matches(ObjectGroupPreset preset, ObjectGroupInfo group)
        {
            return preset != null && preset.Group?.Paths != null && group?.Paths != null && preset.Group.Key == group.Key
                && preset.Values != null && preset.Values.Length == preset.Group.Paths.Length
                && Array.Exists(preset.Group.Paths, path => Array.IndexOf(group.Paths, path) >= 0);
        }

        /// <summary>Copies preset fields that are present in the destination group.</summary>
        /// <param name="preset">Reusable group preset.</param>
        /// <param name="state">Destination draft.</param>
        /// <param name="group">Group opened in the destination.</param>
        /// <param name="resolve">Optional callback to locate a preset reference on the destination.</param>
        /// <param name="allowMissing">True if a preview can show unresolved links.</param>
        /// <param name="recordUndo">True to record the draft change in Undo.</param>
        internal static void Import(ObjectGroupPreset preset, ObjectWorkspace state, ObjectGroupInfo group,
            Func<ObjectPresetLink, UnityEngine.Object> resolve = null, bool allowMissing = false, bool recordUndo = true)
        {
            if (!Matches(preset, group))
                throw new InvalidOperationException("Choose a preset for this settings group.");
            using SerializedObject data = new SerializedObject(state);
            Transform root = state.Target.Resolve()?.transform.root;
            // Older presets can fill the fields they know when a group gains an option.
            for (int index = 0; index < preset.Group.Paths.Length; index++)
            {
                string path = preset.Group.Paths[index];
                if (Array.IndexOf(group.Paths, path) >= 0)
                    preset.Values[index].Apply(data.FindProperty(path), root, resolve, allowMissing);
            }
            if (recordUndo)
                data.ApplyModifiedProperties();
            else
                data.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Serializes the draft group's values for comparison.</summary>
        /// <param name="state">Workspace or group draft that holds the values.</param>
        /// <param name="group">Group to compare.</param>
        /// <returns>The saved representation of the group's current values.</returns>
        internal static string Stamp(ObjectWorkspace state, ObjectGroupInfo group)
        {
            ObjectGroupPreset temporary = ScriptableObject.CreateInstance<ObjectGroupPreset>();
            try
            {
                temporary.Values = Capture(state, group);
                return EditorJsonUtility.ToJson(temporary);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(temporary);
            }
        }

        #endregion

        #region Assignments

        /// <summary>Builds the prefab and card key used by group assignments.</summary>
        /// <param name="feature">Prefab component or its open-stage counterpart.</param>
        /// <returns>The assignment-key prefix for this component.</returns>
        internal static string InteractionKey(ObjectInteraction feature)
        {
            ObjectInteraction persistent = ObjectFieldClipboard.Persistent(feature);
            ObjectWorkspaceTarget target = new ObjectWorkspaceTarget();
            target.Capture(persistent.gameObject, 0, requireWritable: false);
            return target.PrefabGuid + ":" + target.ObjectPath + ":" + ObjectWorkspaceTarget.FileId(persistent) + "|";
        }

        /// <summary>Finds the preset last imported into this group on the selected card.</summary>
        /// <param name="state">Persistent workspace.</param>
        /// <param name="group">Selected settings group.</param>
        /// <returns>The saved assignment or null for local settings.</returns>
        internal static ObjectGroupAssignment Assignment(ObjectWorkspace state, ObjectGroupInfo group)
        {
            string key = state.DraftKey + "|" + group.Key;
            return state.GroupPresets.Find(assignment => assignment.Key == key);
        }

        /// <summary>Records the preset assigned to the selected card's group.</summary>
        /// <param name="state">Persistent workspace.</param>
        /// <param name="group">Selected group.</param>
        /// <param name="preset">Imported or newly saved preset.</param>
        internal static void Assign(ObjectWorkspace state, ObjectGroupInfo group, ObjectGroupPreset preset)
        {
            string key = state.DraftKey + "|" + group.Key;
            state.GroupPresets.RemoveAll(assignment => assignment.Key == key);
            if (preset != null)
                state.GroupPresets.Add(new ObjectGroupAssignment { Key = key, Preset = preset, Baseline = AssetStamp(preset) });
            state.Persist();
        }

        /// <summary>Gets the assigned preset name shown on the group row.</summary>
        /// <param name="state">Persistent workspace.</param>
        /// <param name="group">Group shown in the overview.</param>
        /// <returns>A short source label.</returns>
        internal static string Summary(ObjectWorkspace state, ObjectGroupInfo group)
        {
            ObjectGroupAssignment assignment = Assignment(state, group);
            return assignment?.Preset != null ? assignment.Preset.name : "Local settings";
        }

        #endregion

        #region Assets

        /// <summary>Saves the current group fields and preview settings to a new preset.</summary>
        /// <param name="state">Group document supplying current values.</param>
        /// <param name="group">Selected group.</param>
        /// <returns>The saved preset or null when the file picker is cancelled.</returns>
        internal static ObjectGroupPreset SaveAs(ObjectWorkspace state, ObjectGroupInfo group)
        {
            string path = EditorUtility.SaveFilePanelInProject("Save group preset", group.Title, "asset", "Choose where to save this group.");
            if (string.IsNullOrEmpty(path))
                return null;
            path = AssetDatabase.GenerateUniqueAssetPath(path);
            ObjectGroupPreset preset = ScriptableObject.CreateInstance<ObjectGroupPreset>();
            preset.Group = ObjectWorkspace.Copy(group);
            preset.Values = Capture(state, group);
            AssetDatabase.CreateAsset(preset, path);
            preset.Context = ObjectPresetContext.Create(state, preset);
            EditorUtility.SetDirty(preset);
            AssetDatabase.SaveAssetIfDirty(preset);
            return preset;
        }

        /// <summary>Checks the preset version and local links before saving the group draft.</summary>
        /// <param name="preset">Preset receiving the values.</param>
        /// <param name="group">Expected settings group.</param>
        /// <param name="valuesSource">Document holding the values to save.</param>
        /// <param name="expected">Preset version captured before editing.</param>
        /// <param name="canSave">Whether local links were resolved on a sample.</param>
        /// <returns>The stamp of the newly saved preset.</returns>
        internal static string Write(ObjectGroupPreset preset, ObjectGroupInfo group, ObjectWorkspace valuesSource, string expected, bool canSave)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before applying the preset.");
            if (!canSave)
                throw new InvalidOperationException("Choose a sample interaction to resolve this preset's object links first.");
            if (preset == null || preset.Group.Key != group.Key)
                throw new InvalidOperationException("Choose a preset for this group.");
            if (AssetStamp(preset) != expected)
                throw new InvalidOperationException("This preset changed elsewhere. Discard to reload it.");
            ObjectPresetValue[] values = Capture(valuesSource, group);
            StudioAssetWrites.Save(preset, "Update group preset", () =>
            {
                preset.Group = ObjectWorkspace.Copy(group);
                preset.Values = values;
                ObjectPresetContext.Update(preset, valuesSource);
            });
            return AssetStamp(preset);
        }

        /// <summary>Applies layout fields to the saved group and refreshes the matching draft fields.</summary>
        /// <param name="preset">Preset receiving the selected layout.</param>
        /// <param name="group">Expected settings group.</param>
        /// <param name="document">Local settings copy that opened the layout.</param>
        /// <param name="proposal">Copy of the draft with the changed points.</param>
        /// <param name="paths">Exact layout fields to transfer.</param>
        /// <param name="fillThreshold">Optional Actual Item Fill threshold.</param>
        /// <param name="expected">Preset stamp captured before editing.</param>
        /// <param name="canSave">Whether local links were resolved on a sample.</param>
        /// <param name="baseline">Receives the applied group values for the settings window.</param>
        /// <returns>The stamp of the newly saved preset.</returns>
        internal static string WriteLayout(ObjectGroupPreset preset, ObjectGroupInfo group, ObjectWorkspace document, ObjectWorkspace proposal,
            string[] paths, int fillThreshold, string expected, bool canSave, out string baseline)
        {
            ObjectWorkspace saved = ScriptableObject.CreateInstance<ObjectWorkspace>();
            try
            {
                // Start from the saved preset, then copy over the points changed in the layout.
                ObjectWorkspaceDraft.Capture(document).Restore(saved);
                ObjectPresetContext.Apply(preset, saved);
                Import(preset, saved, group);
                ObjectSectionChanges.CopyFields(proposal, saved, paths, fillThreshold, updateBaseline: false);
                string stamp = Write(preset, group, saved, expected, canSave);
                baseline = Stamp(saved, group);
                ObjectSectionChanges.CopyFields(saved, document, paths, fillThreshold, updateBaseline: false);
                return stamp;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(saved);
            }
        }

        #endregion

        #endregion
    }
}
