using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Lets a graph row select or create the entry that holds its pages.</summary>
    internal static class DialogueEntryControls
    {
        #region Methods

        #region Drawing

        /// <summary>Draws the entry field and buttons to open, copy or create its asset.</summary>
        /// <param name="property">Entry reference on the current draft row.</param>
        internal static void Draw(SerializedProperty property)
        {
            StudioFieldGUI.PropertyField(property);
            using StudioButton.RowScope row = new StudioButton.RowScope();
            using (new EditorGUI.DisabledScope(property.objectReferenceValue == null))
            {
                if (StudioButton.Draw(new GUIContent("Open Entry", "Edit this entry in its own window.")))
                    DialogueEntryWindow.Open((DialogueEntry)property.objectReferenceValue);
                if (StudioButton.Draw(new GUIContent("Make Copy", "Save a copy and use it on this row.")))
                {
                    DialogueEntry copy = ObjectPresetCopy.Save((DialogueEntry)property.objectReferenceValue);
                    if (copy != null)
                        property.objectReferenceValue = copy;
                }
            }
            if (!StudioButton.Draw(new GUIContent("New Entry", "Create an entry and assign it to this row.")))
                return;
            string path = EditorUtility.SaveFilePanelInProject("New Entry", "Dialogue Entry", "asset", "Save the reusable text pages.");
            if (string.IsNullOrEmpty(path))
                return;
            // New entries start with typing enabled.
            DialogueEntry entry = ScriptableObject.CreateInstance<DialogueEntry>();
            entry.TextEffects.Typewriter = true;
            entry.Name = System.IO.Path.GetFileNameWithoutExtension(path);
            AssetDatabase.CreateAsset(entry, AssetDatabase.GenerateUniqueAssetPath(path));
            Undo.RegisterCreatedObjectUndo(entry, "Create Dialogue Entry");
            property.objectReferenceValue = entry;
            DialogueEntryWindow.Open(entry);
        }

        #endregion

        #endregion
    }
}
