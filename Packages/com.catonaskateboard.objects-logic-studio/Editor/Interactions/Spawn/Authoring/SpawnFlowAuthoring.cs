using CatOnASkateboard.MenuStudio;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Connects the Day Flow manager to its scene fade controller.</summary>
    internal static class SpawnFlowAuthoring
    {
        #region Methods
        #region Fade Setup

        /// <summary>Finds or adds the fade controller that uses the scene's existing black panel.</summary>
        /// <param name="manager">Day Flow manager receiving the controller.</param>
        /// <param name="recordUndo">True to record the edit in the open prefab's Undo history.</param>
        internal static void Prepare(ObjectSpawnManager manager, bool recordUndo = true)
        {
            // Scene Observer sets up the black panel on the shared Canvas.
            using SerializedObject data = new SerializedObject(manager);
            SerializedProperty reference = data.FindProperty("transition");
            if (reference.objectReferenceValue is MenuSceneTransition)
                return;
            MenuSceneTransition transition = manager.GetComponent<MenuSceneTransition>();
            if (transition == null)
                transition = recordUndo ? Undo.AddComponent<MenuSceneTransition>(manager.gameObject) : manager.gameObject.AddComponent<MenuSceneTransition>();
            reference.objectReferenceValue = transition;
            if (recordUndo)
                data.ApplyModifiedProperties();
            else
                data.ApplyModifiedPropertiesWithoutUndo();
        }

        #endregion
        #endregion
    }
}
