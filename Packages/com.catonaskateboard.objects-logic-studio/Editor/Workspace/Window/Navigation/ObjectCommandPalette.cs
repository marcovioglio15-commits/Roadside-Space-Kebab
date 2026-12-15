using CatOnASkateboard.StudioColors.Editor;
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Finds settings on interactions already present in the current prefab scope.</summary>
    internal sealed class ObjectCommandPalette : EditorWindow
    {
        #region Types

        /// <summary>Stores one component, its settings groups and their search text.</summary>
        private sealed class Entry
        {
            internal ObjectInteraction Feature;
            internal ObjectStudioNavigation.Categories Category;
            internal readonly List<ObjectGroupInfo> Groups = new List<ObjectGroupInfo>();
            internal readonly List<string> Text = new List<string>();
        }

        #endregion

        #region Fields

        [Header("Search")]
        [Tooltip("Workspace that supplies the object and filters to search.")]
        [SerializeField]
        private ObjectWorkspace workspace;
        [Tooltip("Setting or interaction to find.")]
        [SerializeField]
        private string search = string.Empty;
        [Tooltip("Scroll position in the results.")]
        [SerializeField]
        private Vector2 scroll;

        #endregion

        #region State

        private readonly List<Entry> entries = new List<Entry>();
        private static readonly ObjectStudioNavigation.Categories[] categories = (ObjectStudioNavigation.Categories[])Enum.GetValues(typeof(ObjectStudioNavigation.Categories));
        private static readonly char[] wordSeparators = { ' ' };
        private GameObject target;
        private ObjectStudioNavigation.Categories filters;
        private bool includeChildren;
        private string[] words = Array.Empty<string>();
        private bool dirty = true;
        private bool focusSearch = true;

        #endregion

        #region Methods

        #region Lifetime

        /// <summary>Opens Find settings for the current prefab object.</summary>
        /// <param name="state">Workspace defining the object scope.</param>
        internal static void Open(ObjectWorkspace state)
        {
            if (ObjectWorkspaceContext.Target(state) == null)
                return;
            ObjectCommandPalette window = CreateInstance<ObjectCommandPalette>();
            window.workspace = state;
            window.titleContent = new GUIContent("Find settings");
            window.minSize = new Vector2(440f, 320f);
            window.ShowUtility();
        }

        /// <summary>Listens for changes that can affect the search index.</summary>
        private void OnEnable()
        {
            EditorApplication.hierarchyChanged += Invalidate;
            EditorApplication.projectChanged += Invalidate;
            StudioSourceChanges.Changed += Invalidate;
            UpdateWords();
        }

        /// <summary>Releases editor event listeners when the finder closes.</summary>
        private void OnDisable()
        {
            EditorApplication.hierarchyChanged -= Invalidate;
            EditorApplication.projectChanged -= Invalidate;
            StudioSourceChanges.Changed -= Invalidate;
        }

        /// <summary>Schedules an index rebuild for the next draw.</summary>
        private void Invalidate()
        {
            dirty = true;
            Repaint();
        }

        /// <summary>Indexes groups for interactions in the current object scope and category filter.</summary>
        /// <param name="current">Object currently open in Single Prefab.</param>
        private void Build(GameObject current)
        {
            target = current;
            filters = workspace.Navigation.Filters;
            includeChildren = workspace.Navigation.IncludeChildren;
            entries.Clear();
            foreach (ObjectInteraction feature in ObjectWorkspaceContext.Interactions(workspace))
            {
                ObjectInteractionCatalog.Entry item = ObjectInteractionCatalog.Find(feature.GetType());
                if ((filters & item.Category) == 0)
                    continue;
                Entry entry = new Entry { Feature = feature, Category = item.Category };
                ObjectWorkspace document = ObjectPresetCapture.Document(feature);
                try
                {
                    using SerializedObject data = new SerializedObject(document);
                    foreach (ObjectGroupInfo group in ObjectInteractionPanel.Groups(document, data))
                    {
                        entry.Groups.Add(group);
                        entry.Text.Add((feature.InteractionName + " " + item.Name + " " + ObjectSettingsSearch.Describe(group, data)).ToLowerInvariant());
                    }
                }
                finally
                {
                    DestroyImmediate(document);
                }
                entries.Add(entry);
            }
            entries.Sort((left, right) => ObjectSettingsSearch.Compare(left.Feature, right.Feature, ObjectStudioNavigation.Order.Type));
            dirty = false;
        }

        #endregion

        #region Drawing

        /// <summary>Draws matching components and groups under their categories.</summary>
        private void OnGUI()
        {
            GameObject current = workspace != null ? ObjectWorkspaceContext.Target(workspace) : null;
            if (current == null)
            {
                Close();
                return;
            }
            if (dirty || target != current || filters != workspace.Navigation.Filters || includeChildren != workspace.Navigation.IncludeChildren)
                Build(current);
            GUI.SetNextControlName("Object command search");
            EditorGUI.BeginChangeCheck();
            search = EditorGUILayout.TextField(new GUIContent(string.Empty, "Find an interaction or setting on this object."), search, EditorStyles.toolbarSearchField);
            if (EditorGUI.EndChangeCheck())
                UpdateWords();
            if (focusSearch && Event.current.type == EventType.Repaint)
            {
                GUI.FocusControl("Object command search");
                focusSearch = false;
            }
            if (Event.current.type == EventType.KeyDown)
                switch (Event.current.keyCode)
                {
                    case KeyCode.Escape:
                        Close();
                        Event.current.Use();
                        return;
                    case KeyCode.Return:
                        foreach (Entry entry in entries)
                            for (int index = 0; index < entry.Groups.Count; index++)
                                if (Matches(entry.Text[index]))
                                {
                                    Navigate(entry.Feature, entry.Groups[index]);
                                    return;
                                }
                        break;
                }
            using EditorGUILayout.ScrollViewScope content = new EditorGUILayout.ScrollViewScope(scroll);
            scroll = content.scrollPosition;
            bool any = false;
            foreach (ObjectStudioNavigation.Categories category in categories)
            {
                if (category is ObjectStudioNavigation.Categories.Nothing or ObjectStudioNavigation.Categories.Everything
                    || !entries.Exists(entry => entry.Category == category && entry.Text.Exists(Matches)))
                    continue;
                any = true;
                if (!ObjectWorkspaceGUI.Foldout(workspace, "Finder.Category." + category, ObjectStudioNavigation.CategoryName(category), "Show settings in this category."))
                    continue;
                using StudioIndentScope categoryContent = new StudioIndentScope();
                foreach (Entry entry in entries)
                {
                    if (entry.Category != category || !entry.Text.Exists(Matches))
                        continue;
                    bool expanded;
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        expanded = ObjectWorkspaceGUI.Foldout(workspace, "Finder.Feature." + ObjectWorkspaceTarget.FileId(entry.Feature), entry.Feature.InteractionName + " · " + ObjectInteractionCatalog.Name(entry.Feature), "Show this interaction's settings.");
                        if (GUILayout.Button(new GUIContent("Select", "Select this interaction."), EditorStyles.miniButton, GUILayout.Width(48f)))
                        {
                            Navigate(entry.Feature, null);
                            return;
                        }
                    }
                    if (!expanded)
                        continue;
                    using StudioIndentScope interactionContent = new StudioIndentScope();
                    for (int index = 0; index < entry.Groups.Count; index++)
                        if (Matches(entry.Text[index]) && ObjectWorkspaceGUI.Row(entry.Groups[index].Title, false, "Open these settings."))
                        {
                            Navigate(entry.Feature, entry.Groups[index]);
                            return;
                        }
                }
            }
            if (!any)
                EditorGUILayout.LabelField("No settings match on this object.", EditorStyles.miniLabel);
        }

        /// <summary>Splits the query once when the search changes or the window reloads.</summary>
        private void UpdateWords()
        {
            words = search.ToLowerInvariant().Split(wordSeparators, StringSplitOptions.RemoveEmptyEntries);
        }

        /// <summary>Checks whether the group contains every search word.</summary>
        /// <param name="text">Indexed settings text.</param>
        /// <returns>True when every typed word is present.</returns>
        private bool Matches(string text)
        {
            foreach (string word in words)
                if (!text.Contains(word))
                    return false;
            return true;
        }

        /// <summary>Selects the matching component and opens its group when one was chosen.</summary>
        /// <param name="feature">Existing scoped interaction.</param>
        /// <param name="group">Optional group to open.</param>
        private void Navigate(ObjectInteraction feature, ObjectGroupInfo group)
        {
            switch (feature)
            {
                case ObjectHover hover:
                    ObjectsLogicStudioWindow.Open(hover);
                    break;
                case ObjectSingleInteraction single:
                    ObjectsLogicStudioWindow.Open(single);
                    break;
                case ObjectExtendedInteraction extended:
                    ObjectsLogicStudioWindow.Open(extended);
                    break;
            }
            if (ObjectWorkspaceDrafts.Selected(workspace) != feature)
                return;
            workspace.Navigation.Collapsed.Remove("View.Interaction");
            if (group != null)
                ObjectGroupWindow.Open(workspace, group);
            ObjectsLogicStudioWindow.RefreshOpen();
            Close();
        }

        #endregion

        #endregion
    }
}
