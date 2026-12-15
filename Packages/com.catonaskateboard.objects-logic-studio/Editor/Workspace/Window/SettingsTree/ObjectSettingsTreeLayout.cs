using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Builds and positions the settings tree for an object and its visible cards.</summary>
    internal sealed class ObjectSettingsTreeLayout : IDisposable
    {
        #region Types

        /// <summary>Identifies what a block represents and which editor it opens.</summary>
        internal enum NodeKind { Root, Interaction, Theme, Section, Field }

        /// <summary>Stores one block's label, editor link, children and drawing bounds.</summary>
        internal sealed class Node
        {
            internal readonly string Key;
            internal readonly string Label;
            internal readonly string Tooltip;
            internal readonly string Path;
            internal readonly ObjectGroupInfo Group;
            internal readonly int Parent;
            internal readonly int Depth;
            internal readonly NodeKind Kind;
            internal readonly ScriptableObject Asset;
            internal readonly List<int> Children = new List<int>();
            internal ScriptableObject Reference;
            internal Rect Rect;
            internal bool Expandable;
            internal float Height;
            internal ObjectBranchSession Branch;

            #region Methods

            /// <summary>Creates a tree block from the settings it represents.</summary>
            /// <param name="key">Key used to remember whether the block is expanded.</param>
            /// <param name="label">Name shown on the block.</param>
            /// <param name="tooltip">Hint shown over the block.</param>
            /// <param name="path">Field path or heading key used by its editor.</param>
            /// <param name="group">Settings group that can open the selected field.</param>
            /// <param name="parent">Parent block index.</param>
            /// <param name="depth">Horizontal level.</param>
            /// <param name="kind">Structural role.</param>
            /// <param name="asset">Optional linked preset owning the option.</param>
            internal Node(string key, string label, string tooltip, string path, ObjectGroupInfo group, int parent, int depth, NodeKind kind, ScriptableObject asset = null)
            {
                Key = key;
                Label = label;
                Tooltip = tooltip;
                Path = path;
                Group = group;
                Parent = parent;
                Depth = depth;
                Kind = kind;
                Asset = asset;
            }

            #endregion
        }

        #endregion

        #region State

        internal readonly List<Node> Nodes = new List<Node>();
        internal Vector2 Size;
        private readonly HashSet<string> expanded = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> collapsed = new HashSet<string>(StringComparer.Ordinal);
        private ObjectWorkspace document;
        private GameObject owner;
        private readonly List<ObjectBranchSession> branches = new List<ObjectBranchSession>();
        private bool expandAll;

        #endregion

        #region Methods

        #region Construction

        /// <summary>Copies the visible cards so the tree can show settings from several drafts at once.</summary>
        /// <param name="state">Shared interaction drafts.</param>
        /// <param name="target">Object represented by the root node.</param>
        /// <param name="features">Filtered interactions in the current object scope.</param>
        internal void Build(ObjectWorkspace state, GameObject target, IReadOnlyList<ObjectInteraction> features)
        {
            Dispose();
            document = state;
            if (owner != target)
            {
                expanded.Clear();
                collapsed.Clear();
                expandAll = false;
            }
            owner = target;
            // Read-only cards can still appear in the tree.
            foreach (ObjectInteraction feature in features)
            {
                ObjectBranchSession branch = ObjectBranchSession.Create(state, feature, out _, requireWritable: false);
                if (branch != null)
                    branches.Add(branch);
            }
            BuildVisible();
        }

        /// <summary>Releases the tree's draft copies before a rebuild or window close.</summary>
        public void Dispose()
        {
            foreach (ObjectBranchSession branch in branches)
                branch.Dispose();
            branches.Clear();
            Nodes.Clear();
            Size = Vector2.zero;
        }

        /// <summary>Builds the visible blocks from cached drafts and lays them out.</summary>
        private void BuildVisible()
        {
            Nodes.Clear();
            if (owner == null)
            {
                Size = Vector2.zero;
                return;
            }
            Nodes.Add(new Node("Root", owner.name, "Open the prefab's cards and settings groups.", string.Empty, null, -1, 0, NodeKind.Root)
                { Expandable = branches.Count > 0 });
            if (Expanded(Nodes[0]))
                foreach (ObjectBranchSession branch in branches)
                    Interaction(branch);
            Measure(0);
            Position(0, 16f);
            Size = new Vector2(220f, Nodes[0].Height + 32f);
            foreach (Node node in Nodes)
                Size.x = Mathf.Max(Size.x, node.Rect.xMax + 20f);
        }

        /// <summary>Adds a card block and the groups used by its current settings.</summary>
        /// <param name="branch">Saved draft copy for the card.</param>
        private void Interaction(ObjectBranchSession branch)
        {
            // The draft key keeps the right card expanded when several share a name.
            ObjectInteraction feature = branch.Feature;
            if (feature == null)
                return;
            int interaction = Add(new Node(branch.Document.DraftKey, feature.InteractionName + " · " + ObjectInteractionCatalog.Name(feature),
                "Open this card and its settings groups.", string.Empty, null, 0, 1, NodeKind.Interaction)
                { Branch = branch, Expandable = branch.Groups.Count > 0 });
            if (!Expanded(Nodes[interaction]))
                return;
            foreach (ObjectGroupInfo group in branch.Groups)
            {
                if (!string.IsNullOrEmpty(ObjectGroupAvailability.Requirement(branch.Data, group, out _)))
                    continue;
                string assignment = branch.Document.DraftKey + "|" + group.Key;
                ObjectGroupPreset preset = document.GroupPresets.Find(entry => entry.Key == assignment)?.Preset;
                int theme = Add(new Node(Nodes[interaction].Key + "/" + group.Key, preset != null ? group.Title + " · " + preset.name : group.Title,
                    group.Tooltip, string.Empty, group, interaction, 2, NodeKind.Theme));
                Nodes[theme].Expandable = group.Paths.Length > 0;
                if (!Expanded(Nodes[theme]))
                    continue;
                Sections(branch.Data, group, theme);
            }
        }

        /// <summary>Merges the visible fields of each foldout into one section block.</summary>
        /// <param name="data">Draft containing the card fields.</param>
        /// <param name="group">Group whose section blocks are being added.</param>
        /// <param name="parent">Index of the group block.</param>
        private void Sections(SerializedObject data, ObjectGroupInfo group, int parent)
        {
            // Several field groups can share the same foldout.
            Dictionary<string, (ObjectGroupInfo Info, List<string> Paths)> sections =
                new Dictionary<string, (ObjectGroupInfo, List<string>)>(StringComparer.Ordinal);
            foreach (ObjectGroupInfo section in group.Segments.Length > 0 ? group.Segments : new[] { group })
            {
                if (!string.IsNullOrEmpty(ObjectGroupAvailability.Requirement(data, section, out _)))
                    continue;
                string key = ObjectFieldFocus.SectionKey(section.Parent, section.Section);
                if (!sections.TryGetValue(key, out (ObjectGroupInfo Info, List<string> Paths) entry))
                {
                    entry = (section, new List<string>());
                    sections.Add(key, entry);
                }
                foreach (string path in section.Paths)
                    if (!entry.Paths.Contains(path))
                        entry.Paths.Add(path);
            }
            foreach (KeyValuePair<string, (ObjectGroupInfo Info, List<string> Paths)> section in sections)
            {
                ObjectGroupInfo info = section.Value.Info;
                int index = Add(new Node(Nodes[parent].Key + "/" + section.Key, info.Section, info.Tooltip,
                    section.Key, group, parent, 3, NodeKind.Section) { Expandable = section.Value.Paths.Count > 0 });
                if (Expanded(Nodes[index]))
                    Fields(data, section.Value.Paths, group, index, 4);
            }
        }

        /// <summary>Opens or closes one block while keeping the other branches as they are.</summary>
        /// <param name="node">Branch to toggle.</param>
        internal void Toggle(Node node)
        {
            if (expandAll)
            {
                // Remember individual open blocks before leaving Expand All mode.
                foreach (Node visible in Nodes)
                    if (visible.Expandable)
                        expanded.Add(visible.Key);
                expandAll = false;
            }
            bool open = Expanded(node);
            expanded.Remove(node.Key);
            collapsed.Remove(node.Key);
            if (open)
                collapsed.Add(node.Key);
            else
                expanded.Add(node.Key);
            BuildVisible();
        }

        /// <summary>Expands all blocks or returns to the starting layout.</summary>
        /// <param name="all">Whether linked and nested branches should be expanded.</param>
        internal void Expand(bool all)
        {
            expandAll = all;
            expanded.Clear();
            collapsed.Clear();
            BuildVisible();
        }

        /// <summary>Checks whether the given block should show its children.</summary>
        /// <param name="node">Settings block.</param>
        /// <returns>True for an expanded branch.</returns>
        internal bool Expanded(Node node)
        {
            return !collapsed.Contains(node.Key) && (expandAll || expanded.Contains(node.Key) || node.Depth == 0);
        }

        /// <summary>Adds the fields declared by a section that still exist in the draft.</summary>
        /// <param name="data">Document owning the options.</param>
        /// <param name="paths">Section fields.</param>
        /// <param name="group">Thematic editor.</param>
        /// <param name="parent">Section block index.</param>
        /// <param name="depth">Option level.</param>
        private void Fields(SerializedObject data, List<string> paths, ObjectGroupInfo group, int parent, int depth)
        {
            foreach (string path in paths)
            {
                using SerializedProperty field = data.FindProperty(path);
                if (field != null)
                    Field(field, group, parent, depth, null);
            }
        }

        /// <summary>Appends a block and links it to its parent.</summary>
        /// <param name="node">Block to append.</param>
        /// <returns>The block index.</returns>
        private int Add(Node node)
        {
            int index = Nodes.Count;
            node.Branch ??= Nodes[node.Parent].Branch;
            Nodes.Add(node);
            Nodes[node.Parent].Children.Add(index);
            return index;
        }

        /// <summary>Adds a field block and opens its children or linked preset when expanded.</summary>
        /// <param name="field">Serialized option.</param>
        /// <param name="group">Containing group editor.</param>
        /// <param name="parent">Parent block index.</param>
        /// <param name="depth">Tree level.</param>
        /// <param name="asset">Optional linked preset owning this option.</param>
        private void Field(SerializedProperty field, ObjectGroupInfo group, int parent, int depth, ScriptableObject asset)
        {
            // Cap the visible field count and depth for large arrays or nested presets.
            if (Nodes.Count >= 4096 || !ObjectTreeFieldVisibility.IsVisible(field))
                return;
            ScriptableObject reference = field.propertyType == SerializedPropertyType.ObjectReference ? field.objectReferenceValue as ScriptableObject : null;
            if (reference != null && !ObjectSettingsTreeNavigation.Supports(reference))
                reference = null;
            string label = field.name switch
            {
                "TargetId" => "Target interaction",
                "ReplacementId" => "Replacement interaction",
                "OrdersCompletionId" => "Completion source",
                "SourceIds" or "TargetIds" => "Related interactions",
                _ => reference != null && field.propertyPath.EndsWith("]", StringComparison.Ordinal) ? reference.name : field.displayName
            };
            int index = Add(new Node(Nodes[parent].Key + "/" + field.propertyPath, label, ObjectFieldText.Tooltip(field), field.propertyPath, group, parent, depth, NodeKind.Field, asset));
            bool array = field.isArray && field.propertyType != SerializedPropertyType.String;
            Nodes[index].Reference = reference;
            Nodes[index].Expandable = depth < 12 && (reference != null ? !Repeated(reference, parent)
                : array ? field.arraySize > 0 : field.propertyType != SerializedPropertyType.String && field.hasVisibleChildren);
            if (!Nodes[index].Expandable || !Expanded(Nodes[index]))
                return;
            if (reference != null)
            {
                Preset(reference, group, index, depth + 1);
                return;
            }
            if (array)
            {
                for (int item = 0; item < field.arraySize && Nodes.Count < 4096; item++)
                    using (SerializedProperty child = field.GetArrayElementAtIndex(item))
                        Field(child, group, index, depth + 1, asset);
                return;
            }
            using SerializedProperty current = field.Copy();
            using SerializedProperty end = field.GetEndProperty();
            if (!current.NextVisible(true))
                return;
            do
            {
                if (current.depth <= field.depth || SerializedProperty.EqualContents(current, end))
                    break;
                Field(current, group, index, depth + 1, asset);
            }
            while (current.NextVisible(false));
        }

        /// <summary>Adds visible fields from a referenced entry, catalog or other preset.</summary>
        /// <param name="asset">Referenced settings asset.</param>
        /// <param name="group">Original group for navigation context.</param>
        /// <param name="parent">Reference block index.</param>
        /// <param name="depth">Nested preset level.</param>
        private void Preset(ScriptableObject asset, ObjectGroupInfo group, int parent, int depth)
        {
            using SerializedObject data = new SerializedObject(asset);
            using SerializedProperty field = data.GetIterator();
            if (!field.NextVisible(true))
                return;
            do
            {
                if (!field.name.StartsWith("m_", StringComparison.Ordinal))
                    Field(field, group, parent, depth, asset);
            }
            while (field.NextVisible(false));
        }

        /// <summary>Checks if expanding an asset would repeat a reference on this branch.</summary>
        /// <param name="asset">Reference about to expand.</param>
        /// <param name="parent">Ancestor to inspect.</param>
        /// <returns>True when the preset is already on this branch.</returns>
        private bool Repeated(ScriptableObject asset, int parent)
        {
            for (int index = parent; index >= 0; index = Nodes[index].Parent)
                if (Nodes[index].Asset == asset || Nodes[index].Reference == asset)
                    return true;
            return false;
        }

        #endregion

        #region Arrangement

        /// <summary>Measures the height of a block and its open children.</summary>
        /// <param name="index">Branch root.</param>
        /// <returns>Reserved branch height.</returns>
        private float Measure(int index)
        {
            float height = 0f;
            foreach (int child in Nodes[index].Children)
                height += Measure(child) + 12f;
            Nodes[index].Height = Mathf.Max(38f, height > 0f ? height - 12f : 0f);
            return Nodes[index].Height;
        }

        /// <summary>Centers the parent beside its visible child blocks.</summary>
        /// <param name="index">Block to arrange.</param>
        /// <param name="top">Branch origin.</param>
        private void Position(int index, float top)
        {
            Node node = Nodes[index];
            node.Rect = new Rect(16f + node.Depth * 230f, top + (node.Height - 38f) * 0.5f, 192f, 38f);
            float offset = top;
            foreach (int child in node.Children)
            {
                Position(child, offset);
                offset += Nodes[child].Height + 12f;
            }
        }

        #endregion

        #endregion
    }
}
