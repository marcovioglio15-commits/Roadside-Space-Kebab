using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Stores workspace panels, filters, sorting and navigation history.</summary>
    [Serializable]
    internal sealed class ObjectStudioNavigation
    {
        #region Types

        /// <summary>Panels that can be shown in the workspace.</summary>
        [Flags]
        internal enum Panels { Object = 1, Presets = 4, SceneSetup = 8 }
        /// <summary>Interaction categories that can be shown together in the list.</summary>
        [Flags]
        internal enum Categories { Nothing = 0, Inventory = 1, Physics = 2, Processes = 4, Dialogue = 8, Assembly = 16, Spawning = 32, Feedback = 64, Everything = 127 }
        /// <summary>Filter for enabled and disabled cards.</summary>
        internal enum Status { Everything, Enabled, Disabled }
        /// <summary>Groups the card list by type or by the first letter of each name.</summary>
        internal enum Order { Type, Name }

        #endregion

        #region Fields

        [Header("Views")]
        [Tooltip("Choose the panels to show.")]
        public Panels Views = Panels.Object;
        [Tooltip("Choose which interaction categories to show.")]
        public Categories Filters = Categories.Everything;
        [Tooltip("Find an interaction, group or setting.")]
        public string Search = string.Empty;
        [Tooltip("Show enabled interactions, disabled interactions, or both.")]
        public Status State;
        [Tooltip("Group the list by type or name.")]
        public Order Sort;
        [Tooltip("Also list interactions on child objects.")]
        public bool IncludeChildren;
        [Tooltip("Prefab file ID of the selected card. Renaming the card keeps the selection.")]
        public long SelectedId;
        [Tooltip("Recently opened settings groups.")]
        public List<string> Recent = new List<string>();
        [Tooltip("Cards that Back and Forward can reopen.")]
        public List<ObjectNavigationStep> History = new List<ObjectNavigationStep>();
        [Tooltip("Current position in the navigation history.")]
        public int HistoryIndex = -1;
        [Tooltip("Collapsed panels and list groups.")]
        public List<string> Collapsed = new List<string>();
        [Tooltip("Scroll position in the interaction list.")]
        public Vector2 ListScroll;
        [Tooltip("Scroll position in the preset library.")]
        public Vector2 PresetsScroll;

        #endregion

        #region Methods

        #region Toolbars

        /// <summary>Draws Views and Quick Access above the object picker.</summary>
        /// <param name="state">Workspace retaining these preferences.</param>
        internal void Draw(ObjectWorkspace state)
        {
            using EditorGUILayout.HorizontalScope row = new EditorGUILayout.HorizontalScope(EditorStyles.toolbar);
            if (GUILayout.Button(new GUIContent("Views", "Choose what to show."), EditorStyles.toolbarDropDown, GUILayout.Width(65f)))
                ViewsMenu(state);
            GUILayout.FlexibleSpace();
            using (new EditorGUI.DisabledScope(ObjectWorkspaceContext.Target(state) == null))
                if (GUILayout.Button(new GUIContent("Quick access", "Find settings or revisit an interaction."), EditorStyles.toolbarDropDown, GUILayout.Width(105f)))
                    ObjectQuickNavigation.Show(state);
        }

        /// <summary>Draws the category, filter and sort menus for the card list.</summary>
        /// <param name="state">Workspace retaining category and sort choices.</param>
        internal void DrawFilters(ObjectWorkspace state)
        {
            using EditorGUILayout.HorizontalScope row = new EditorGUILayout.HorizontalScope(EditorStyles.toolbar);
            if (GUILayout.Button(new GUIContent("Categories", "Choose the interaction categories."), EditorStyles.toolbarDropDown, GUILayout.Width(95f)))
                PopupWindow.Show(GUILayoutUtility.GetLastRect(), new ObjectCategoryPopup(state));
            if (GUILayout.Button(new GUIContent("Filters", "Filter enabled state, tools and input."), EditorStyles.toolbarDropDown, GUILayout.Width(65f)))
                StatusMenu(state);
            if (GUILayout.Button(new GUIContent("Sort: " + (Sort == Order.Name ? "Name" : "Type"), "Choose how to group the list."), EditorStyles.toolbarDropDown, GUILayout.Width(95f)))
            {
                GenericMenu menu = new GenericMenu();
                menu.AddItem(new GUIContent("Type"), Sort != Order.Name, () => SetSort(state, Order.Type));
                menu.AddItem(new GUIContent("Name"), Sort == Order.Name, () => SetSort(state, Order.Name));
                menu.ShowAsContext();
            }
            GUILayout.FlexibleSpace();
        }

        #endregion

        #region Menus

        /// <summary>Lists the panels the user can show or hide.</summary>
        /// <param name="state">Workspace retaining visibility.</param>
        private void ViewsMenu(ObjectWorkspace state)
        {
            GenericMenu menu = new GenericMenu();
            foreach (Panels panel in Enum.GetValues(typeof(Panels)))
            {
                Panels choice = panel;
                menu.AddItem(new GUIContent(panel == Panels.SceneSetup ? "Scene Setup" : panel.ToString()), (Views & panel) != 0,
                    () => { Views ^= choice; state.Persist(); ObjectsLogicStudioWindow.RefreshOpen(); });
            }
            menu.ShowAsContext();
        }

        /// <summary>Lists enabled state, settings search filters and the child-object switch.</summary>
        /// <param name="state">Workspace retaining list preferences.</param>
        private void StatusMenu(ObjectWorkspace state)
        {
            GenericMenu menu = new GenericMenu();
            foreach (Status status in Enum.GetValues(typeof(Status)))
            {
                Status choice = status;
                menu.AddItem(new GUIContent(status.ToString()), State == status,
                    () => { State = choice; state.Persist(); ObjectsLogicStudioWindow.RefreshOpen(); });
            }
            menu.AddSeparator(string.Empty);
            ObjectSettingsSearch.Filters(menu, state);
            menu.AddSeparator(string.Empty);
            menu.AddItem(new GUIContent("Include children"), IncludeChildren,
                () => { IncludeChildren = !IncludeChildren; state.Persist(); ObjectsLogicStudioWindow.RefreshOpen(); });
            menu.ShowAsContext();
        }

        /// <summary>Saves the list grouping and refreshes the tool's rows.</summary>
        /// <param name="state">Persistent workspace.</param>
        /// <param name="order">Requested grouping.</param>
        private void SetSort(ObjectWorkspace state, Order order)
        {
            Sort = order;
            state.Persist();
            ObjectsLogicStudioWindow.RefreshOpen();
        }

        /// <summary>Gets the category name shown in menus, lists and search.</summary>
        /// <param name="category">Functional category.</param>
        /// <returns>The English category label.</returns>
        internal static string CategoryName(Categories category)
        {
            return category switch
            {
                Categories.Nothing => "Nothing",
                Categories.Inventory => "Pick up & inventory",
                Categories.Physics => "Transform & physics",
                Categories.Processes => "Process & surfaces",
                Categories.Dialogue => "Dialogue & orders",
                Categories.Assembly => "Assembly",
                Categories.Spawning => "Spawn & lifetime",
                Categories.Feedback => "Feedback & availability",
                _ => "Everything"
            };
        }

        #endregion

        #endregion
    }
}
