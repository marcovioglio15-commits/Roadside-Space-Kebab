using System;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Shows category checkboxes that can be changed without closing the menu.</summary>
    internal sealed class ObjectCategoryPopup : PopupWindowContent
    {
        #region State

        private static readonly ObjectStudioNavigation.Categories[] choices =
            (ObjectStudioNavigation.Categories[])Enum.GetValues(typeof(ObjectStudioNavigation.Categories));
        private readonly ObjectWorkspace state;

        #endregion

        #region Methods

        #region Popup

        /// <summary>Opens the category list for the current workspace.</summary>
        /// <param name="state">Workspace receiving category checks.</param>
        internal ObjectCategoryPopup(ObjectWorkspace state)
        {
            this.state = state;
        }

        /// <summary>Reserves room for the category checkboxes and all or none buttons.</summary>
        /// <returns>The compact popup size.</returns>
        public override Vector2 GetWindowSize()
        {
            return new Vector2(245f, 196f);
        }

        /// <summary>Draws category checkboxes and applies each choice to the list immediately.</summary>
        /// <param name="rect">Popup drawing bounds.</param>
        public override void OnGUI(Rect rect)
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                if (GUILayout.Button(new GUIContent("Everything", "Select all categories."), EditorStyles.toolbarButton))
                    Set(ObjectStudioNavigation.Categories.Everything);
                if (GUILayout.Button(new GUIContent("Nothing", "Clear every category."), EditorStyles.toolbarButton))
                    Set(ObjectStudioNavigation.Categories.Nothing);
            }
            foreach (ObjectStudioNavigation.Categories category in choices)
            {
                if (category is ObjectStudioNavigation.Categories.Everything or ObjectStudioNavigation.Categories.Nothing)
                    continue;
                bool selected = (state.Navigation.Filters & category) != 0;
                bool requested = EditorGUILayout.ToggleLeft(new GUIContent(ObjectStudioNavigation.CategoryName(category), "Show interactions in this category."), selected);
                if (requested != selected)
                    Set(state.Navigation.Filters ^ category);
            }
        }

        /// <summary>Saves the filter and refreshes the list and popup.</summary>
        /// <param name="categories">Combined checked categories.</param>
        private void Set(ObjectStudioNavigation.Categories categories)
        {
            state.Navigation.Filters = categories;
            state.Persist();
            ObjectsLogicStudioWindow.RefreshOpen();
            editorWindow.Repaint();
        }

        #endregion

        #endregion
    }
}
