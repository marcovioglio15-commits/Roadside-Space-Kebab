using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Edits the preparation sequence inside each reusable contact definition.</summary>
    internal static class ContactPreparationControls
    {
        #region Methods
        #region Drawing

        /// <summary>Shows only enabled snap, confirmation and transform animation branches.</summary>
        /// <param name="settings">Serialized preparation payload.</param>
        /// <param name="sections">Window-local foldout state.</param>
        internal static void Draw(SerializedProperty settings, ObjectStudioSections sections)
        {
            if (!sections.Draw("Preparation", "Snap the contact item, optionally confirm, then animate before applying effects.", settings))
                return;
            using StudioIndentScope indent = new StudioIndentScope();
            HoverControls.Field(settings, "Snap");
            if (settings.FindPropertyRelative("Snap").boolValue)
            {
                HoverControls.Field(settings, "SnapSpace");
                HoverControls.Field(settings, "Position");
                HoverControls.Field(settings, "Rotation");
                HoverControls.Field(settings, "Instant");
                if (!settings.FindPropertyRelative("Instant").boolValue)
                    HoverControls.Field(settings, "Duration");
                HoverControls.Field(settings, "RequireInput");
            }
            HoverControls.Field(settings, "Animate");
            if (!settings.FindPropertyRelative("Animate").boolValue)
                return;
            HoverControls.Field(settings, "AnimateOther");
            HoverControls.Field(settings, "AnimationSpace");
            // Counterpart paths use an explicit sample instead of borrowing the modifying object's hierarchy.
            HierarchyPathMenu.Draw(settings.FindPropertyRelative("Path"),
                HierarchyPathMenu.Source(settings, settings.FindPropertyRelative("AnimateOther").boolValue), false, transforms: true);
            Keyframes(settings);
        }

        /// <summary>Shows batch keyframes only for owners with floating stock.</summary>
        /// <param name="settings">Shared scoop animation settings.</param>
        /// <param name="sections">Window-local foldout state.</param>
        internal static void DrawScoop(SerializedProperty settings, ObjectStudioSections sections)
        {
            if (!sections.Draw("Scoop Batch Animation", "Lower floating portions with the dispenser and keep them at the lowered pose on return.", settings))
                return;
            using StudioIndentScope indent = new StudioIndentScope();
            SerializedProperty motion = settings.FindPropertyRelative("Motion");
            HoverControls.Field(motion, "Animate", "Animate Batch");
            if (!motion.FindPropertyRelative("Animate").boolValue)
                return;
            HoverControls.Field(settings, "ReadyFlags");
            Keyframes(motion, batch: true);
        }

        /// <summary>Shares the transform keys and easing durations with preparation and batch controls.</summary>
        /// <param name="settings">Serialized preparation keyframes.</param>
        /// <param name="batch">A scoop batch always returns to its first pose.</param>
        private static void Keyframes(SerializedProperty settings, bool batch = false)
        {
            Pose(settings.FindPropertyRelative("StateA"));
            Pose(settings.FindPropertyRelative("StateB"));
            HoverControls.Field(settings, "AnimationDuration");
            HoverControls.Field(settings, "ForwardRotation");
            if (!batch)
            {
                HoverControls.Field(settings, "Return");
                if (!settings.FindPropertyRelative("Return").boolValue)
                    return;
            }
            HoverControls.Field(settings, "ReturnDuration");
            HoverControls.Field(settings, "ReturnRotation");
        }

        /// <summary>Draws slider-assisted position, rotation and scale for one contact keyframe.</summary>
        /// <param name="pose">Serialized transform pose.</param>
        private static void Pose(SerializedProperty pose)
        {
            pose.isExpanded = StudioArrayGUI.Foldout(pose, new GUIContent(pose.displayName, ObjectFieldText.Tooltip(pose)));
            if (!pose.isExpanded)
                return;
            using StudioIndentScope indent = new StudioIndentScope();
            HoverControls.Field(pose, "Position");
            HoverControls.Field(pose, "Rotation");
            HoverControls.Field(pose, "Scale");
        }

        /// <summary>Checks shared definitions before offering the component's confirmation targeting.</summary>
        /// <param name="settings">Serialized modification list.</param>
        /// <returns>True when at least one assigned definition requires confirmation.</returns>
        internal static bool RequiresInput(SerializedProperty settings)
        {
            return settings.boxedValue is ContactModificationSettings configuration && configuration.RequiresInput;
        }

        #endregion
        #endregion
    }
}
