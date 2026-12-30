using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.ShortcutManagement;
using UnityEngine;

namespace CatOnASkateboard.TweeningStudio.Editor
{
    /// <summary>Opens Tweening Studio's gym with the selected prefab instance and its scene context.</summary>
    [InitializeOnLoad]
    internal sealed class TweenSceneShortcut : IShortcutContext
    {
        #region Properties

        /// <summary>Reserves Ctrl+A only while a supported scene object is selected in Scene view or Hierarchy.</summary>
        public bool active
        {
            get
            {
                EditorWindow focused = EditorWindow.focusedWindow;
                return !EditorGUIUtility.editingTextField
                    && (focused is SceneView || focused?.GetType().Name is "SceneHierarchyWindow" or "HierarchyWindow")
                    && SelectedPrefab() != null;
            }
        }

        #endregion

        #region Methods

        /// <summary>Registers the focus context for the editor shortcut.</summary>
        static TweenSceneShortcut() => ShortcutManager.RegisterContext(new TweenSceneShortcut());

        /// <summary>Opens the selected prefab instance in its scene context.</summary>
        [Shortcut("Tweening Studio/Animate Selected Prefab", typeof(TweenSceneShortcut), KeyCode.A, ShortcutModifiers.Control)]
        [MenuItem("GameObject/Animate in Tweening Studio", false, 49)]
        private static void OpenSelected()
        {
            GameObject target = SelectedPrefab();
            if (target != null)
                TweenStudioWindow.OpenSceneTarget(target);
        }

        /// <summary>Enables the GameObject command for the same selection as the shortcut.</summary>
        /// <returns>True when the selected scene object can be animated.</returns>
        [MenuItem("GameObject/Animate in Tweening Studio", true)]
        private static bool CanOpenSelected() => SelectedPrefab() != null;

        /// <summary>Resolves a single linked prefab object from an open editing scene.</summary>
        /// <returns>The selected prefab object, or null when the editor should keep its usual shortcut.</returns>
        private static GameObject SelectedPrefab()
        {
            GameObject target = Selection.activeGameObject;
            return !EditorApplication.isPlayingOrWillChangePlaymode && target != null && Selection.gameObjects.Length == 1
                && target.scene.IsValid() && target.scene.isLoaded && !EditorSceneManager.IsPreviewScene(target.scene)
                && PrefabUtility.IsPartOfPrefabInstance(target) && PrefabUtility.GetCorrespondingObjectFromSource(target) != null
                ? target : null;
        }

        #endregion
    }
}
