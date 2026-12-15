using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Opens the selected Hover card in the workspace and displays settings warnings.</summary>
    [CustomEditor(typeof(ObjectHover))]
    internal sealed class ObjectHoverEditor : UnityEditor.Editor
    {
        #region Methods

        #region Inspector

        /// <summary>Draws the workspace button and any warning for the saved card.</summary>
        public override void OnInspectorGUI()
        {
            using ObjectStudioFieldLayout layout = new ObjectStudioFieldLayout(205f);
            ObjectHover hover = (ObjectHover)target;
            // Use the workspace only when the prefab can be edited.
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode
                || !ObjectAuthoringSave.TryValidate(hover.gameObject, out _)))
                if (StudioButton.Draw(new GUIContent("Open Objects Logic Studio", "Edit this Hover card and apply or discard the draft.")))
                    ObjectsLogicStudioWindow.Open(hover);
            if (!hover.TryValidate(out string warning))
                EditorGUILayout.HelpBox(warning, MessageType.Warning);
        }

        #endregion

        #endregion
    }
}
