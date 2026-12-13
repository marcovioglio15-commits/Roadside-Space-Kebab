using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CatOnASkateboard.MenuStudio.Editor
{
    /// <summary>Sets up the main menu's Play fade controller and black panel in the editor.</summary>
    public static class MenuTransitionAuthoring
    {
        #region Methods

        #region Authoring

        /// <summary>Adds the missing Play fade parts to a main menu that has a fade profile.</summary>
        /// <param name="host">Scene menu using a saved fade profile.</param>
        public static void Connect(MenuHost host)
        {
            if (host == null || host.Kind != MenuKind.Main || host.Preset == null || host.Preset.PlayFade == null)
                return;
            if (host.PlayTransition == null)
            {
                GameObject controller = new GameObject("Menu Play Transition");
                SceneManager.MoveGameObjectToScene(controller, host.gameObject.scene);
                Undo.RegisterCreatedObjectUndo(controller, "Connect Play Fade");
                Undo.RecordObject(host, "Connect Play Fade");
                host.PlayTransition = Undo.AddComponent<MenuSceneTransition>(controller);
                PrefabUtility.RecordPrefabInstancePropertyModifications(host);
                EditorUtility.SetDirty(host);
            }
            // Reuse a fade panel already set up under the menu.
            MenuTransitionOverlay overlay = host.GetComponentInChildren<MenuTransitionOverlay>(true);
            if (overlay == null)
            {
                GameObject panel = new GameObject("Transition Black", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(CanvasGroup));
                Undo.RegisterCreatedObjectUndo(panel, "Create Play Fade Panel");
                panel.transform.SetParent(host.transform, false);
                RectTransform rect = (RectTransform)panel.transform;
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                panel.GetComponent<Image>().color = Color.black;
                panel.GetComponent<CanvasGroup>().alpha = 0f;
                panel.GetComponent<CanvasGroup>().blocksRaycasts = false;
                panel.AddComponent<MenuTransitionOverlay>();
            }
            EditorSceneManager.MarkSceneDirty(host.gameObject.scene);
        }

        #endregion

        #endregion
    }
}
