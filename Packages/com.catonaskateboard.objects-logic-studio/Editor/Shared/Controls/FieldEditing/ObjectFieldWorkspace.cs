using System;
using System.Text.RegularExpressions;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Refreshes saved fields after a batch update and keeps pending edits in the workspace.</summary>
    internal static class ObjectFieldWorkspace
    {
        #region Methods
        #region Draft Updates

        /// <summary>Refreshes the workspace fields changed by the batch.</summary>
        /// <param name="workspace">Object workspace whose prefab was saved.</param>
        /// <param name="target">Settings just updated across prefabs.</param>
        internal static void Rebase(ObjectWorkspace workspace, ObjectFieldTarget target)
        {
            // Inactive drafts also keep a copy of the saved settings.
            GameObject owner = workspace.Target.Resolve();
            ObjectSingleInteraction single = workspace.Single.Resolve(owner);
            ObjectExtendedInteraction extended = workspace.Extended.Resolve(owner);
            ObjectHover hover = ObjectWorkspaceSession.Resolve(workspace);
            foreach (ObjectFieldTarget field in target.Fields)
            {
                RefreshField(workspace, single, field, "Single");
                RefreshField(workspace, extended, field, "Extended");
                RefreshField(workspace, hover, field, "Hover");
            }
            workspace.Persist();
        }

        /// <summary>Updates the saved field copy and refreshes the draft field if it has no pending edit.</summary>
        /// <param name="workspace">Workspace that owns the draft.</param>
        /// <param name="source">Saved card supplying the new value.</param>
        /// <param name="target">Field that the batch changed.</param>
        /// <param name="category">Draft category used to look up field paths.</param>
        private static void RefreshField(ObjectWorkspace workspace, ObjectInteraction source, ObjectFieldTarget target, string category)
        {
            if (source == null || source.GetType() != target.Type
                || ObjectFieldTarget.PresetOf(source, expected: target.Preset) != target.Preset)
                return;
            string field = DraftPath(source, target.Path);
            // Keep local ID lists with the settings that use them.
            if (field == "Unlock.Settings")
                field = "Unlock";
            else if (field == "AssemblyProduct.Settings")
                field = "AssemblyProduct";
            if (field == null)
                return;
            ObjectFieldSnapshot snapshot = ScriptableObject.CreateInstance<ObjectFieldSnapshot>();
            try
            {
                snapshot.Single = source is ObjectSingleInteraction single ? SingleInteractionDraft.Capture(single) : null;
                snapshot.Extended = source is ObjectExtendedInteraction extended ? ExtendedInteractionDraft.Capture(extended) : null;
                snapshot.Hover = source is ObjectHover hover ? ObjectWorkspace.Copy(hover.Configuration) : null;
                snapshot.Binding = source is ObjectHover binding ? HoverBindingDraft.Capture(binding) : null;
                bool hoverBinding = category == "Hover" && target.Path != "configuration" && !target.Path.StartsWith("configuration.", StringComparison.Ordinal);
                string prefix = category == "Hover" ? hoverBinding ? "Binding." : "Draft." : category + ".Draft.";
                string baseline = category == "Hover" ? hoverBinding ? "OriginalBinding." : "Baseline." : category + ".Baseline.";
                using SerializedObject incoming = new SerializedObject(snapshot);
                using SerializedObject data = new SerializedObject(workspace);
                SerializedProperty current = incoming.FindProperty(((hoverBinding ? "Binding" : category) + "." + field).TrimEnd('.'));
                SerializedProperty draft = data.FindProperty((prefix + field).TrimEnd('.'));
                SerializedProperty original = data.FindProperty((baseline + field).TrimEnd('.'));
                if (current == null || draft == null || original == null)
                    return;
                string identities = field switch
                {
                    "Orders" => "OrdersCompletionId",
                    "Unlock.Settings.Conditions" => "Unlock.SourceIds",
                    "AssemblyProduct.Settings.InteractionRules" => "AssemblyProduct.TargetIds",
                    _ => null
                };
                if (Regex.IsMatch(field, @"^Unlock\.Settings\.Conditions\.Array\.data\[\d+\]$"))
                    identities = field.Replace("Unlock.Settings.Conditions", "Unlock.SourceIds");
                else if (Regex.IsMatch(field, @"^AssemblyProduct\.Settings\.InteractionRules\.Array\.data\[\d+\]$"))
                    identities = field.Replace("AssemblyProduct.Settings.InteractionRules", "AssemblyProduct.TargetIds");
                SerializedProperty incomingIds = identities != null ? incoming.FindProperty(category + "." + identities) : null;
                SerializedProperty draftIds = identities != null ? data.FindProperty(prefix + identities) : null;
                SerializedProperty originalIds = identities != null ? data.FindProperty(baseline + identities) : null;
                bool unchanged = draft.contentHash == original.contentHash
                    && (identities == null || draftIds != null && originalIds != null && draftIds.contentHash == originalIds.contentHash);
                StudioPropertyValue value = new StudioPropertyValue(current);
                if (unchanged)
                    value.Apply(draft);
                value.Apply(original);
                if (incomingIds != null && originalIds != null)
                {
                    StudioPropertyValue ids = new StudioPropertyValue(incomingIds);
                    if (unchanged)
                        ids.Apply(draftIds);
                    ids.Apply(originalIds);
                }
                data.ApplyModifiedProperties();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(snapshot);
            }
        }

        /// <summary>Finds the draft field that represents a saved component field.</summary>
        /// <param name="source">Interaction defining the settings block.</param>
        /// <param name="path">Runtime field path.</param>
        /// <param name="stableIds">True to use the draft's separate file ID fields for local references.</param>
        /// <returns>The relative draft field, or null when no draft represents it.</returns>
        internal static string DraftPath(ObjectInteraction source, string path, bool stableIds = true)
        {
            // The first field name identifies the card binding or settings group.
            int split = path.IndexOf('.');
            string head = split < 0 ? path : path.Substring(0, split);
            string tail = split < 0 ? string.Empty : path.Substring(split);
            string mapped = head switch
            {
                "interactionName" => "Name", "m_Enabled" => "Enabled", "drawGizmos" => "DrawGizmos",
                "action" => source is ObjectSingleInteraction ? "Action" : "StartAction",
                "startAction" => "StartAction", "advanceAction" => "AdvanceAction", "toolRequirement" => "ToolRequirement",
                "flagChange" => "FlagChange", "visualEffect" => "VisualEffect", "physics" => "Release", "trajectory" => "Throw",
                "anchor" => "AnchorPath", "configuration" => string.Empty,
                "settings" => source switch
                {
                    ObjectSingleInteraction single => single.Kind.ToString(),
                    ObjectContactModifier => "Contact", ObjectAmbient => "Ambient", ObjectAvailableOrders => "Orders",
                    ObjectInteractionUnlock => "Unlock.Settings", ObjectAssemblyProduct => "AssemblyProduct.Settings",
                    ObjectExtendedInteraction extended => extended.Kind.ToString(),
                    _ => null
                },
                _ => null
            };
            if (mapped == null)
                return null;
            string result = mapped.Length == 0 ? tail.TrimStart('.') : mapped + tail;
            if (!stableIds)
                return result;
            result = result.Replace("Unlock.Settings.Target", "Unlock.TargetId").Replace("Unlock.Settings.Replacement", "Unlock.ReplacementId");
            result = result.Replace("Orders.CompletionSource", "OrdersCompletionId");
            result = Regex.Replace(result, @"Unlock\.Settings\.Conditions\.Array\.data\[(\d+)\]\.Source", "Unlock.SourceIds.Array.data[$1]");
            return Regex.Replace(result, @"AssemblyProduct\.Settings\.InteractionRules\.Array\.data\[(\d+)\]\.Target", "AssemblyProduct.TargetIds.Array.data[$1]");
        }

        #endregion
        #endregion
    }
}
