using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.TweeningStudio.Editor
{
    /// <summary>Edits the original rotation and scale keys attached to the selected point.</summary>
    internal sealed class TweenSavedPoseKeys
    {
        #region Fields

        private bool rotationExpanded = true;
        private bool scaleExpanded;
        private bool tangentsExpanded;

        #endregion

        #region Methods

        /// <summary>Shows the saved values and interpolation belonging to a point.</summary>
        /// <param name="preset">Draft that owns the tracks.</param>
        /// <param name="point">Selected point with its matching rotation and scale keys.</param>
        /// <returns>True when a saved key changed.</returns>
        internal bool Draw(TweenPreset preset, TweenEditorPoint point)
        {
            if (point.PoseKeys.Count == 0)
                return false;
            using SerializedObject serialized = new SerializedObject(preset);
            SerializedProperty tracks = serialized.FindProperty(nameof(TweenPreset.Tracks));
            foreach ((int channel, int index) in point.PoseKeys)
            {
                TweenTrack track = preset.Tracks[channel];
                bool rotate = track.Channel == TweenChannel.Rotation;
                string axes = track.Axes == TweenAxes.XYZ ? string.Empty : $" ({track.Axes})";
                GUIContent label = new GUIContent(track.Channel + axes,
                    "This key keeps its saved coordinates and interpolation. It shares the time shown for this point.");
                bool open = EditorGUILayout.Foldout(rotate ? rotationExpanded : scaleExpanded, label, true);
                if (rotate)
                    rotationExpanded = open;
                else
                    scaleExpanded = open;
                if (open)
                    DrawKey(track, index, tracks.GetArrayElementAtIndex(channel));
            }
            return serialized.ApplyModifiedProperties();
        }

        /// <summary>Edits the selected value and the interpolation used by its curve.</summary>
        /// <param name="track">Rotation or scale channel in view.</param>
        /// <param name="index">Key at the point's time.</param>
        /// <param name="channel">Serialized channel supplying Undo and field editing.</param>
        private void DrawKey(TweenTrack track, int index, SerializedProperty channel)
        {
            using EditorGUI.IndentLevelScope indent = new EditorGUI.IndentLevelScope();
            bool rotate = track.Channel == TweenChannel.Rotation;
            string space = rotate ? track.Space.ToString() : "Local";
            StudioFieldGUI.ReadOnly("Coordinates", $"{space} · {(track.Relative ? "Relative" : "Absolute")}");
            if (rotate)
                StudioFieldGUI.ReadOnly("Rotation Mode", track.Rotation.ToString());
            SerializedProperty keys = channel.FindPropertyRelative(nameof(TweenTrack.Keys));
            SerializedProperty key = keys.GetArrayElementAtIndex(index);
            float range = rotate ? 360f : 5f;
            StudioVectorControls.Draw(key.FindPropertyRelative(nameof(TweenKey.Value)), -range, range,
                rotate ? "Euler Angles (°)" : "Scale");
            bool next = index + 1 < track.Keys.Length;
            if (next)
                StudioFields.Draw(key, nameof(TweenKey.Interpolation));
            bool incoming = index > 0 && track.Keys[index - 1].Interpolation == TweenInterpolation.Cubic;
            bool outgoing = next && key.FindPropertyRelative(nameof(TweenKey.Interpolation)).enumValueIndex == (int)TweenInterpolation.Cubic;
            if ((rotate && track.Rotation == TweenRotation.Quaternion) || !incoming && !outgoing)
                return;
            tangentsExpanded = EditorGUILayout.Foldout(tangentsExpanded, "Tangents", true);
            if (tangentsExpanded)
            {
                if (incoming)
                    StudioVectorControls.Draw(key.FindPropertyRelative(nameof(TweenKey.InTangent)), -range, range, "Incoming");
                if (outgoing)
                    StudioVectorControls.Draw(key.FindPropertyRelative(nameof(TweenKey.OutTangent)), -range, range, "Outgoing");
            }
        }

        #endregion
    }
}
