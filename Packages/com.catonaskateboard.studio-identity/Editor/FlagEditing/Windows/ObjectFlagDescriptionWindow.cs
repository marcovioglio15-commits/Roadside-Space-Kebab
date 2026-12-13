using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.StudioIdentity.Editor
{
    /// <summary>Edits flag descriptions one at a time or for a whole selection.</summary>
    internal sealed class ObjectFlagDescriptionWindow : EditorWindow
    {
        #region Fields

        [Header("Selection")]
        [Tooltip("Flags selected when this window opened.")]
        [SerializeField]
        private ObjectFlag[] flags = Array.Empty<ObjectFlag>();
        [Tooltip("Studio Identity draft that receives these edits.")]
        [SerializeField]
        private ObjectFlagDraftSession session;

        #endregion
        #region State

        private string bulkText = string.Empty;
        private bool mixed;
        private bool bulkEdited;
        private Vector2 scroll;

        #endregion
        #region Methods
        #region Lifecycle

        /// <summary>Opens selected descriptions and fills the shared field when they match.</summary>
        /// <param name="targets">Flags selected in the groups tab.</param>
        /// <param name="draft">Draft containing the descriptions.</param>
        internal static void Open(ObjectFlag[] targets, ObjectFlagDraftSession draft)
        {
            ObjectFlagDescriptionWindow window = GetWindow<ObjectFlagDescriptionWindow>("Flag Descriptions");
            if (window.session != null)
                window.session.Changed -= window.Repaint;
            window.flags = targets.Where(flag => flag != null).Distinct().ToArray();
            window.session = draft;
            window.session.Changed += window.Repaint;
            // Keep a mixed selection blank until the user enters a shared description.
            string[] descriptions = window.flags.Select(flag => draft.Definition(flag).Description ?? string.Empty).Distinct().ToArray();
            window.mixed = descriptions.Length > 1;
            window.bulkText = descriptions.Length == 1 ? descriptions[0] : string.Empty;
            window.bulkEdited = false;
            window.minSize = new Vector2(460f, 340f);
            window.Show();
            window.Focus();
        }

        /// <summary>Updates the window when Undo or Redo changes a description.</summary>
        private void OnEnable()
        {
            Undo.undoRedoPerformed += Repaint;
        }

        /// <summary>Stops listening to draft and Undo changes when the window closes.</summary>
        private void OnDisable()
        {
            Undo.undoRedoPerformed -= Repaint;
            if (session != null)
                session.Changed -= Repaint;
        }

        #endregion
        #region Drawing

        /// <summary>Shows each description and offers a shared edit when several flags are selected.</summary>
        private void OnGUI()
        {
            if (session == null || session.Released)
                return;
            EditorGUILayout.LabelField(flags.Length + " selected flags", EditorStyles.boldLabel);
            if (flags.Length > 1)
            {
                EditorGUILayout.LabelField(new GUIContent("Description for All", "Set one description on every selected flag."));
                EditorGUI.showMixedValue = mixed && !bulkEdited;
                EditorGUI.BeginChangeCheck();
                bulkText = EditorGUILayout.TextArea(bulkText, GUILayout.MinHeight(55f));
                if (EditorGUI.EndChangeCheck())
                    bulkEdited = true;
                EditorGUI.showMixedValue = false;
                using (new EditorGUI.DisabledScope(mixed && !bulkEdited))
                    if (GUILayout.Button(new GUIContent("Set for All Selected", "Put this text in the draft for all selected flags.")))
                        Edit(flags, bulkText);
            }
            // Keep individual fields visible even when the shared field is mixed.
            using (EditorGUILayout.ScrollViewScope view = new EditorGUILayout.ScrollViewScope(scroll))
            {
                scroll = view.scrollPosition;
                foreach (ObjectFlag flag in flags)
                {
                    if (flag == null || session.IsDeleted(flag))
                        continue;
                    ObjectFlag definition = session.Definition(flag);
                    EditorGUILayout.LabelField(new GUIContent(definition.DisplayName, definition.Description), EditorStyles.boldLabel);
                    EditorGUI.BeginChangeCheck();
                    string text = EditorGUILayout.TextArea(definition.Description ?? string.Empty, GUILayout.MinHeight(65f));
                    if (EditorGUI.EndChangeCheck())
                        Edit(new[] { flag }, text);
                    GUILayout.Space(6f);
                }
            }
            EditorGUILayout.LabelField("Changes remain in the main draft.", EditorStyles.miniLabel);
            if (GUILayout.Button(new GUIContent("Done", "Close and keep the description edits in the draft.")))
                Close();
        }

        /// <summary>Updates the selected draft descriptions in one Undo step.</summary>
        /// <param name="targets">Flags receiving this text.</param>
        /// <param name="text">Description to save in the draft. Empty clears it.</param>
        private void Edit(ObjectFlag[] targets, string text)
        {
            try
            {
                session.Edit(targets, flag => flag.Description = text, "Edit flag descriptions");
            }
            catch (InvalidOperationException exception)
            {
                ObjectFlagOperations.Report(exception.Message, Array.Empty<string>());
            }
        }

        #endregion
        #endregion
    }
}
