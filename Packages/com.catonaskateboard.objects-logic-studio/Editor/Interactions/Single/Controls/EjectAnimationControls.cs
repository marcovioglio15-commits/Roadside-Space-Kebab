using System;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Draws the animation that Eject can play before launch, including links to a scene.</summary>
    internal static class EjectAnimationControls
    {
        #region Methods
        #region Drawing

        /// <summary>Shows animation timing and links when Animate Before Trigger is on.</summary>
        /// <param name="settings">Eject draft or preset.</param>
        /// <param name="sections">Saved foldout state.</param>
        internal static void Draw(SerializedProperty settings, ObjectStudioSections sections)
        {
            if (!sections.Draw("Before Ejection", "Play an animation before starting the launch or pull.", settings,
                "AnimateBeforeEject", "ExternalAnimation", "AnimationIdentity", "WaitForAnimationReturn", "ForceAutoReturn", "AnimationOverlap", "ReturnOverlap"))
                return;
            using StudioIndentScope indent = new StudioIndentScope();
            HoverControls.Field(settings, "AnimateBeforeEject", "Animate Before Trigger");
            if (!settings.FindPropertyRelative("AnimateBeforeEject").boolValue)
                return;
            HoverControls.Field(settings, "ExternalAnimation");
            if (settings.FindPropertyRelative("ExternalAnimation").boolValue)
                Connection(settings.FindPropertyRelative("AnimationIdentity"));
            HoverControls.Field(settings, "WaitForAnimationReturn");
            bool forceReturnAvailable = !settings.FindPropertyRelative("WaitForAnimationReturn").boolValue;
            if (forceReturnAvailable)
            {
                HoverControls.Field(settings, "ForceAutoReturn");
                forceReturnAvailable = settings.FindPropertyRelative("ForceAutoReturn").boolValue;
            }
            // Only a Black Hole run lasts long enough to overlap the animation.
            if ((EjectBehavior)settings.FindPropertyRelative("Behavior").enumValueIndex != EjectBehavior.BlackHole)
                return;
            HoverControls.Field(settings, "AnimationOverlap", "Start Overlap (%)");
            if (forceReturnAvailable)
                HoverControls.Field(settings, "ReturnOverlap", "Return Overlap (%)");
        }

        /// <summary>Shows the saved scene animation and opens its picker in Prefab Mode.</summary>
        /// <param name="property">Scene animation ID stored by the draft or preset.</param>
        private static void Connection(SerializedProperty property)
        {
            ObjectTriggerAnimation current = Resolve(property.stringValue);
            using StudioFieldLayout field = new StudioFieldLayout(new GUIContent("Scene Animation", "Choose an animation in an open scene. The prefab stores its ID."));
            Rect rect = field.GetRect(EditorGUIUtility.singleLineHeight);
            StudioFieldMenu.Context(rect, property);
            using StudioFieldColors colors = new StudioFieldColors(rect, StudioFieldColors.Key(property));
            rect = field.ValueRect(rect);
            string label = current != null ? current.gameObject.scene.name + " / " + current.name + " / " + current.InteractionName
                : string.IsNullOrEmpty(property.stringValue) ? "Select Animation" : "Selected animation is not loaded";
            if (EditorGUI.DropdownButton(rect, new GUIContent(label), FocusType.Keyboard))
                Menu(property, current).DropDown(rect);
            if (current != null && current.gameObject.scene.isDirty)
                EditorGUILayout.LabelField(new GUIContent("Save the scene to retain its animation connection.",
                    "Save the scene so the animation keeps the ID used by this prefab."), EditorStyles.miniLabel);
        }

        /// <summary>Lists scene animations when the picker opens.</summary>
        /// <param name="property">Field that stores the selected animation ID.</param>
        /// <param name="current">Saved animation, if its scene is loaded.</param>
        /// <returns>Menu that saves the selected animation to the current draft.</returns>
        private static GenericMenu Menu(SerializedProperty property, ObjectTriggerAnimation current)
        {
            UnityEngine.Object owner = property.serializedObject.targetObject;
            string path = property.propertyPath;
            Func<bool> guard = StudioFieldMenu.Guard(owner, path);
            GenericMenu menu = new GenericMenu { allowDuplicateNames = true };
            foreach (ObjectTriggerAnimation candidate in Resources.FindObjectsOfTypeAll<ObjectTriggerAnimation>())
            {
                if (!IsSceneAnimation(candidate))
                    continue;
                string hierarchy = AnimationUtility.CalculateTransformPath(candidate.transform, null);
                menu.AddItem(new GUIContent(candidate.gameObject.scene.name + "/" + hierarchy + "/" + candidate.InteractionName), candidate == current, () =>
                {
                    // Skip clicks after the draft or animation has gone away.
                    if (!guard() || candidate == null)
                        return;
                    using SerializedObject data = new SerializedObject(owner);
                    data.FindProperty(path).stringValue = Connect(candidate);
                    data.ApplyModifiedProperties();
                    StudioFieldMenu.Notify(owner);
                });
            }
            if (menu.GetItemCount() == 0)
                menu.AddDisabledItem(new GUIContent("No Trigger Animations in loaded gameplay scenes"));
            return menu;
        }

        #endregion
        #region Identity

        /// <summary>Finds the saved animation in a loaded scene.</summary>
        /// <param name="identity">ID stored by Eject.</param>
        /// <returns>Component found by its scene ID or by a unique saved key. Null if neither resolves.</returns>
        internal static ObjectTriggerAnimation Resolve(string identity)
        {
            if (string.IsNullOrEmpty(identity))
                return null;
            if (GlobalObjectId.TryParse(identity, out GlobalObjectId id)
                && GlobalObjectId.GlobalObjectIdentifierToObjectSlow(id) is ObjectTriggerAnimation selected
                && IsSceneAnimation(selected) && selected.SceneIdentity == identity)
                return selected;
            // Unsaved scenes can use a generated key. It must match only one animation.
            ObjectTriggerAnimation result = null;
            foreach (ObjectTriggerAnimation animation in Resources.FindObjectsOfTypeAll<ObjectTriggerAnimation>())
                if (IsSceneAnimation(animation) && animation.SceneIdentity == identity)
                {
                    if (result != null)
                        return null;
                    result = animation;
                }
            return result;
        }

        /// <summary>Gives the selected animation a scene ID. The Eject draft still needs Apply.</summary>
        /// <param name="animation">Scene animation chosen in the picker.</param>
        /// <returns>ID to save in the draft or preset.</returns>
        internal static string Connect(ObjectTriggerAnimation animation)
        {
            string identity = animation.SceneIdentity;
            if (string.IsNullOrEmpty(identity) || GlobalObjectId.TryParse(identity, out GlobalObjectId prior)
                && GlobalObjectId.GlobalObjectIdentifierToObjectSlow(prior) != animation)
                identity = NewIdentity(animation);
            // Give copies their own IDs so the selected animation keeps the chosen ID.
            foreach (ObjectTriggerAnimation other in Resources.FindObjectsOfTypeAll<ObjectTriggerAnimation>())
                if (other != animation && IsSceneAnimation(other) && other.SceneIdentity == identity)
                    Assign(other, NewIdentity(other));
            Assign(animation, identity);
            return identity;
        }

        /// <summary>Makes an ID for an animation with no usable ID.</summary>
        /// <param name="animation">Scene component that needs an ID.</param>
        /// <returns>Unity component ID, or a generated key before the scene is saved.</returns>
        private static string NewIdentity(ObjectTriggerAnimation animation)
        {
            return string.IsNullOrEmpty(animation.gameObject.scene.path) ? Guid.NewGuid().ToString("N")
                : GlobalObjectId.GetGlobalObjectIdSlow(animation).ToString();
        }

        /// <summary>Records an animation ID on the scene component with Undo.</summary>
        /// <param name="animation">Component to update.</param>
        /// <param name="identity">ID assigned by the picker.</param>
        private static void Assign(ObjectTriggerAnimation animation, string identity)
        {
            if (animation.SceneIdentity == identity)
                return;
            Undo.RecordObject(animation, "Connect Scene Trigger Animation");
            using SerializedObject data = new SerializedObject(animation);
            data.FindProperty("sceneIdentity").stringValue = identity;
            data.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.RecordPrefabInstancePropertyModifications(animation);
            EditorSceneManager.MarkSceneDirty(animation.gameObject.scene);
        }

        /// <summary>Checks whether the picker can link to the animation.</summary>
        /// <param name="animation">Component found in the editor.</param>
        /// <returns>True for an animation in a loaded gameplay scene.</returns>
        private static bool IsSceneAnimation(ObjectTriggerAnimation animation)
        {
            return animation != null && !EditorUtility.IsPersistent(animation) && animation.gameObject.scene.IsValid()
                && animation.gameObject.scene.isLoaded && !EditorSceneManager.IsPreviewScene(animation.gameObject.scene);
        }

        #endregion
        #endregion
    }
}
