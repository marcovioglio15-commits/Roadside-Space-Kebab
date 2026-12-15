using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Draws the cards a day waits for or resets in its gameplay scene.</summary>
    internal static class SpawnFlowSceneControls
    {
        #region Methods
        #region Drawing

        /// <summary>Shows scene card pickers when the start condition or selected resets use them.</summary>
        /// <param name="day">Day draft being edited.</param>
        internal static void Draw(SerializedProperty day)
        {
            string scene = day.FindPropertyRelative("Scene").stringValue;
            HoverControls.Field(day, "WaitBeforeFirstSpawn");
            if (day.FindPropertyRelative("WaitBeforeFirstSpawn").boolValue)
                Selection(day.FindPropertyRelative("StartInteraction"), scene, false, "Start After");
            HoverControls.Field(day, "ResetAnimations");
            if ((DayAnimationReset)day.FindPropertyRelative("ResetAnimations").enumValueIndex != DayAnimationReset.Selected)
                return;
            SerializedProperty animations = day.FindPropertyRelative("AnimationsToReset");
            // Stop drawing old rows after moving or removing a reset target.
            for (int index = 0; index < animations.arraySize; index++)
            {
                if (StudioArrayGUI.Header(animations, index, new GUIContent("Reset " + (index + 1), animations.tooltip)))
                    break;
                if (animations.GetArrayElementAtIndex(index).isExpanded)
                    using (new StudioIndentScope())
                        Selection(animations.GetArrayElementAtIndex(index), scene, true, "Scene Animation");
            }
            StudioArrayGUI.Add(animations, "Add Animation", () => new SceneInteractionReference());
        }

        /// <summary>Shows the saved link and lists cards from the day's gameplay scene.</summary>
        /// <param name="property">Plan field that stores the selected scene card.</param>
        /// <param name="scene">Day's configured scene path.</param>
        /// <param name="animationsOnly">True if the picker is for animation resets.</param>
        /// <param name="label">Name of the field in the tool.</param>
        private static void Selection(SerializedProperty property, string scene, bool animationsOnly, string label)
        {
            SceneInteractionReference current = (SceneInteractionReference)property.boxedValue;
            using StudioFieldLayout field = new StudioFieldLayout(new GUIContent(label, property.tooltip));
            Rect rect = field.GetRect(EditorGUIUtility.singleLineHeight);
            rect = field.ValueRect(rect);
            string caption = current is { IsValid: true } ? current.Path + " / " + current.Interaction.Kind + " · " + current.Interaction.Name : "Select Interaction";
            if (!EditorGUI.DropdownButton(rect, new GUIContent(caption), FocusType.Keyboard))
                return;
            UnityEngine.Object owner = property.serializedObject.targetObject;
            string path = property.propertyPath;
            System.Func<bool> guard = StudioFieldMenu.Guard(owner, path);
            GenericMenu menu = new GenericMenu { allowDuplicateNames = true };
            // Scan cards only when the menu opens. Preview copies cannot be saved as links.
            string currentSelection = JsonUtility.ToJson(current);
            foreach (ObjectInteraction candidate in Resources.FindObjectsOfTypeAll<ObjectInteraction>())
            {
                if (EditorUtility.IsPersistent(candidate) || !candidate.gameObject.scene.IsValid() || candidate.gameObject.scene.path != scene
                    || EditorSceneManager.IsPreviewScene(candidate.gameObject.scene) || PrefabStageUtility.GetPrefabStage(candidate.gameObject) != null
                    || animationsOnly && candidate is not ObjectTriggerAnimation || candidate is ObjectSpawnManager)
                    continue;
                SceneInteractionReference selection = new SceneInteractionReference
                {
                    Path = AnimationUtility.CalculateTransformPath(candidate.transform, null),
                    Interaction = LocalInteractionReference.Capture(candidate)
                };
                if (!selection.IsValid || selection.Resolve(candidate.gameObject.scene) != candidate)
                    continue;
                menu.AddItem(new GUIContent(selection.Path + "/" + selection.Interaction.Kind + "/" + candidate.InteractionName + " [" + (selection.Interaction.Occurrence + 1) + "]"),
                    currentSelection == JsonUtility.ToJson(selection), () =>
                    {
                        // The draft can change while the menu is open.
                        if (!guard())
                            return;
                        using SerializedObject data = new SerializedObject(owner);
                        data.FindProperty(path).boxedValue = selection;
                        data.ApplyModifiedProperties();
                        StudioFieldMenu.Notify(owner);
                    });
            }
            if (menu.GetItemCount() == 0)
                menu.AddDisabledItem(new GUIContent("Open the day's scene and choose a card with a unique path"));
            menu.DropDown(rect);
        }

        #endregion
        #endregion
    }
}
