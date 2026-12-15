using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Opens the selected prefab object in Objects Logic Studio from the Tools menu.</summary>
    internal static class ObjectStudioShortcuts
    {
        #region Methods
        #region Navigation

        /// <summary>Opens the selected object or the source prefab of its scene instance.</summary>
        [MenuItem("Tools/Objects Logic Studio Selected Prefab %l")]
        private static void OpenSelected()
        {
            // Resolve the target before opening the window changes editor selection.
            GameObject target = ResolveSelection();
            if (target != null)
                ObjectsLogicStudioWindow.Open(target);
        }

        /// <summary>Checks if the prefab shortcut can open the current selection in Edit Mode.</summary>
        /// <returns>True when selection can resolve to a saved prefab or its open stage.</returns>
        [MenuItem("Tools/Objects Logic Studio Selected Prefab %l", true)]
        private static bool CanOpenSelected()
        {
            return !EditorApplication.isPlayingOrWillChangePlaymode && ResolveSelection() != null;
        }

        /// <summary>Finds the selected branch in Prefab Mode or in its source asset.</summary>
        /// <returns>Corresponding editable prefab object, or null for ordinary scene objects and models.</returns>
        private static GameObject ResolveSelection()
        {
            // Prefab Mode already contains the object the tool needs.
            GameObject selected = Selection.activeGameObject;
            if (selected == null)
                return null;
            if (PrefabStageUtility.GetPrefabStage(selected) != null)
                return selected;
            GameObject source = EditorUtility.IsPersistent(selected) ? selected : PrefabUtility.GetCorrespondingObjectFromSource(selected);
            return source != null && AssetDatabase.GetAssetPath(source).EndsWith(".prefab", System.StringComparison.OrdinalIgnoreCase)
                ? source : null;
        }

        #endregion
        #endregion
    }
}
