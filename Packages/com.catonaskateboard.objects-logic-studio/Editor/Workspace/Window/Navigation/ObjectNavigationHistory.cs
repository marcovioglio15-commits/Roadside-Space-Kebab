using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Records selected cards and handles search, Back and Forward shortcuts.</summary>
    internal static class ObjectNavigationHistory
    {
        #region State

        private static bool replaying;

        #endregion

        #region Methods

        #region History

        /// <summary>Adds a newly selected card to the history and drops the old Forward entries.</summary>
        /// <param name="state">Persistent workspace.</param>
        /// <param name="feature">Newly selected interaction.</param>
        internal static void Record(ObjectWorkspace state, ObjectInteraction feature)
        {
            if (replaying)
                return;
            ObjectStudioNavigation navigation = state.Navigation;
            // A new selection starts a new path after the current history step.
            if (navigation.HistoryIndex + 1 < navigation.History.Count)
                navigation.History.RemoveRange(navigation.HistoryIndex + 1, navigation.History.Count - navigation.HistoryIndex - 1);
            navigation.History.Add(new ObjectNavigationStep { Target = ObjectWorkspace.Copy(state.Target), ComponentId = ObjectWorkspaceTarget.FileId(feature), Name = feature.InteractionName });
            if (navigation.History.Count > 30)
                navigation.History.RemoveAt(0);
            navigation.HistoryIndex = navigation.History.Count - 1;
        }

        /// <summary>Reopens the history card by prefab and file ID while keeping the current draft.</summary>
        /// <param name="state">Persistent workspace.</param>
        /// <param name="offset">Number of positions to move. Negative goes back.</param>
        internal static void Go(ObjectWorkspace state, int offset)
        {
            int index = state.Navigation.HistoryIndex + offset;
            if (index < 0 || index >= state.Navigation.History.Count)
                return;
            ObjectNavigationStep step = state.Navigation.History[index];
            string path = AssetDatabase.GUIDToAssetPath(step.Target.PrefabGuid);
            if (string.IsNullOrEmpty(path))
                return;
            ObjectWorkspaceDrafts.Park(state);
            replaying = true;
            try
            {
                PrefabStageUtility.OpenPrefab(path);
                GameObject target = step.Target.Resolve();
                if (target == null)
                    return;
                foreach (ObjectInteraction feature in target.GetComponents<ObjectInteraction>())
                    if (ObjectWorkspaceTarget.FileId(feature) == step.ComponentId)
                    {
                        // Keep the history position if the card could not be opened.
                        if (!ObjectWorkspaceDrafts.Select(state, feature, out _))
                            return;
                        state.Navigation.HistoryIndex = index;
                        state.Persist();
                        ObjectsLogicStudioWindow.RefreshOpen();
                        break;
                    }
            }
            finally
            {
                replaying = false;
            }
        }

        #endregion

        #region Keyboard

        /// <summary>Handles settings search and history shortcuts while the workspace has focus.</summary>
        /// <param name="state">Persistent workspace.</param>
        internal static void HandleKeys(ObjectWorkspace state)
        {
            Event input = Event.current;
            if (input.type != EventType.KeyDown)
                return;
            if ((input.control || input.command) && input.keyCode == KeyCode.F)
            {
                GUI.FocusControl("ObjectsLogicStudio.Search");
                input.Use();
            }
            else if ((input.control || input.command) && input.keyCode == KeyCode.K)
            {
                ObjectCommandPalette.Open(state);
                input.Use();
            }
            else if (input.alt && input.keyCode is KeyCode.LeftArrow or KeyCode.RightArrow)
            {
                Go(state, input.keyCode == KeyCode.LeftArrow ? -1 : 1);
                input.Use();
            }
        }

        #endregion

        #endregion
    }
}
