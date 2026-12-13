using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Opens extended interaction cards in Objects Logic Studio and shows their Play status.</summary>
    [CustomEditor(typeof(ObjectExtendedInteraction), true)]
    internal sealed class ExtendedInteractionEditor : UnityEditor.Editor
    {
        #region Methods

        #region Inspector

        /// <summary>Shows the card's name, type, workspace shortcut and any live progress.</summary>
        public override void OnInspectorGUI()
        {
            using ObjectStudioFieldLayout layout = new ObjectStudioFieldLayout(205f);
            ObjectExtendedInteraction feature = (ObjectExtendedInteraction)target;
            EditorGUILayout.LabelField(feature.InteractionName, EditorStyles.boldLabel);
            EditorGUILayout.LabelField(ObjectNames.NicifyVariableName(feature.Kind.ToString()), EditorStyles.miniLabel);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode
                || !ObjectAuthoringSave.TryValidate(feature.gameObject, out _)))
                if (StudioButton.Draw(new GUIContent("Open Objects Logic Studio", "Select this card in the tool. Use Open to edit its prefab.")))
                    ObjectsLogicStudioWindow.Open(feature);
            // Show progress only for cards that report it during Play.
            if (Application.isPlaying && feature is ObjectInteractionUnlock or ObjectSlice or ObjectDialogue or ObjectContactModifier)
                EditorGUILayout.LabelField(feature switch
                {
                    ObjectInteractionUnlock rule => rule.IsApplied ? rule.Settings.Operation + " applied" : "Waiting for conditions",
                    ObjectSlice slice => slice.IsComplete ? "Completed" : "Steps: " + slice.CompletedSteps + " / " + (slice.Settings?.Steps?.Length ?? 0),
                    ObjectDialogue dialogue => dialogue.IsSpeaking ? "Speaking" : "Waiting",
                    ObjectContactModifier contact => contact.IsModifying ? "Modifying" : "Waiting for contact",
                    _ => string.Empty
                });
        }

        #endregion

        #endregion
    }
}
