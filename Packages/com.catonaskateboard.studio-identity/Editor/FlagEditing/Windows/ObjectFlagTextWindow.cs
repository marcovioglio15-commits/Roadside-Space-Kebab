using System;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.StudioIdentity.Editor
{
    /// <summary>Asks for the name of a group to add or rename.</summary>
    internal sealed class ObjectFlagTextWindow : EditorWindow
    {
        #region State

        private string value;
        private string label;
        private Action<string> apply;

        #endregion
        #region Methods
        #region Window

        /// <summary>Opens the group name field for the chosen action.</summary>
        /// <param name="title">Action shown in the window title and field label.</param>
        /// <param name="initial">Name to show when the window opens.</param>
        /// <param name="onApply">Callback that adds the entered name to the draft.</param>
        internal static void Open(string title, string initial, Action<string> onApply)
        {
            ObjectFlagTextWindow window = CreateInstance<ObjectFlagTextWindow>();
            window.titleContent = new GUIContent(title);
            window.label = title;
            window.value = initial;
            window.apply = onApply;
            window.minSize = new Vector2(360f, 90f);
            window.ShowUtility();
        }

        /// <summary>Passes the name to the draft when the user selects Stage.</summary>
        private void OnGUI()
        {
            value = EditorGUILayout.TextField(new GUIContent(label, "Name to use for the group."), value);
            using EditorGUI.DisabledScope empty = new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(value));
            if (GUILayout.Button(new GUIContent("Stage", "Add this change to the main draft.")))
            {
                try
                {
                    apply?.Invoke(value);
                    Close();
                }
                catch (InvalidOperationException exception)
                {
                    ObjectFlagOperations.Report(exception.Message, Array.Empty<string>());
                }
            }
        }

        #endregion
        #endregion
    }
}
