using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Draws keyframes for Day Flow paths and character tracks.</summary>
    internal static class SpawnFlowKeyframeControls
    {
        #region Methods
        #region Sections

        /// <summary>Draws a foldout and saves whether it is open.</summary>
        /// <param name="property">Settings that own the foldout.</param>
        /// <param name="label">Name of the section in the tool.</param>
        /// <returns>True if the foldout is open.</returns>
        internal static bool Section(SerializedProperty property, string label)
        {
            property.isExpanded = StudioArrayGUI.Foldout(property, new GUIContent(label, property.tooltip));
            return property.isExpanded;
        }

        /// <summary>Shows pose space and keyframes when the travel path is enabled.</summary>
        /// <param name="animation">Walk-in or walk-out settings.</param>
        /// <param name="label">Name of the path in the tool.</param>
        internal static void Path(SerializedProperty animation, string label)
        {
            if (!Section(animation, label))
                return;
            using StudioIndentScope indent = new StudioIndentScope();
            HoverControls.Field(animation, "Enabled");
            if (!animation.FindPropertyRelative("Enabled").boolValue)
                return;
            HoverControls.Field(animation, "Space", "Key Space");
            Frames(animation, false);
        }

        #endregion
        #region Keyframes

        /// <summary>Shows sliders for each pose and fields for its timing and rotation.</summary>
        /// <param name="animation">Path or track being edited.</param>
        /// <param name="offsets">True to label the poses as local offsets and scale multipliers.</param>
        private static void Frames(SerializedProperty animation, bool offsets)
        {
            HoverControls.Field(animation, "Tween");
            if (animation.FindPropertyRelative("Tween").objectReferenceValue != null)
                return;
            HoverControls.Field(animation, "Interpolation");
            SerializedProperty frames = animation.FindPropertyRelative("Keyframes");
            // Stop drawing old entries after a keyframe moves or is removed.
            for (int index = 0; index < frames.arraySize; index++)
            {
                if (StudioArrayGUI.Header(frames, index, new GUIContent("Keyframe " + (index + 1), frames.tooltip)))
                    break;
                SerializedProperty frame = frames.GetArrayElementAtIndex(index);
                if (!frame.isExpanded)
                    continue;
                using StudioIndentScope indent = new StudioIndentScope();
                SerializedProperty pose = frame.FindPropertyRelative("Pose");
                StudioVectorControls.Draw(pose.FindPropertyRelative("Position"), offsets ? -2f : -20f, offsets ? 2f : 20f,
                    offsets ? "Position Offset" : "Position");
                StudioVectorControls.Draw(pose.FindPropertyRelative("Rotation"), -360f, 360f, offsets ? "Rotation Offset" : "Rotation");
                StudioVectorControls.Draw(pose.FindPropertyRelative("Scale"), 0.01f, 3f, offsets ? "Scale Multiplier" : "Scale");
                HoverControls.Field(frame, "Delay");
                HoverControls.Field(frame, "Duration");
                HoverControls.Field(frame, "Direction");
            }
            StudioArrayGUI.Add(frames, "Add Keyframe", () => new SpawnFlowKeyframe());
        }

        /// <summary>Shows the target and keyframes for each track in this role.</summary>
        /// <param name="role">Animation role using transform keyframes.</param>
        /// <param name="prefab">Visitor prefab that supplies the track targets.</param>
        /// <param name="looping">True if tracks can loop on their own.</param>
        internal static void Tracks(SerializedProperty role, GameObject prefab, bool looping)
        {
            SerializedProperty tracks = role.FindPropertyRelative("Tracks");
            for (int index = 0; index < tracks.arraySize; index++)
            {
                SerializedProperty track = tracks.GetArrayElementAtIndex(index);
                Transform selected = track.FindPropertyRelative("Target").objectReferenceValue as Transform;
                if (StudioArrayGUI.Header(tracks, index,
                    new GUIContent("Track " + (index + 1) + " · " + (selected != null ? selected.name : "Root"), tracks.tooltip)))
                    break;
                if (!track.isExpanded)
                    continue;
                using StudioIndentScope indent = new StudioIndentScope();
                Target(track.FindPropertyRelative("Target"), prefab);
                if (looping)
                    HoverControls.Field(track, "IndependentLoop");
                Frames(track.FindPropertyRelative("Animation"), true);
            }
            StudioArrayGUI.Add(tracks, "Add Transform Track", () => new SpawnFlowTransformTrack());
        }

        #endregion
        #region Targets

        /// <summary>Lets a track pick the prefab root or one of its child transforms.</summary>
        /// <param name="property">Saved child reference. An empty value selects the root.</param>
        /// <param name="prefab">Prefab whose transforms appear in the menu.</param>
        private static void Target(SerializedProperty property, GameObject prefab)
        {
            Transform current = property.objectReferenceValue as Transform;
            using StudioFieldLayout field = new StudioFieldLayout(new GUIContent("Target", property.tooltip));
            Rect rect = field.ValueRect(field.GetRect(EditorGUIUtility.singleLineHeight));
            if (!GUI.Button(rect, current != null ? current.name : "Root", EditorStyles.popup))
                return;
            GenericMenu menu = new GenericMenu();
            menu.AddItem(new GUIContent("Root"), current == null || prefab != null && current == prefab.transform,
                StudioFieldMenu.DelayedEdit(property, field => field.objectReferenceValue = null));
            // List children on demand. The index distinguishes entries with the same path.
            if (prefab != null)
            {
                Transform[] candidates = prefab.GetComponentsInChildren<Transform>(true);
                for (int index = 1; index < candidates.Length; index++)
                {
                    Transform selected = candidates[index];
                    string label = AnimationUtility.CalculateTransformPath(selected, prefab.transform);
                    menu.AddItem(new GUIContent("Children/" + label + " [" + index + "]"), current == selected,
                        StudioFieldMenu.DelayedEdit(property, field => field.objectReferenceValue = selected));
                }
            }
            menu.DropDown(rect);
        }

        #endregion
        #endregion
    }
}
