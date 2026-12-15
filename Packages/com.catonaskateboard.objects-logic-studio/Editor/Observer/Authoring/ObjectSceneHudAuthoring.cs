using CatOnASkateboard.MenuStudio;
using CatOnASkateboard.PlayerStudio;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Creates or selects the shared gameplay Canvas from the editor.</summary>
    internal static class ObjectSceneHudAuthoring
    {
        #region Methods

        #region Scene Tools

        /// <summary>Adds the button to select or create the scene HUD before Play.</summary>
        /// <param name="observer">Observer whose scene should contain the HUD.</param>
        internal static void Draw(HoverObserver observer)
        {
            // Use the active scene when the observer is in a prefab asset.
            Scene scene = observer != null && !EditorUtility.IsPersistent(observer)
                ? observer.gameObject.scene : SceneManager.GetActiveScene();
            using (new EditorGUI.DisabledScope(!scene.IsValid() || !scene.isLoaded || PrefabStageUtility.GetCurrentPrefabStage() != null))
            {
                ObjectSceneHud hud = Find(scene);
                if (!StudioButton.Draw(new GUIContent(hud != null ? "Select Scene HUD" : "Create Scene HUD",
                    "Use one scene Canvas for hover, dialogue, assembly, and the cursor.")))
                    return;
                if (hud == null)
                {
                    // Record the whole hierarchy as one undoable creation.
                    hud = Build();
                    SceneManager.MoveGameObjectToScene(hud.gameObject, scene);
                    Undo.RegisterCreatedObjectUndo(hud.gameObject, "Create shared scene HUD");
                    EditorSceneManager.MarkSceneDirty(scene);
                }
                Selection.activeObject = hud.gameObject;
                EditorGUIUtility.PingObject(hud);
            }
        }

        /// <summary>Finds the first Scene HUD in the requested scene, including inactive objects.</summary>
        /// <param name="scene">Loaded gameplay scene.</param>
        /// <returns>The HUD to select, or null when none exists.</returns>
        internal static ObjectSceneHud Find(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded)
                return null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                ObjectSceneHud hud = root.GetComponentInChildren<ObjectSceneHud>(true);
                if (hud != null)
                    return hud;
            }
            return null;
        }

        #endregion

        #region Construction

        /// <summary>Builds the Canvas, panels, and fade for use in a scene or prefab.</summary>
        /// <returns>Scene HUD with its panel and cursor references assigned.</returns>
        internal static ObjectSceneHud Build()
        {
            RectTransform root = ObjectUiAuthoring.CreateRect("Gameplay UI", null);
            Canvas canvas = root.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            CanvasScaler scaler = root.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            root.gameObject.AddComponent<GraphicRaycaster>();
            // Keep the panels and cursor under the same scaled Canvas.
            HoverLabel hover = HoverAuthoring.BuildLabel(root, canvas);
            DialogueHud dialogue = DialogueAuthoring.Build(root, canvas);
            AssemblyChargeHud assembly = AssemblyHudAuthoring.Build(root, canvas);
            RectTransform pointer = ObjectUiAuthoring.CreateRect("Centered Cursor", root);
            pointer.gameObject.AddComponent<CanvasRenderer>();
            PlayerCenteredCursor cursor = pointer.gameObject.AddComponent<PlayerCenteredCursor>();
            cursor.raycastTarget = false;
            OrderTimerHud orderTimer = OrderTimerHudAuthoring.Build(root, canvas);
            CreateTransition(root);

            // Save the links that the Hover Observer will use in Play.
            ObjectSceneHud hud = root.gameObject.AddComponent<ObjectSceneHud>();
            using SerializedObject data = new SerializedObject(hud);
            data.FindProperty("hover").objectReferenceValue = hover;
            data.FindProperty("dialogue").objectReferenceValue = dialogue;
            data.FindProperty("assembly").objectReferenceValue = assembly;
            data.FindProperty("cursor").objectReferenceValue = cursor;
            data.FindProperty("orderTimer").objectReferenceValue = orderTimer;
            data.ApplyModifiedPropertiesWithoutUndo();
            return hud;
        }

        /// <summary>Adds the shared fade over the gameplay HUD for day changes and transitions.</summary>
        /// <param name="parent">Canvas or full-screen child that holds the fade.</param>
        /// <returns>Black fade panel that starts transparent.</returns>
        internal static MenuTransitionOverlay CreateTransition(Transform parent)
        {
            RectTransform black = ObjectUiAuthoring.CreateRect("Scene Fade", parent);
            ObjectUiAuthoring.Stretch(black);
            Image image = black.gameObject.AddComponent<Image>();
            image.color = Color.black;
            CanvasGroup group = black.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            return black.gameObject.AddComponent<MenuTransitionOverlay>();
        }

        #endregion

        #endregion
    }
}
