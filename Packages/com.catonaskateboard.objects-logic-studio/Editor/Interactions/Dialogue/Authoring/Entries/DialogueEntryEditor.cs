using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Draws the entry's pages, speakers, effect defaults and named text tokens.</summary>
    [CustomEditor(typeof(DialogueEntry))]
    internal sealed class DialogueEntryEditor : UnityEditor.Editor
    {
        #region State

        private readonly DialogueTextSelection selection = new DialogueTextSelection();
        private DialoguePalettePreset presets;

        #endregion

        #region Methods

        #region Drawing

        /// <summary>Opens the entry window from an asset and shows the fields on its draft.</summary>
        public override void OnInspectorGUI()
        {
            if (EditorUtility.IsPersistent(target))
            {
                if (StudioButton.Draw(new GUIContent("Open Entry", "Edit the pages and text effects in the entry window.")))
                    DialogueEntryWindow.Open((DialogueEntry)target);
                return;
            }
            serializedObject.Update();
            StudioFieldGUI.PropertyField(serializedObject.FindProperty("Name"));
            SerializedProperty settings = serializedObject.FindProperty("TextEffects");
            DialogueTextControls.Draw(settings);
            DialoguePaletteControls.Draw(settings, ref presets);
            SerializedProperty pages = serializedObject.FindProperty("Lines");
            // Draw the text selection and its token menu together for each open page.
            for (int index = 0; index < pages.arraySize; index++)
            {
                if (StudioArrayGUI.Header(pages, index, new GUIContent("Page " + (index + 1), pages.tooltip)))
                    break;
                SerializedProperty page = pages.GetArrayElementAtIndex(index);
                if (!page.isExpanded)
                    continue;
                using StudioIndentScope indent = new StudioIndentScope();
                HoverControls.Field(page, "Speaker");
                selection.Draw(page.FindPropertyRelative("Text"));
                DialogueTextControls.Tokens(page.FindPropertyRelative("Text"), selection, settings);
            }
            StudioArrayGUI.Add(pages, "Add Page", () => new DialogueLine());
            serializedObject.ApplyModifiedProperties();
        }

        #endregion

        #endregion
    }
}
