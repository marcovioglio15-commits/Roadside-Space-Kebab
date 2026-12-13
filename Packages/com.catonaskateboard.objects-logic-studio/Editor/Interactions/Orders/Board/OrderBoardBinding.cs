using System;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Lets a prefab pick an Order Board by ID from the open scenes.</summary>
    internal static class OrderBoardBinding
    {
        #region Methods
        #region Controls

        /// <summary>Shows the saved board ID and a shortcut to its editor.</summary>
        /// <param name="identity">Board ID saved in the prefab.</param>
        internal static void Draw(SerializedProperty identity)
        {
            OrderBoard[] boards = Resources.FindObjectsOfTypeAll<OrderBoard>();
            OrderBoard matched = Array.Find(boards, board => IsSceneBoard(board) && board.Identity == identity.stringValue);
            using StudioFieldLayout field = new StudioFieldLayout(new GUIContent("Scene Board", "Select a board in a loaded gameplay scene. Only its ID is saved in the prefab."));
            Rect rect = field.GetRect(EditorGUIUtility.singleLineHeight);
            StudioFieldMenu.Context(rect, identity);
            using (new StudioFieldColors(rect, StudioFieldColors.Key(identity)))
            {
                rect = field.ValueRect(rect);
                if (EditorGUI.DropdownButton(rect, new GUIContent(matched != null
                    ? matched.gameObject.scene.name + " / " + matched.name + " (" + matched.Capacity + " slots)"
                    : identity.stringValue + " (not loaded)"), FocusType.Keyboard))
                    Menu(identity, boards).DropDown(rect);
            }
            // The ID can also be entered for a scene that is closed.
            StudioFieldGUI.PropertyField(identity, new GUIContent("Board ID", "Use the ID on the Order Board that should show these orders."));
            if (StudioButton.Draw(new GUIContent(matched != null ? "Edit Scene Board" : "Configure Scene Board",
                "Open the window for editing the scene board and its slots.")))
                OrderBoardWindow.Open(matched);
        }

        /// <summary>Checks if the board belongs to an open gameplay scene.</summary>
        /// <param name="board">Board found by the editor.</param>
        /// <returns>True for a scene board outside Prefab Mode and previews.</returns>
        internal static bool IsSceneBoard(OrderBoard board)
        {
            return board != null && !EditorUtility.IsPersistent(board) && board.gameObject.scene.IsValid()
                && board.gameObject.scene.isLoaded && !EditorSceneManager.IsPreviewScene(board.gameObject.scene);
        }

        /// <summary>Builds the board picker and checks the prefab draft again when a choice is made.</summary>
        /// <param name="property">Destination board ID.</param>
        /// <param name="boards">Boards found in the editor.</param>
        /// <returns>Menu of boards in open gameplay scenes.</returns>
        private static GenericMenu Menu(SerializedProperty property, OrderBoard[] boards)
        {
            GenericMenu menu = new GenericMenu { allowDuplicateNames = true };
            UnityEngine.Object owner = property.serializedObject.targetObject;
            string path = property.propertyPath;
            Func<bool> guard = StudioFieldMenu.Guard(owner, path);
            // Save the selected ID only while this draft is still open.
            foreach (OrderBoard board in boards)
                if (IsSceneBoard(board))
                    menu.AddItem(new GUIContent(board.gameObject.scene.name + "/" + board.name),
                        board.Identity == property.stringValue, () =>
                        {
                            if (!guard() || board == null)
                                return;
                            using SerializedObject data = new SerializedObject(owner);
                            data.FindProperty(path).stringValue = board.Identity;
                            data.ApplyModifiedProperties();
                            StudioFieldMenu.Notify(owner);
                        });
            if (menu.GetItemCount() == 0)
                menu.AddDisabledItem(new GUIContent("No boards in loaded gameplay scenes"));
            return menu;
        }

        #endregion
        #endregion
    }
}
