using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Shows snap and setup motion for contact rules and scoop batches.</summary>
    internal static class ContactPreparationControls
    {
        #region Methods
        #region Drawing

        /// <summary>Shows only enabled snap, confirmation and transform animation branches.</summary>
        /// <param name="settings">Preparation settings for this contact.</param>
        /// <param name="sections">Window-local foldout state.</param>
        internal static void Draw(SerializedProperty settings, ObjectStudioSections sections)
        {
            if (!sections.Draw("Preparation", "Set how the contact lines up and moves before effects begin.", settings))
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
            // Browse a separate hierarchy when the contacted item is the one animated.
            HierarchyPathMenu.Draw(settings.FindPropertyRelative("Path"),
                HierarchyPathMenu.Source(settings, settings.FindPropertyRelative("AnimateOther").boolValue), false, transforms: true);
            Keyframes(settings);
        }

        /// <summary>Shows the optional lowering and return for a batch of floating stock.</summary>
        /// <param name="settings">Shared scoop animation settings.</param>
        /// <param name="sections">Window-local foldout state.</param>
        internal static void DrawScoop(SerializedProperty settings, ObjectStudioSections sections)
        {
            if (!sections.Draw("Scoop Batch Animation", "Lower the dispenser with its stock and return when the portions are ready.", settings))
                return;
            using StudioIndentScope indent = new StudioIndentScope();
            SerializedProperty motion = settings.FindPropertyRelative("Motion");
            HoverControls.Field(motion, "Animate", "Animate Batch");
            if (!motion.FindPropertyRelative("Animate").boolValue)
                return;
            HoverControls.Field(settings, "ReadyFlags");
            Keyframes(motion, batch: true);
        }

        /// <summary>Shows pose, timing and rotation fields used by preparation or batch motion.</summary>
        /// <param name="settings">Serialized preparation keyframes.</param>
        /// <param name="batch">True to always show return settings for a scoop batch.</param>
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

        /// <summary>Shows the position, rotation and scale of an open pose foldout.</summary>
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

        /// <summary>Checks whether the modifier needs confirmation targeting.</summary>
        /// <param name="settings">Modifier settings with all assigned rules.</param>
        /// <returns>True when at least one assigned definition requires confirmation.</returns>
        internal static bool RequiresInput(SerializedProperty settings)
        {
            return settings.boxedValue is ContactModificationSettings configuration && configuration.RequiresInput;
        }

        #endregion
        #endregion
    }
}
