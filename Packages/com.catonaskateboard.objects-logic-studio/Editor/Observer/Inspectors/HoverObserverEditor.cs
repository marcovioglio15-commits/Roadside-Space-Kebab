using StudioGUI = CatOnASkateboard.StudioColors.Editor.StudioFieldGUI;
using CatOnASkateboard.StudioColors.Editor;
using CatOnASkateboard.StudioIdentity.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Shows camera, player flag, and HUD setup for the Hover Observer.</summary>
    [CustomEditor(typeof(HoverObserver))]
    internal sealed class HoverObserverEditor : UnityEditor.Editor
    {
        #region Methods

        #region Inspector

        /// <summary>Edits observer setup and lets the user refresh it during Play.</summary>
        public override void OnInspectorGUI()
        {
            using ObjectStudioFieldLayout layout = new ObjectStudioFieldLayout(205f);
            serializedObject.Update();
            StudioGUI.PropertyField(serializedObject.FindProperty("view"));
            SerializedProperty flag = serializedObject.FindProperty("playerFlag");
            ObjectFlagSelector.Draw(flag);
            // Scene HUD setup is only available before Play.
            using (new EditorGUI.DisabledScope(Application.isPlaying))
                StudioGUI.PropertyField(serializedObject.FindProperty("sceneHud"));
            serializedObject.ApplyModifiedProperties();
            HoverObserver observer = (HoverObserver)target;
            if (!Application.isPlaying)
                ObjectSceneHudAuthoring.Draw(observer);
            if (Application.isPlaying && StudioButton.Draw(new GUIContent("Refresh Context", "Look up the camera, player, and HUD again.")))
                observer.RefreshContext();
            if (observer.Warning.Length > 0)
                EditorGUILayout.HelpBox(observer.Warning, MessageType.Warning);
        }

        #endregion

        #endregion
    }
}
