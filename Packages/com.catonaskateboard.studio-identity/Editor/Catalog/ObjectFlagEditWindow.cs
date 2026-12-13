using System;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.StudioIdentity.Editor
{
    /// <summary>Edits one flag's name, group, and description in the Studio Identity draft.</summary>
    internal sealed class ObjectFlagEditWindow : EditorWindow
    {
        #region Fields

        [Header("Definition")]
        [Tooltip("Flag whose definition is being edited.")]
        [SerializeField]
        private ObjectFlag flag;
        [Tooltip("Studio Identity draft that keeps these edits until Apply.")]
        [SerializeField]
        private ObjectFlagDraftSession session;

        #endregion
        #region Methods
        #region Window

        /// <summary>Opens the editable copy of the selected flag.</summary>
        /// <param name="target">Flag to edit.</param>
        /// <param name="draft">Draft containing the copy.</param>
        internal static void Open(ObjectFlag target, ObjectFlagDraftSession draft)
        {
            try
            {
                draft.Editable(target);
                ObjectFlagEditWindow window = GetWindow<ObjectFlagEditWindow>("Edit Object Flag");
                window.flag = target;
                window.session = draft;
                window.minSize = new Vector2(380f, 240f);
                window.Show();
                window.Focus();
            }
            catch (InvalidOperationException exception)
            {
                ObjectFlagOperations.Report(exception.Message, Array.Empty<string>());
            }
        }

        /// <summary>Shows the definition fields and tells the main window when the draft changes.</summary>
        private void OnGUI()
        {
            // The main window may have released the draft or queued this flag for deletion.
            if (session == null || session.Released || flag == null || session.IsDeleted(flag))
                return;
            using SerializedObject data = new SerializedObject(session.Editable(flag));
            EditorGUILayout.PropertyField(data.FindProperty("DisplayName"));
            EditorGUILayout.PropertyField(data.FindProperty("Group"));
            SerializedProperty description = data.FindProperty("Description");
            EditorGUILayout.LabelField(new GUIContent("Description", description.tooltip));
            description.stringValue = EditorGUILayout.TextArea(description.stringValue, GUILayout.MinHeight(90f), GUILayout.ExpandHeight(true));
            if (data.ApplyModifiedProperties())
                session.Notify();
            EditorGUILayout.LabelField("Changes remain in the main draft.", EditorStyles.miniLabel);
            if (GUILayout.Button(new GUIContent("Done", "Close and keep the edits in the draft.")))
                Close();
        }

        #endregion
        #endregion
    }
}
