using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Lets a contact card reference reusable modification assets.</summary>
    internal static class ContactModificationControls
    {
        #region Methods
        #region Controls

        /// <summary>Lists the modifications in order and lets the user open or create each asset.</summary>
        /// <param name="settings">Contact settings that hold the modification references.</param>
        internal static void Draw(SerializedProperty settings)
        {
            SerializedProperty modifications = settings.FindPropertyRelative("Modifications");
            modifications.isExpanded = StudioArrayGUI.Foldout(modifications, new GUIContent("Modifications", modifications.tooltip));
            if (!modifications.isExpanded)
                return;
            using StudioIndentScope listIndent = new StudioIndentScope();
            for (int index = 0; index < modifications.arraySize; index++)
            {
                SerializedProperty entry = modifications.GetArrayElementAtIndex(index);
                ContactModificationDefinition definition = entry.objectReferenceValue as ContactModificationDefinition;
                string name = definition != null && definition.Settings != null ? definition.Settings.Name : "Modification " + (index + 1);
                if (StudioArrayGUI.Header(modifications, index, new GUIContent(name, "Open the preset for this contact rule.")))
                    break;
                if (!entry.isExpanded)
                    continue;
                using StudioIndentScope indent = new StudioIndentScope();
                StudioFieldGUI.PropertyField(entry, new GUIContent("Preset", "Modification asset to run from this card."));
                using StudioButton.RowScope row = new StudioButton.RowScope();
                using (new EditorGUI.DisabledScope(definition == null))
                    if (StudioButton.Draw(new GUIContent("Edit", "Edit this modification in its own window.")))
                        ContactModificationWindow.Open(definition);
                if (StudioButton.Draw(new GUIContent("New", "Create a modification and assign it to this row.")))
                    Create(entry);
            }
            StudioArrayGUI.Add(modifications, "Add Modification", () => null);
        }

        /// <summary>Saves a new modification asset, assigns it to the draft and opens its editor.</summary>
        /// <param name="entry">Draft reference receiving the new definition.</param>
        private static void Create(SerializedProperty entry)
        {
            string path = EditorUtility.SaveFilePanelInProject("New Contact Modification", "Contact Modification", "asset", "Choose where to save this modification.");
            if (string.IsNullOrEmpty(path))
                return;
            ContactModificationDefinition definition = ScriptableObject.CreateInstance<ContactModificationDefinition>();
            AssetDatabase.CreateAsset(definition, AssetDatabase.GenerateUniqueAssetPath(path));
            Undo.RegisterCreatedObjectUndo(definition, "Create Contact Modification");
            entry.objectReferenceValue = definition;
            ContactModificationWindow.Open(definition);
        }

        #endregion
        #endregion
    }
}
