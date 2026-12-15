using StudioGUI = CatOnASkateboard.StudioColors.Editor.StudioFieldGUI;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Shows the saved action and opens the card in Objects Logic Studio.</summary>
    [CustomEditor(typeof(ObjectSingleInteraction), true)]
    internal sealed class ObjectSingleInteractionEditor : UnityEditor.Editor
    {
        #region Methods

        #region Inspector

        /// <summary>Shows the action, the first validation issue and a shortcut to the card.</summary>
        public override void OnInspectorGUI()
        {
            using ObjectStudioFieldLayout layout = new ObjectStudioFieldLayout(205f);
            // The tool keeps binding changes in the draft until Apply.
            ObjectSingleInteraction feature = (ObjectSingleInteraction)target;
            using (new EditorGUI.DisabledScope(true))
                StudioGUI.PropertyField(serializedObject.FindProperty("action"));
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode
                || !ObjectAuthoringSave.TryValidate(feature.gameObject, out _)))
                if (StudioButton.Draw(new GUIContent("Open Objects Logic Studio", "Edit this card's action and settings.")))
                    ObjectsLogicStudioWindow.Open(feature);
            if (!feature.TryValidate(out string warning))
                EditorGUILayout.HelpBox(warning, MessageType.Warning);
        }

        #endregion

        #endregion
    }
}
