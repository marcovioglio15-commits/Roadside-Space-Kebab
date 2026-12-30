using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.TweeningStudio.Editor
{
    /// <summary>Edits the original rotation and scale keys attached to the selected point.</summary>
    internal sealed class TweenSavedPoseKeys
    {
        #region Fields

        private bool rotationTangentsExpanded;
        private bool scaleTangentsExpanded;

        #endregion

        #region Methods

        /// <summary>Shows the saved track keys for one property at the point's time.</summary>
        /// <param name="preset">Draft that owns the tracks.</param>
        /// <param name="point">Selected point with its matching rotation and scale keys.</param>
        /// <param name="property">Property whose track keys are being edited.</param>
        /// <returns>True when a saved key changed.</returns>
        internal bool Draw(TweenPreset preset, TweenEditorPoint point, TweenChannel property)
        {
            if (point.PoseKeys.Count == 0)
                return false;
            using SerializedObject serialized = new SerializedObject(preset);
            SerializedProperty tracks = serialized.FindProperty(nameof(TweenPreset.Tracks));
            bool found = false;
            foreach ((int channel, int index) in point.PoseKeys)
            {
                TweenTrack track = preset.Tracks[channel];
                if (track.Channel != property)
                    continue;
                found = true;
                DrawKey(track, index, tracks.GetArrayElementAtIndex(channel));
            }
            return found && serialized.ApplyModifiedProperties();
        }

        /// <summary>Edits the selected value and the interpolation used by its curve.</summary>
        /// <param name="track">Rotation or scale channel in view.</param>
        /// <param name="index">Key at the point's time.</param>
        /// <param name="channel">Serialized channel supplying Undo and field editing.</param>
        private void DrawKey(TweenTrack track, int index, SerializedProperty channel)
        {
            bool rotate = track.Channel == TweenChannel.Rotation;
            string space = rotate ? track.Space.ToString() : "Local";
            string mode = $"{space} · {(track.Relative ? "Relative" : "Absolute")}";
            if (rotate)
                mode += $" · {track.Rotation}";
            StudioFieldGUI.ReadOnly(track.EnabledAxes == TweenAxes.XYZ ? "Track Key" : $"Track Key ({track.EnabledAxes})", mode);
            SerializedProperty keys = channel.FindPropertyRelative(nameof(TweenTrack.Keys));
            SerializedProperty key = keys.GetArrayElementAtIndex(index);
            DrawValue(key.FindPropertyRelative(nameof(TweenKey.Value)), rotate, track.EnabledAxes, "Euler Angles (°)", "Scale");
            bool next = index + 1 < track.Keys.Length;
            if (next)
                StudioFields.Draw(key, nameof(TweenKey.Interpolation));
            bool incoming = index > 0 && track.Keys[index - 1].Interpolation == TweenInterpolation.Cubic;
            bool outgoing = next && key.FindPropertyRelative(nameof(TweenKey.Interpolation)).enumValueIndex == (int)TweenInterpolation.Cubic;
            if ((rotate && track.Rotation == TweenRotation.Quaternion) || !incoming && !outgoing)
                return;
            bool open = EditorGUILayout.Foldout(rotate ? rotationTangentsExpanded : scaleTangentsExpanded, "Tangents", true);
            if (rotate)
                rotationTangentsExpanded = open;
            else
                scaleTangentsExpanded = open;
            if (open)
            {
                if (incoming)
                    DrawValue(key.FindPropertyRelative(nameof(TweenKey.InTangent)), rotate, track.EnabledAxes, "Incoming", "Incoming");
                if (outgoing)
                    DrawValue(key.FindPropertyRelative(nameof(TweenKey.OutTangent)), rotate, track.EnabledAxes, "Outgoing", "Outgoing");
            }
        }

        /// <summary>Draws a saved angle or tangent as a number, or uses the existing scale controls.</summary>
        /// <param name="value">Serialized vector on the original key.</param>
        /// <param name="rotate">Whether the vector belongs to rotation.</param>
        /// <param name="axes">Axes the saved track animates.</param>
        /// <param name="rotationLabel">Caption for an angular value.</param>
        /// <param name="scaleLabel">Caption for a scale value.</param>
        private static void DrawValue(SerializedProperty value, bool rotate, TweenAxes axes, string rotationLabel, string scaleLabel)
        {
            if (!rotate)
            {
                StudioVectorControls.Draw(value, -5f, 5f, scaleLabel);
                return;
            }
            TweenPointFields.Coordinates(value, axes, rotationLabel);
        }

        #endregion
    }
}
