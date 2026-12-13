using StudioGUI = CatOnASkateboard.StudioColors.Editor.StudioFieldGUI;
using CatOnASkateboard.StudioColors.Editor;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Edits Order Boards and their text slots in open gameplay scenes.</summary>
    internal sealed class OrderBoardWindow : EditorWindow
    {
        #region Fields

        [Tooltip("Order Board to edit in the window.")]
        [SerializeField]
        private OrderBoard board;
        private UnityEditor.Editor inspector;
        private Vector2 scroll;

        #endregion
        #region Methods
        #region Window

        /// <summary>Opens the board window from the Tools menu.</summary>
        [MenuItem("Tools/Edit Scene Board")]
        private static void OpenWindow()
        {
            Open(Selection.activeGameObject != null ? Selection.activeGameObject.GetComponentInParent<OrderBoard>() : null);
        }

        /// <summary>Opens the board window from a scene selection or a prefab draft.</summary>
        /// <param name="selected">Board to open, or null to keep the current selection.</param>
        internal static void Open(OrderBoard selected = null)
        {
            OrderBoardWindow window = GetWindow<OrderBoardWindow>("Order Board");
            if (selected != null)
                window.board = selected;
            window.Show();
        }

        /// <summary>Shows the selected board and offers to add slots or create another board.</summary>
        private void OnGUI()
        {
            board = (OrderBoard)StudioGUI.ObjectField(new GUIContent("Board", "Shared board in the gameplay scene."), board, typeof(OrderBoard), true);
            using EditorGUILayout.ScrollViewScope view = new EditorGUILayout.ScrollViewScope(scroll);
            scroll = view.scrollPosition;
            using EditorGUI.DisabledScope disabled = new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode);
            if (OrderBoardBinding.IsSceneBoard(board))
            {
                UnityEditor.Editor.CreateCachedEditor(board, null, ref inspector);
                inspector.OnInspectorGUI();
                if (!board.TryValidate(out string warning))
                    EditorGUILayout.LabelField(warning, EditorStyles.wordWrappedMiniLabel);
                if (StudioButton.Draw(new GUIContent("Add Text Slot", "Add one 3D text slot to this board.")))
                    AddSlot(board);
            }
            if (StudioButton.Draw(new GUIContent("Create Scene Board", "Pick an open scene for a board with four text slots.")))
            {
                // Only gameplay scenes can host a shared board.
                GenericMenu menu = new GenericMenu();
                for (int index = 0; index < SceneManager.sceneCount; index++)
                {
                    Scene scene = SceneManager.GetSceneAt(index);
                    if (scene.isLoaded && !EditorSceneManager.IsPreviewScene(scene))
                        menu.AddItem(new GUIContent(scene.name), false, () => board = Create(scene));
                }
                menu.ShowAsContext();
            }
        }

        /// <summary>Releases the cached inspector when this editor window closes.</summary>
        private void OnDisable()
        {
            if (inspector != null)
                DestroyImmediate(inspector);
        }

        #endregion
        #region Board Setup

        /// <summary>Creates a scene board with four editable slots.</summary>
        /// <param name="scene">Gameplay scene receiving the board root.</param>
        /// <returns>The new scene board.</returns>
        internal static OrderBoard Create(Scene scene)
        {
            if (Resources.Load<TMP_Settings>("TMP Settings") == null)
            {
                Debug.LogWarning("Import TMP Essential Resources from Window > TextMeshPro before creating an Order Board.");
                return null;
            }
            GameObject root = new GameObject("Order Board");
            SceneManager.MoveGameObjectToScene(root, scene);
            Undo.RegisterCreatedObjectUndo(root, "Create Order Board");
            OrderBoard created = Undo.AddComponent<OrderBoard>(root);
            for (int index = 0; index < 4; index++)
                AddSlot(created);
            // Put the board in front of the current Scene view camera.
            if (SceneView.lastActiveSceneView != null)
            {
                Transform camera = SceneView.lastActiveSceneView.camera.transform;
                root.transform.SetPositionAndRotation(camera.position + camera.forward * 3f, camera.rotation);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            if (PrefabStageUtility.GetCurrentPrefabStage() == null)
                Selection.activeGameObject = root;
            return created;
        }

        /// <summary>Appends one configured TextMeshPro object to an existing board.</summary>
        /// <param name="target">Scene board receiving a new slot.</param>
        private static void AddSlot(OrderBoard target)
        {
            // Save the scene text object before preparing its extra rows.
            using SerializedObject data = new SerializedObject(target);
            SerializedProperty slots = data.FindProperty("slots");
            GameObject child = new GameObject("Order " + (slots.arraySize + 1), typeof(RectTransform), typeof(TextMeshPro));
            SceneManager.MoveGameObjectToScene(child, target.gameObject.scene);
            Undo.RegisterCreatedObjectUndo(child, "Add Order Slot");
            child.transform.SetParent(target.transform, false);
            child.transform.localPosition = Vector3.down * slots.arraySize * 0.4f;
            TextMeshPro text = child.GetComponent<TextMeshPro>();
            text.font = TMP_Settings.defaultFontAsset;
            text.fontSize = 3f;
            text.alignment = TextAlignmentOptions.Left;
            text.color = Color.white;
            text.rectTransform.sizeDelta = new Vector2(3.5f, 0.35f);
            text.text = "Order slot " + (slots.arraySize + 1);
            slots.arraySize++;
            slots.GetArrayElementAtIndex(slots.arraySize - 1).objectReferenceValue = text;
            data.ApplyModifiedProperties();
            OrderBoardTextAuthoring.Prepare(target);
            EditorSceneManager.MarkSceneDirty(target.gameObject.scene);
        }

        #endregion
        #endregion
    }
}
