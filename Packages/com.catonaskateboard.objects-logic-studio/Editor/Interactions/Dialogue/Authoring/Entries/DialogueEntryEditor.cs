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
        private readonly DialogueTextPreview preview = new DialogueTextPreview();
        private DialoguePalettePreset presets;
        private int previewPage = -1;

        #endregion

        #region Properties

        /// <summary>Whether the preview needs a new frame from the entry window.</summary>
        internal bool PreviewAnimating => preview.IsAnimating;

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
            bool previewVisible = false;
            // Only one expanded page can use the preview at a time.
            for (int index = 0; index < pages.arraySize; index++)
            {
                if (StudioArrayGUI.Header(pages, index, new GUIContent("Page " + (index + 1), pages.tooltip)))
                {
                    previewPage = -1;
                    previewVisible = false;
                    break;
                }
                SerializedProperty page = pages.GetArrayElementAtIndex(index);
                if (!page.isExpanded)
                    continue;
                using StudioIndentScope indent = new StudioIndentScope();
                HoverControls.Field(page, "Speaker");
                bool showing = index == previewPage;
                if (StudioButton.Draw(new GUIContent(showing ? "Hide Preview" : "Show Preview", "Switch between editing this page and playing its text effects.")))
                {
                    GUI.FocusControl(null);
                    previewPage = showing ? -1 : index;
                    showing = !showing;
                }
                if (showing)
                {
                    previewVisible = true;
                    preview.Draw((DialogueEntry)target, index);
                }
                else
                {
                    selection.Draw(page.FindPropertyRelative("Text"));
                    DialogueTextControls.Tokens(page.FindPropertyRelative("Text"), selection, settings);
                }
            }
            StudioArrayGUI.Add(pages, "Add Page", () => new DialogueLine());
            if (serializedObject.ApplyModifiedProperties())
                preview.Refresh();
            if (!previewVisible)
                preview.Dispose();
        }

        /// <summary>Listens for Play Mode transitions even when domain reload is disabled.</summary>
        private void OnEnable() => EditorApplication.playModeStateChanged += PlayModeChanged;

        /// <summary>Closes the temporary scene when the draft editor is replaced or closed.</summary>
        private void OnDisable()
        {
            EditorApplication.playModeStateChanged -= PlayModeChanged;
            preview.Dispose();
        }

        /// <summary>Closes the editor preview before the game starts.</summary>
        /// <param name="state">Current Play Mode transition.</param>
        private void PlayModeChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.ExitingEditMode)
                return;
            previewPage = -1;
            preview.Dispose();
        }

        #endregion

        #endregion
    }
}
