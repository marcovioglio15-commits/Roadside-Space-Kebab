using UnityEditor;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Opens settings search and history commands for the current prefab.</summary>
    internal static class ObjectQuickNavigation
    {
        #region Methods

        #region Menu

        /// <summary>Shows Find Settings, Back and Forward for the selected prefab object.</summary>
        /// <param name="state">Workspace holding the current object and navigation history.</param>
        internal static void Show(ObjectWorkspace state)
        {
            if (ObjectWorkspaceContext.Target(state) == null)
                return;
            GenericMenu menu = new GenericMenu();
            menu.AddItem(new UnityEngine.GUIContent("Find settings  Ctrl+K"), false, () => ObjectCommandPalette.Open(state));
            if (state.Navigation.HistoryIndex > 0)
                menu.AddItem(new UnityEngine.GUIContent("Back  Alt+Left"), false, () => ObjectNavigationHistory.Go(state, -1));
            else
                menu.AddDisabledItem(new UnityEngine.GUIContent("Back  Alt+Left"));
            if (state.Navigation.HistoryIndex + 1 < state.Navigation.History.Count)
                menu.AddItem(new UnityEngine.GUIContent("Forward  Alt+Right"), false, () => ObjectNavigationHistory.Go(state, 1));
            else
                menu.AddDisabledItem(new UnityEngine.GUIContent("Forward  Alt+Right"));
            menu.ShowAsContext();
        }

        #endregion

        #endregion
    }
}
