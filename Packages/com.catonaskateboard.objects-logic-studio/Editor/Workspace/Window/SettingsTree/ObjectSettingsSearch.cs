using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Builds the interaction search index and applies the workspace filters.</summary>
    internal static class ObjectSettingsSearch
    {
        #region Types

        /// <summary>Keeps searchable text for one existing interaction.</summary>
        private sealed class Entry
        {
            internal string Text;
            internal string Name;
            internal string Type;
            internal string Tool = string.Empty;
            internal string Action = string.Empty;
            internal string Preset = string.Empty;
        }

        #endregion

        #region State

        private static readonly Dictionary<ObjectInteraction, Entry> entries = new Dictionary<ObjectInteraction, Entry>();
        private static readonly Dictionary<string, string> groupText = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly SortedSet<string> tools = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly SortedSet<string> actions = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly SortedSet<string> presets = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly Regex words = new Regex("(?:[^\\s\"]+|\"[^\"]*\")+", RegexOptions.Compiled);
        private static string lastQuery;
        private static string[] tokens = Array.Empty<string>();

        #endregion

        #region Methods

        #region Index

        /// <summary>Rebuilds searchable names, fields and references when the workspace refreshes.</summary>
        /// <param name="state">Workspace containing the selected draft.</param>
        /// <param name="interactions">Components inside the browsing scope.</param>
        /// <param name="groups">Selected interaction's thematic groups.</param>
        internal static void Refresh(ObjectWorkspace state, ObjectInteraction[] interactions, List<ObjectGroupInfo> groups)
        {
            entries.Clear();
            groupText.Clear();
            tools.Clear();
            actions.Clear();
            presets.Clear();
            foreach (ObjectInteraction feature in interactions)
            {
                if (feature == null)
                    continue;
                ObjectInteractionCatalog.Entry definition = ObjectInteractionCatalog.Find(feature.GetType());
                StringBuilder text = new StringBuilder(feature.InteractionName + " " + definition.Name + " " + definition.Keywords);
                Entry entry = new Entry { Type = definition.Name.ToLowerInvariant(), Name = (feature.InteractionName + " " + definition.Name).ToLowerInvariant() };
                using SerializedObject data = new SerializedObject(feature);
                using SerializedProperty field = data.GetIterator();
                while (field.Next(true))
                {
                    text.Append(' ').Append(field.displayName).Append(' ').Append(field.propertyPath).Append(' ').Append(field.tooltip);
                    if (field.propertyType != SerializedPropertyType.ObjectReference || field.objectReferenceValue == null)
                        continue;
                    UnityEngine.Object reference = field.objectReferenceValue;
                    text.Append(' ').Append(reference.name);
                    switch (reference)
                    {
                        case CatOnASkateboard.PlayerStudio.PlayerTool tool:
                            entry.Tool += " " + tool.name + " " + tool.DisplayName;
                            tools.Add(tool.name);
                            break;
                        case UnityEngine.InputSystem.InputActionReference action:
                            entry.Action += " " + action.name + " " + action.action?.name;
                            actions.Add(action.action?.name ?? action.name);
                            break;
                    }
                }
                // Include presets assigned to this card, even when another draft is open.
                string key = ObjectGroupPresetStore.InteractionKey(feature);
                foreach (ObjectGroupAssignment assignment in state.GroupPresets)
                    if (assignment.Key.StartsWith(key, StringComparison.Ordinal) && assignment.Preset != null)
                    {
                        entry.Preset += " " + assignment.Preset.name;
                        text.Append(' ').Append(assignment.Preset.name);
                        presets.Add(assignment.Preset.name);
                    }
                // Reuse the active draft's groups. Other cards need a temporary draft to list theirs.
                if (ObjectWorkspaceTarget.FileId(feature) == state.Navigation.SelectedId)
                    foreach (ObjectGroupInfo group in groups)
                        text.Append(' ').Append(Describe(group, null));
                else
                {
                    ObjectWorkspace document = ObjectPresetCapture.Document(feature);
                    try
                    {
                        using SerializedObject fields = new SerializedObject(document);
                        foreach (ObjectGroupInfo group in ObjectInteractionPanel.Groups(document, fields))
                            text.Append(' ').Append(Describe(group, null));
                    }
                    finally
                    {
                        UnityEngine.Object.DestroyImmediate(document);
                    }
                }
                entry.Text = Expand(text.ToString());
                entry.Tool = entry.Tool.ToLowerInvariant();
                entry.Action = entry.Action.ToLowerInvariant();
                entry.Preset = entry.Preset.ToLowerInvariant();
                entries[feature] = entry;
            }
            using SerializedObject workspace = new SerializedObject(state);
            foreach (ObjectGroupInfo group in groups)
                groupText[group.Key] = Describe(group, workspace);
        }

        /// <summary>Builds search text from the group title, sections and fields.</summary>
        /// <param name="group">Settings group to describe.</param>
        /// <param name="data">Optional draft that supplies field names and tooltips.</param>
        /// <returns>Search text with lowercase names and common terms.</returns>
        internal static string Describe(ObjectGroupInfo group, SerializedObject data)
        {
            StringBuilder text = new StringBuilder(group.Title + " " + group.Tooltip);
            if (group.Segments != null)
                foreach (ObjectGroupInfo segment in group.Segments)
                    text.Append(' ').Append(segment.Title);
            foreach (string path in group.Paths)
            {
                text.Append(' ').Append(path);
                if (data == null)
                    continue;
                using SerializedProperty property = data.FindProperty(path);
                if (property == null)
                    continue;
                text.Append(' ').Append(property.displayName).Append(' ').Append(property.tooltip);
                using SerializedProperty child = property.Copy();
                using SerializedProperty end = property.GetEndProperty();
                while (child.Next(true) && child.depth > property.depth && !SerializedProperty.EqualContents(child, end))
                    text.Append(' ').Append(child.displayName).Append(' ').Append(child.propertyPath).Append(' ').Append(child.tooltip);
            }
            return Expand(text.ToString());
        }

        #endregion

        #region Matching

        /// <summary>Sorts cards by type or name and uses file ID to break ties.</summary>
        /// <param name="left">First component.</param>
        /// <param name="right">Second component.</param>
        /// <param name="order">Requested grouping.</param>
        /// <returns>The relative list order.</returns>
        internal static int Compare(ObjectInteraction left, ObjectInteraction right, ObjectStudioNavigation.Order order)
        {
            int result = order == ObjectStudioNavigation.Order.Name ? 0
                : string.Compare(ObjectInteractionCatalog.Name(left), ObjectInteractionCatalog.Name(right), StringComparison.OrdinalIgnoreCase);
            if (result == 0)
                result = string.Compare(left.InteractionName, right.InteractionName, StringComparison.OrdinalIgnoreCase);
            return result != 0 ? result : ObjectWorkspaceTarget.FileId(left).CompareTo(ObjectWorkspaceTarget.FileId(right));
        }

        /// <summary>Checks whether a card passes the category, enabled state and search filters.</summary>
        /// <param name="state">Current filter preferences.</param>
        /// <param name="feature">Existing component.</param>
        /// <returns>True when the component is visible.</returns>
        internal static bool Matches(ObjectWorkspace state, ObjectInteraction feature)
        {
            if (feature == null || (state.Navigation.Filters & ObjectInteractionCatalog.Find(feature.GetType()).Category) == 0
                || !entries.TryGetValue(feature, out Entry entry))
                return false;
            if (state.Navigation.State == ObjectStudioNavigation.Status.Enabled && !feature.enabled
                || state.Navigation.State == ObjectStudioNavigation.Status.Disabled && feature.enabled)
                return false;
            foreach (string token in Tokens(state.Navigation.Search))
            {
                int separator = token.IndexOf(':');
                string key = separator > 0 ? token.Substring(0, separator) : string.Empty;
                string term = (separator > 0 ? token.Substring(separator + 1) : token).Trim('"');
                string text = key switch
                {
                    "type" => entry.Type,
                    "tool" => entry.Tool,
                    "action" => entry.Action,
                    "preset" => entry.Preset,
                    "group" or "setting" => entry.Text,
                    _ => entry.Name
                };
                if (!text.Contains(term))
                    return false;
            }
            return true;
        }

        /// <summary>Checks a group's fields against any group or setting search terms.</summary>
        /// <param name="group">Thematic group.</param>
        /// <param name="query">Search terms.</param>
        /// <returns>True if the group matches every group or setting term.</returns>
        internal static bool MatchesGroup(ObjectGroupInfo group, string query)
        {
            string text = null;
            foreach (string token in Tokens(query))
            {
                int separator = token.IndexOf(':');
                if (separator < 1 || !(token.StartsWith("group:", StringComparison.Ordinal) || token.StartsWith("setting:", StringComparison.Ordinal)))
                    continue;
                text ??= groupText.TryGetValue(group.Key, out string found) ? found : Describe(group, null);
                string term = token.Substring(separator + 1).Trim('"');
                if (!text.Contains(term))
                    return false;
            }
            return true;
        }

        /// <summary>Splits the query into terms and keeps quoted phrases together.</summary>
        /// <param name="query">Current search.</param>
        /// <returns>Lowercase terms.</returns>
        private static string[] Tokens(string query)
        {
            if (query == lastQuery)
                return tokens;
            lastQuery = query;
            MatchCollection matches = words.Matches(query ?? string.Empty);
            tokens = new string[matches.Count];
            for (int index = 0; index < matches.Count; index++)
                tokens[index] = matches[index].Value.ToLowerInvariant();
            return tokens;
        }

        /// <summary>Adds common search terms for distance, pickup, collisions and timing.</summary>
        /// <param name="text">Names and descriptions.</param>
        /// <returns>Expanded lowercase search text.</returns>
        private static string Expand(string text)
        {
            return text.ToLowerInvariant().Replace("distance", "distance range reach").Replace("grab", "grab pickup pick up")
                .Replace("collision", "collision walls obstacles").Replace("duration", "duration time seconds");
        }

        #endregion

        #region Filter menus

        /// <summary>Lists the tools, actions and presets found on the current object's cards.</summary>
        /// <param name="menu">Filter menu.</param>
        /// <param name="state">Workspace retaining search tokens.</param>
        internal static void Filters(GenericMenu menu, ObjectWorkspace state)
        {
            AddFilter(menu, state, "Tool", "tool", tools);
            AddFilter(menu, state, "Input action", "action", actions);
            AddFilter(menu, state, "Preset", "preset", presets);
        }

        /// <summary>Adds menu choices for one kind of reference.</summary>
        /// <param name="menu">Filter menu.</param>
        /// <param name="state">Workspace retaining the query.</param>
        /// <param name="label">Menu heading.</param>
        /// <param name="key">Token key.</param>
        /// <param name="values">Known names.</param>
        private static void AddFilter(GenericMenu menu, ObjectWorkspace state, string label, string key, SortedSet<string> values)
        {
            menu.AddItem(new GUIContent(label + "/Any"), false, () => SetToken(state, key, string.Empty));
            foreach (string value in values)
            {
                string choice = value;
                menu.AddItem(new GUIContent(label + "/" + value), false, () => SetToken(state, key, choice));
            }
        }

        /// <summary>Replaces or clears one reference filter in the current query.</summary>
        /// <param name="state">Workspace retaining the query.</param>
        /// <param name="key">Token key.</param>
        /// <param name="value">Selected name or empty to clear.</param>
        private static void SetToken(ObjectWorkspace state, string key, string value)
        {
            List<string> kept = new List<string>();
            foreach (Match match in words.Matches(state.Navigation.Search ?? string.Empty))
                if (!match.Value.StartsWith(key + ":", StringComparison.OrdinalIgnoreCase))
                    kept.Add(match.Value);
            if (!string.IsNullOrEmpty(value))
                kept.Add(key + ":\"" + value.Replace("\"", string.Empty) + "\"");
            state.Navigation.Search = string.Join(" ", kept);
            state.Persist();
            ObjectsLogicStudioWindow.RefreshOpen();
        }

        #endregion

        #endregion
    }
}
