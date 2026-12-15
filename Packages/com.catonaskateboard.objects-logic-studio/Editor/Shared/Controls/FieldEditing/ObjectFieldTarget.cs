using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Maps editor fields to the saved component fields used by Copy and Mass Edit.</summary>
    internal sealed class ObjectFieldTarget
    {
        #region State

        internal readonly Type Type;
        internal readonly UnityEngine.Object Preset;
        internal readonly Component Source;
        internal readonly string Path;
        internal readonly StudioPropertyValue Value;
        internal readonly ObjectFieldTarget[] Fields;

        #endregion

        #region Methods
        #region Mapping

        /// <summary>Saves one field and its source for a menu command that runs later.</summary>
        /// <param name="type">Exact interaction component type.</param>
        /// <param name="preset">Selected reusable asset, if assigned.</param>
        /// <param name="source">Source component used to remap local references.</param>
        /// <param name="path">Serialized component field path.</param>
        /// <param name="value">Copied value with its type and references.</param>
        internal ObjectFieldTarget(Type type, UnityEngine.Object preset, Component source, string path, StudioPropertyValue value)
        {
            Type = type;
            Preset = preset;
            Source = source;
            Path = path;
            Value = value;
            Fields = new[] { this };
        }

        /// <summary>Keeps the fields of a section together for one transfer.</summary>
        /// <param name="fields">Resolved fields sharing source, component type and preset.</param>
        private ObjectFieldTarget(ObjectFieldTarget[] fields)
        {
            Fields = fields;
            Type = fields[0].Type;
            Preset = fields[0].Preset;
            Source = fields[0].Source;
            Path = fields[0].Path;
            Value = fields[0].Value;
        }

        /// <summary>Prepares a transfer for fields from one card and preset.</summary>
        /// <param name="properties">Fields represented by the selected header.</param>
        /// <returns>A complete transfer or null when any field cannot be mapped.</returns>
        internal static ObjectFieldTarget Create(SerializedProperty[] properties)
        {
            if (properties.Length == 0)
                return null;
            List<ObjectFieldTarget> mapped = new List<ObjectFieldTarget>();
            foreach (SerializedProperty property in properties)
            {
                if (property == null)
                    return null;
                // The related settings already include these local references.
                if (property.name is "TargetIds" or "SourceIds")
                    continue;
                ObjectFieldTarget target = Create(property);
                if (target == null)
                    return null;
                mapped.Add(target);
            }
            ObjectFieldTarget[] fields = mapped.ToArray();
            if (fields.Length == 0)
                return null;
            foreach (ObjectFieldTarget field in fields)
                if (field.Type != fields[0].Type || field.Source != fields[0].Source || field.Preset != fields[0].Preset)
                    return null;
            return new ObjectFieldTarget(fields);
        }

        /// <summary>Maps a field from the workspace or a component Inspector.</summary>
        /// <param name="property">Clicked field.</param>
        /// <returns>A supported interaction field, or null for window navigation and unrelated settings.</returns>
        internal static ObjectFieldTarget Create(SerializedProperty property)
        {
            if (property == null)
                return null;
            if (property.serializedObject.targetObject is ObjectWorkspace workspace)
                return FromWorkspace(workspace, property);
            if (property.serializedObject.targetObject is ObjectInteraction interaction)
                return new ObjectFieldTarget(interaction.GetType(), PresetOf(interaction, property.propertyPath), interaction,
                    property.propertyPath, new StudioPropertyValue(property));
            return null;
        }

        /// <summary>Reads a workspace field and resolves local links before copying its value.</summary>
        /// <param name="workspace">Object workspace holding the draft.</param>
        /// <param name="property">Field selected in that draft.</param>
        /// <returns>Saved field mapping, or null if the field cannot be copied.</returns>
        private static ObjectFieldTarget FromWorkspace(ObjectWorkspace workspace, SerializedProperty property)
        {
            // The field's path identifies the draft it belongs to.
            string path = property.propertyPath;
            ObjectInteraction source;
            UnityEngine.Object preset;
            string snapshotPath;
            string runtimePath;
            if (path.StartsWith("Single.Draft.", StringComparison.Ordinal))
            {
                source = workspace.Single.Resolve(workspace.Target.Resolve());
                preset = GroupSource(workspace, property.propertyPath);
                snapshotPath = "Single." + path.Substring(13);
                runtimePath = RuntimePath(path.Substring(13), source);
            }
            else if (path.StartsWith("Extended.Draft.", StringComparison.Ordinal))
            {
                source = workspace.Extended.Resolve(workspace.Target.Resolve());
                preset = GroupSource(workspace, property.propertyPath);
                snapshotPath = "Extended." + path.Substring(15);
                snapshotPath = ResolveIds(snapshotPath);
                runtimePath = RuntimePath(snapshotPath.Substring(9), source);
            }
            else if (path == "Draft" || path.StartsWith("Draft.", StringComparison.Ordinal) || path.StartsWith("Binding.", StringComparison.Ordinal))
            {
                source = ObjectWorkspaceSession.Resolve(workspace);
                preset = GroupSource(workspace, property.propertyPath);
                snapshotPath = path == "Draft" ? "Hover" : path.StartsWith("Draft.", StringComparison.Ordinal) ? "Hover." + path.Substring(6) : path;
                runtimePath = path == "Draft" ? "configuration" : path.StartsWith("Draft.", StringComparison.Ordinal) ? "configuration." + path.Substring(6) : RuntimePath(path.Substring(8), source);
                if (path == "Binding.AnchorPath")
                {
                    snapshotPath = "Anchor";
                    runtimePath = "anchor";
                }
            }
            else
                return null;
            if (source == null || string.IsNullOrEmpty(runtimePath))
                return null;
            ObjectFieldSnapshot snapshot = ScriptableObject.CreateInstance<ObjectFieldSnapshot>();
            try
            {
                // Resolve local links before copying the field out of the draft.
                snapshot.hideFlags = HideFlags.HideAndDontSave;
                snapshot.Read(workspace, source);
                using SerializedObject data = new SerializedObject(snapshot);
                SerializedProperty field = data.FindProperty(snapshotPath);
                ObjectInteraction persistent = ObjectFieldClipboard.Persistent(source);
                return field != null ? new ObjectFieldTarget(source.GetType(), preset, persistent, runtimePath,
                    new StudioPropertyValue(field, reference => ObjectFieldBatch.MapReference(reference, source, persistent))) : null;
            }
            catch (InvalidOperationException exception)
            {
                Debug.LogWarning("This selection cannot be transferred yet: " + exception.Message);
                return null;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(snapshot);
            }
        }

        /// <summary>Finds the real reference field for a draft field that stores a local ID.</summary>
        /// <param name="path">Field path inside the copy prepared for transfer.</param>
        /// <returns>The equivalent path containing runtime references.</returns>
        private static string ResolveIds(string path)
        {
            // The ID and its rule use the same array index.
            if (path is "Extended.Unlock" or "Extended.AssemblyProduct")
                return path + ".Settings";
            path = path.Replace("Unlock.TargetId", "Unlock.Settings.Target").Replace("Unlock.ReplacementId", "Unlock.Settings.Replacement");
            path = path.Replace("OrdersCompletionId", "Orders.CompletionSource");
            path = Regex.Replace(path, @"Unlock\.SourceIds\.Array\.data\[(\d+)\]", "Unlock.Settings.Conditions.Array.data[$1].Source");
            return Regex.Replace(path, @"AssemblyProduct\.TargetIds\.Array\.data\[(\d+)\]", "AssemblyProduct.Settings.InteractionRules.Array.data[$1].Target");
        }

        /// <summary>Changes draft field names to the paths used on the saved component.</summary>
        /// <param name="path">Field path relative to one interaction draft.</param>
        /// <param name="source">Card that determines which input field to use.</param>
        /// <returns>The runtime field path.</returns>
        private static string RuntimePath(string path, ObjectInteraction source)
        {
            int split = path.IndexOf('.');
            string head = split < 0 ? path : path.Substring(0, split);
            string tail = split < 0 ? string.Empty : path.Substring(split);
            string mapped = head switch
            {
                "Name" => "interactionName",
                "Enabled" => "m_Enabled",
                "DrawGizmos" => "drawGizmos",
                "Action" => "action",
                "StartAction" => source is ObjectDialogue ? "startAction" : "action",
                "AdvanceAction" => "advanceAction",
                "ToolRequirement" => "toolRequirement",
                "FlagChange" => "flagChange",
                "VisualEffect" => "visualEffect",
                "InteractionText" => "interactionText",
                "Release" => "physics",
                "Throw" => "trajectory",
                _ => "settings"
            };
            if (head is "Unlock" or "AssemblyProduct" && tail.StartsWith(".Settings", StringComparison.Ordinal))
                tail = tail.Substring(9);
            return mapped + tail;
        }

        /// <summary>Finds the group preset last imported for a saved component field.</summary>
        /// <param name="interaction">Card that uses the settings group.</param>
        /// <param name="path">Optional field path to match to a group.</param>
        /// <param name="expected">Optional preset to match.</param>
        /// <returns>A matching group asset, or null for local settings.</returns>
        internal static UnityEngine.Object PresetOf(ObjectInteraction interaction, string path = null, UnityEngine.Object expected = null)
        {
            // The workspace remembers preset assignments by prefab card and group.
            if (InteractionRuntimeCatalog.KindOf(interaction) is not InteractionRuntimeKind kind)
                return null;
            string key = ObjectGroupPresetStore.InteractionKey(interaction);
            foreach (ObjectWorkspace workspace in Resources.FindObjectsOfTypeAll<ObjectWorkspace>())
                foreach (ObjectGroupAssignment assignment in workspace.GroupPresets)
                    if (assignment.Key.StartsWith(key, StringComparison.Ordinal) && assignment.Preset?.Group != null
                        && assignment.Preset.Group.TypeName == interaction.GetType().FullName && (expected == null || assignment.Preset == expected))
                        foreach (string field in assignment.Preset.Group.Paths)
                        {
                            string mapped = ObjectPresetPaths.Component(field, kind);
                            if (path == null || path == mapped || path.StartsWith(mapped + ".", StringComparison.Ordinal))
                                return assignment.Preset;
                        }
            return null;
        }

        /// <summary>Finds the imported group preset for the selected draft field.</summary>
        /// <param name="workspace">Workspace holding the selected card and group assignments.</param>
        /// <param name="path">Field path in the draft.</param>
        /// <returns>The group's source asset, or null for local settings.</returns>
        private static UnityEngine.Object GroupSource(ObjectWorkspace workspace, string path)
        {
            foreach (ObjectGroupAssignment assignment in workspace.GroupPresets)
                if (assignment.Key.StartsWith(workspace.DraftKey + "|", StringComparison.Ordinal) && assignment.Preset?.Group != null
                    && assignment.Preset.Group.Contains(path))
                    return assignment.Preset;
            return null;
        }
        #endregion
        #endregion
    }
}
