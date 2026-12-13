using CatOnASkateboard.StudioColors.Editor;
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Lists reusable presets that match the cards shown in the workspace.</summary>
    internal sealed class ObjectPresetLibrary : IDisposable
    {
        #region State

        private static readonly string[] assetTypes =
            { "ObjectMasterPreset", "ObjectInteractionPreset", "ObjectGroupPreset", "DialogueEntry", "DialogueTree", "DialogueTriggerPreset", "DialoguePalettePreset", "OrderCatalog" };
        private static readonly string[] sections = { "Object masters", "Main presets", "Settings groups", "Dialogue & orders" };
        private readonly List<ScriptableObject> presets = new List<ScriptableObject>();
        private readonly List<ScriptableObject> matches = new List<ScriptableObject>();
        private UnityEditor.Editor inspector;
        private ScriptableObject selected;
        private string search = string.Empty;
        private string previousSearch;
        private bool dirty = true;
        private int contextHash;

        #endregion

        #region Methods

        #region Catalog

        /// <summary>Marks the preset list for refresh after a project or selection change.</summary>
        internal void Invalidate()
        {
            dirty = true;
        }

        /// <summary>Loads the library's presets and sorts them by name.</summary>
        private void Refresh()
        {
            dirty = false;
            presets.Clear();
            // A master can contain both card and group subassets. Open each asset path once.
            HashSet<string> visited = new HashSet<string>();
            foreach (string type in assetTypes)
                foreach (string guid in AssetDatabase.FindAssets("t:" + type))
                {
                    if (!visited.Add(guid))
                        continue;
                    foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GUIDToAssetPath(guid)))
                        if (asset is ScriptableObject preset && preset is ObjectMasterPreset or ObjectInteractionPreset or ObjectGroupPreset
                            or DialogueEntry or DialogueTree or DialogueTriggerPreset or DialoguePalettePreset or OrderCatalog)
                            presets.Add(preset);
                }
            presets.Sort((left, right) => string.Compare(left.name, right.name, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Refreshes matching presets when the card types, search or project assets change.</summary>
        /// <param name="visible">Visible catalog components.</param>
        private void Filter(IReadOnlyList<ObjectInteraction> visible)
        {
            int hash = 17;
            foreach (ObjectInteraction feature in visible)
                if (feature != null)
                    hash = unchecked(hash * 31 + feature.GetType().GetHashCode());
            bool rescan = dirty;
            if (rescan)
                Refresh();
            if (!rescan && hash == contextHash && search == previousSearch)
                return;
            contextHash = hash;
            previousSearch = search;
            matches.Clear();
            foreach (ScriptableObject preset in presets)
                if (ObjectPresetFilter.Matches(preset, visible) && (string.IsNullOrWhiteSpace(search)
                    || preset.name.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0
                    || Label(preset).IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0))
                    matches.Add(preset);
            if (selected != null && !matches.Contains(selected))
            {
                selected = null;
                Dispose();
            }
        }

        #endregion

        #region Drawing

        /// <summary>Draws the preset list, search and selected asset Inspector.</summary>
        /// <param name="state">Workspace retaining foldouts and the selected master.</param>
        /// <param name="visible">Exact components shown by the catalog filters.</param>
        internal void Draw(ObjectWorkspace state, IReadOnlyList<ObjectInteraction> visible)
        {
            if (!ObjectWorkspaceGUI.Foldout(state, "Presets.Library", "Library", "Presets for the visible interaction types."))
                return;
            using StudioIndentScope libraryIndent = new StudioIndentScope();
            search = EditorGUILayout.TextField(new GUIContent(string.Empty, "Find a matching preset."), search, EditorStyles.toolbarSearchField);
            Filter(visible);
            if (matches.Count == 0)
                EditorGUILayout.LabelField(visible.Count == 0 ? "No interaction types are visible." : "No matching presets.", EditorStyles.miniLabel);
            foreach (string section in sections)
            {
                if (!matches.Exists(preset => Label(preset) == section)
                    || !ObjectWorkspaceGUI.Foldout(state, "Library." + section, section, "Show matching presets."))
                    continue;
                using StudioIndentScope indent = new StudioIndentScope();
                foreach (ScriptableObject preset in matches)
                    if (Label(preset) == section && ObjectWorkspaceGUI.Row(preset.name, selected == preset))
                    {
                        selected = preset;
                        UnityEditor.Editor.CreateCachedEditor(selected, null, ref inspector);
                    }
            }
            if (selected == null)
                return;
            EditorGUILayout.Space(6f);
            if (ObjectWorkspaceGUI.Foldout(state, "Presets.Selected", selected.name, "Edit the selected reusable preset."))
            {
                using StudioIndentScope selectionIndent = new StudioIndentScope();
                if (selected is ObjectMasterPreset master && GUILayout.Button(new GUIContent("Use for this object", "Choose this object master."), EditorStyles.miniButton, GUILayout.ExpandWidth(false)))
                {
                    state.Master = master;
                    state.Navigation.Views |= ObjectStudioNavigation.Panels.Object;
                    state.Persist();
                }
                inspector?.OnInspectorGUI();
            }
        }

        /// <summary>Gets the library heading for this kind of preset.</summary>
        /// <param name="preset">Reusable asset.</param>
        /// <returns>The library dropdown heading.</returns>
        private static string Label(ScriptableObject preset)
        {
            return preset switch
            {
                ObjectMasterPreset => "Object masters",
                ObjectGroupPreset => "Settings groups",
                DialogueEntry or DialogueTree or DialogueTriggerPreset or DialoguePalettePreset or OrderCatalog => "Dialogue & orders",
                _ => "Main presets"
            };
        }

        #endregion

        #region Lifetime

        /// <summary>Releases the cached Inspector when the library closes or clears its selection.</summary>
        public void Dispose()
        {
            if (inspector != null)
                UnityEngine.Object.DestroyImmediate(inspector);
            inspector = null;
        }

        #endregion

        #endregion
    }
}
