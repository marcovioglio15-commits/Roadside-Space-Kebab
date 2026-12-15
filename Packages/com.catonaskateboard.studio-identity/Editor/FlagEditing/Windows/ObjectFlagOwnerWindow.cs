using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.StudioIdentity.Editor
{
    /// <summary>Lets the project scan open one field in a separate window.</summary>
    internal sealed class ObjectFlagOwnerWindow : EditorWindow
    {
        #region Fields

        [Header("Selection")]
        [Tooltip("Asset or component that owns the field.")]
        [SerializeField]
        private UnityEngine.Object owner;
        [Tooltip("Path of the field selected in the project scan.")]
        [SerializeField]
        private string propertyPath;
        private ObjectFlagField field;

        #endregion
        #region Methods
        #region Window

        /// <summary>Starts listening for Undo and Redo so the field stays current.</summary>
        private void OnEnable()
        {
            Undo.undoRedoPerformed += OnProjectChange;
        }

        /// <summary>Stops listening for Undo and Redo when the window closes.</summary>
        private void OnDisable()
        {
            Undo.undoRedoPerformed -= OnProjectChange;
        }

        /// <summary>Opens a field from the scan without changing which object the Inspector shows.</summary>
        /// <param name="target">Asset or component that owns the field.</param>
        /// <param name="path">Serialized path within the owner.</param>
        internal static void Open(UnityEngine.Object target, string path)
        {
            ObjectFlagOwnerWindow window = GetWindow<ObjectFlagOwnerWindow>("Flag Selection");
            window.owner = target;
            window.propertyPath = path;
            window.field = null;
            window.minSize = new Vector2(480f, 160f);
            window.Show();
        }

        /// <summary>Clears the cached field after Undo or Redo so the next draw reads it again.</summary>
        private void OnProjectChange()
        {
            field = null;
            Repaint();
        }

        /// <summary>Uses the shared flag picker for flags and the ordinary Inspector field for other references.</summary>
        private void OnGUI()
        {
            if (owner == null)
                return;
            using EditorGUI.DisabledScope locked = new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode);
            using SerializedObject data = new SerializedObject(owner);
            SerializedProperty property = data.FindProperty(propertyPath);
            if (property == null)
            {
                EditorGUILayout.LabelField("This field no longer exists. Refresh the project scan.");
                return;
            }
            // Keep the field location tied to its source asset or scene for reporting and edits.
            bool flag = ObjectFlagStorage.IsFlag(property, out bool portable);
            string path = owner is Component component && !EditorUtility.IsPersistent(component)
                ? component.gameObject.scene.path : AssetDatabase.GetAssetPath(owner);
            field ??= new ObjectFlagField(path, owner, property, portable, flag, true);
            EditorGUILayout.LabelField(field.Root, EditorStyles.wordWrappedLabel);
            EditorGUILayout.LabelField(field.Label, EditorStyles.wordWrappedLabel);
            if (flag)
                ObjectFlagSelectionGUI.Draw(field, Repaint);
            else
            {
                EditorGUILayout.PropertyField(property, true);
                if (data.ApplyModifiedProperties())
                    field.Visit((target, selection) => true, true);
            }
        }

        #endregion
        #endregion
    }

    /// <summary>Shows the flag dropdown used by scan results and the field window.</summary>
    internal static class ObjectFlagSelectionGUI
    {
        #region Methods
        #region Drawing

        /// <summary>Shows current flags and opens the picker for this field.</summary>
        /// <param name="field">Field found by the project scan.</param>
        /// <param name="changed">Callback that refreshes the caller after a change.</param>
        /// <param name="session">Draft used for pending flag names and selections, if open.</param>
        internal static void Draw(ObjectFlagField field, Action changed, ObjectFlagDraftSession session = null)
        {
            ObjectFlag[] values = session != null ? session.Values(field) : field.Flags;
            string label = values.Length == 0 || values.Length == 1 && values[0] == null ? "None"
                : string.Join(", ", values.Select(flag => flag != null ? (session != null ? session.Definition(flag) : flag).DisplayName : "Missing"));
            Rect rect = GUILayoutUtility.GetRect(new GUIContent(label), EditorStyles.popup, GUILayout.MinWidth(120f), GUILayout.ExpandWidth(true));
            if (EditorGUI.DropdownButton(rect, new GUIContent(label, field.Location + "\nShared assets update every consumer."), FocusType.Keyboard))
                PopupWindow.Show(rect, new ObjectFlagPopup(field, changed, session));
        }

        #endregion
        #endregion
    }
}
