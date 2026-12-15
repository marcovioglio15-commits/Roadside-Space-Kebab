using System;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Edits the scoop path and selects where the container receives its contents.</summary>
    internal static class ScoopAnimationControls
    {
        #region Methods

        #region Drawing

        /// <summary>Shows the approach, keyframes, fill point and return settings used by the selected mode.</summary>
        /// <param name="settings">Scoop animation in the draft.</param>
        internal static void Draw(SerializedProperty settings)
        {
            HoverControls.Field(settings, "Enabled", "Animate Scoop");
            if (!settings.FindPropertyRelative("Enabled").boolValue)
                return;
            HoverControls.Field(settings, "Mode", "Animation Mode");
            bool relative = settings.FindPropertyRelative("Mode").enumValueIndex == (int)ScoopAnimationMode.RelativeChain;
            SerializedProperty frames = settings.FindPropertyRelative("Keyframes");
            SerializedProperty approach = settings.FindPropertyRelative("Approach");
            bool resize = relative && approach.FindPropertyRelative("Resize").boolValue;
            if (relative)
            {
                approach.isExpanded = EditorGUILayout.Foldout(approach.isExpanded, new GUIContent("Dispenser Approach", approach.tooltip), true);
                if (approach.isExpanded)
                    using (new StudioIndentScope())
                        Frame(approach, false, false);
            }
            // Each keyframe sets the travel time from the previous pose.
            for (int index = 0; index < frames.arraySize; index++)
            {
                SerializedProperty frame = frames.GetArrayElementAtIndex(index);
                resize |= frame.FindPropertyRelative("Resize").boolValue;
                string name = frame.FindPropertyRelative("Name").stringValue;
                if (StudioArrayGUI.Header(frames, index, new GUIContent(name, frames.tooltip)))
                    break;
                if (!frame.isExpanded)
                    continue;
                using StudioIndentScope indent = new StudioIndentScope();
                Frame(frame, !relative, true);
            }
            StudioArrayGUI.Add(frames, "Add Keyframe", () => new ScoopKeyframe { Id = Guid.NewGuid().ToString("N"), Name = "Keyframe " + (frames.arraySize + 1) });
            if (resize)
                HierarchyPathMenu.Draw(settings.FindPropertyRelative("VisualPath"), HierarchyPathMenu.Source(settings), false, transforms: true);
            FillMarker(settings.FindPropertyRelative("FillAfter"), frames, relative ? approach : null);
            HoverControls.Field(settings, "ReturnToStart", "Animate Return to Grab");
            if (settings.FindPropertyRelative("ReturnToStart").boolValue)
                HoverControls.Field(settings, "ReturnDuration");
            HoverControls.Field(settings, "ObstacleMargin");
        }

        /// <summary>Draws position, rotation, travel and scale for the approach or a keyframe.</summary>
        /// <param name="frame">Pose and timing fields to edit.</param>
        /// <param name="reference">True when the pose can choose a reference point.</param>
        /// <param name="named">True for keyframes that can be renamed.</param>
        private static void Frame(SerializedProperty frame, bool reference, bool named)
        {
            if (named)
                HoverControls.Field(frame, "Name");
            if (Group(frame.FindPropertyRelative("Position"), "Position Settings"))
                using (new StudioIndentScope())
                {
                    if (reference)
                        HoverControls.Field(frame, "Space", "Position Reference");
                    StudioVectorControls.Draw(frame.FindPropertyRelative("Position"), caption: reference ? "Position Offset" : named ? "Previous Target Offset" : "Supply Offset");
                }
            if (Group(frame.FindPropertyRelative("Rotation"), "Rotation Settings"))
                using (new StudioIndentScope())
                {
                    HoverControls.Field(frame, "Rotate");
                    if (frame.FindPropertyRelative("Rotate").boolValue)
                        StudioVectorControls.Draw(frame.FindPropertyRelative("Rotation"), -180f, 180f, "Rotation Offset");
                }
            if (Group(frame.FindPropertyRelative("Duration"), "Travel Settings"))
                using (new StudioIndentScope())
                {
                    HoverControls.Field(frame, "Duration");
                    HoverControls.Field(frame, "Easing");
                }
            if (Group(frame.FindPropertyRelative("Scale"), "Scale Settings"))
                using (new StudioIndentScope())
                {
                    HoverControls.Field(frame, "Resize");
                    if (frame.FindPropertyRelative("Resize").boolValue)
                        StudioVectorControls.Draw(frame.FindPropertyRelative("Scale"), 0.01f, 5f);
                }
        }

        /// <summary>Draws a pose foldout and saves whether it is open.</summary>
        /// <param name="property">Field that stores the foldout state.</param>
        /// <param name="label">Heading for the field group.</param>
        /// <returns>True while this subsection is open.</returns>
        private static bool Group(SerializedProperty property, string label)
        {
            property.isExpanded = EditorGUILayout.Foldout(property.isExpanded, new GUIContent(label, property.tooltip), true);
            return property.isExpanded;
        }

        /// <summary>Lets the user pick the pose at which the scoop fills the container.</summary>
        /// <param name="marker">ID of the pose after which the fill happens.</param>
        /// <param name="frames">Current keyframe sequence.</param>
        /// <param name="approach">First pose in Relative Chain, or null in Reference Poses.</param>
        private static void FillMarker(SerializedProperty marker, SerializedProperty frames, SerializedProperty approach)
        {
            int offset = approach != null ? 2 : 1;
            string[] labels = new string[frames.arraySize + offset];
            labels[0] = "End of sequence";
            if (approach != null)
                labels[1] = "Dispenser Approach";
            int selected = approach != null && marker.stringValue == approach.FindPropertyRelative("Id").stringValue ? 1 : 0;
            // Show frame names and save the ID so reordering or renaming keeps the fill point.
            for (int index = 0; index < frames.arraySize; index++)
            {
                SerializedProperty frame = frames.GetArrayElementAtIndex(index);
                labels[index + offset] = frame.FindPropertyRelative("Name").stringValue;
                if (frame.FindPropertyRelative("Id").stringValue == marker.stringValue)
                    selected = index + offset;
            }
            EditorGUI.BeginChangeCheck();
            selected = StudioFieldGUI.Popup(new GUIContent("Apply Fill After", marker.tooltip), selected, labels);
            if (EditorGUI.EndChangeCheck() && selected >= 0)
                marker.stringValue = selected == 0 ? string.Empty : selected < offset ? approach.FindPropertyRelative("Id").stringValue
                    : frames.GetArrayElementAtIndex(selected - offset).FindPropertyRelative("Id").stringValue;
        }

        #endregion

        #endregion
    }
}
