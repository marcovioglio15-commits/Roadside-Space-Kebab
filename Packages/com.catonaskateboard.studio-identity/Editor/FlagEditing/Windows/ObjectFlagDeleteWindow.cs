using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.StudioIdentity.Editor
{
    /// <summary>Shows which fields will lose references when selected flags are deleted.</summary>
    internal sealed class ObjectFlagDeleteWindow : EditorWindow
    {
        #region State

        private ObjectFlag[] flags;
        private List<ObjectFlagField> uses;
        private Vector2 scroll;
        private bool confirmed;

        #endregion
        #region Methods
        #region Window

        /// <summary>Asks the user to confirm which flags and references to remove on Apply.</summary>
        /// <param name="targets">Flags selected for deletion.</param>
        /// <param name="references">Fields that use the selected flags.</param>
        /// <returns>True if the user adds the deletion to the draft.</returns>
        internal static bool Confirm(IEnumerable<ObjectFlag> targets, List<ObjectFlagField> references)
        {
            ObjectFlag[] definitions = targets.ToArray();
            // A short confirmation is enough when there are no references to review.
            if (references.Count == 0)
                return EditorUtility.DisplayDialog("Delete Identity Flags", "Delete " + definitions.Length
                    + " flag(s) on the next Apply? No assigned uses were found.", "Stage Deletion", "Cancel");
            ObjectFlagDeleteWindow window = CreateInstance<ObjectFlagDeleteWindow>();
            window.flags = definitions;
            window.uses = references;
            window.titleContent = new GUIContent("Flags In Use");
            window.minSize = new Vector2(650f, 420f);
            window.position = new Rect(200f, 200f, 760f, 520f);
            window.ShowModalUtility();
            return window.confirmed;
        }

        /// <summary>Lists each affected field and its full location before confirmation.</summary>
        private void OnGUI()
        {
            EditorGUILayout.LabelField("Warning: selected flags are currently in use.", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Apply will remove these references and definitions. Discard will keep them.", EditorStyles.wordWrappedLabel);
            using (EditorGUILayout.ScrollViewScope view = new EditorGUILayout.ScrollViewScope(scroll))
            {
                scroll = view.scrollPosition;
                foreach (ObjectFlagField field in uses)
                {
                    EditorGUILayout.Space(6f);
                    EditorGUILayout.LabelField(string.Join(", ", field.Flags.Where(flag => flags.Contains(flag))
                        .Select(flag => flag.DisplayName).Distinct()), EditorStyles.boldLabel);
                    EditorGUILayout.SelectableLabel(field.Location, EditorStyles.wordWrappedMiniLabel,
                        GUILayout.Height(Mathf.Max(32f, EditorStyles.wordWrappedMiniLabel.CalcHeight(new GUIContent(field.Location), position.width - 40f))));
                }
            }
            using EditorGUILayout.HorizontalScope buttons = new EditorGUILayout.HorizontalScope();
            if (GUILayout.Button(new GUIContent("Cancel", "Keep the definitions and all references.")))
                Close();
            if (GUILayout.Button(new GUIContent("Stage Deletion", "Queue the flags and their references for removal on Apply.")))
            {
                confirmed = true;
                Close();
            }
        }

        #endregion
        #endregion
    }
}
