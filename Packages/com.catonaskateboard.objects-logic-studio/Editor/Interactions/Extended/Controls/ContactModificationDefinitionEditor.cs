using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Draws the filters and effects for a shared contact modification.</summary>
    [CustomEditor(typeof(ContactModificationDefinition))]
    internal sealed class ContactModificationDefinitionEditor : UnityEditor.Editor
    {
        #region State

        private readonly ObjectStudioSections sections = new ObjectStudioSections();

        #endregion
        #region Methods
        #region Controls

        /// <summary>Opens the window from an asset and draws the rule fields on its draft.</summary>
        public override void OnInspectorGUI()
        {
            if (EditorUtility.IsPersistent(target))
            {
                if (StudioButton.Draw(new GUIContent("Edit Modification", "Edit this modification in its own window.")))
                    ContactModificationWindow.Open((ContactModificationDefinition)target);
                return;
            }
            using ObjectStudioFieldLayout layout = new ObjectStudioFieldLayout(205f);
            serializedObject.Update();
            ExtendedInteractionControls.DrawContactRule(serializedObject.FindProperty("Settings"), sections);
            serializedObject.ApplyModifiedProperties();
        }

        #endregion
        #endregion
    }
}
