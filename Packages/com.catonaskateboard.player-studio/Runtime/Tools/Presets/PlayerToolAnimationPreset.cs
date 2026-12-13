using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Stores a tool pose and turn direction at one point in an animation.</summary>
    [Serializable]
    public sealed class PlayerToolKey
    {
        #region Fields

        [Header("Key")]
        [Tooltip("Seconds from the start of playback. Each key must be later than the previous one.")]
        [Range(0f, 10f)]
        public float Time;
        [Tooltip("Pose reached at this time, in the track's coordinate space.")]
        public PlayerToolPose Pose = PlayerToolPose.Identity;
        [Tooltip("Turn direction into this key. Clockwise uses negative angles and Counter Clockwise uses positive angles.")]
        public TransformRotationDirection RotationDirection;

        #endregion
    }

    /// <summary>Animates one transform under the tool hierarchy or idle arm.</summary>
    [Serializable]
    public sealed class PlayerToolTrack
    {
        #region Fields

        [Header("Track")]
        [Tooltip("Target path from Tools Hierarchy Root, or from the arm for idle. Leave empty to use that root.")]
        public string Path = string.Empty;
        [Tooltip("Use parent-relative or world position and rotation. Scale stays local.")]
        public PlayerToolSpace Space;
        [Tooltip("Apply keys as offsets from the pose at the start of playback.")]
        public bool RelativeToStart;
        [Tooltip("Keys in time order. The first key starts from the object's current pose.")]
        public PlayerToolKey[] Keys = Array.Empty<PlayerToolKey>();

        #endregion

        #region Methods

        #region Sampling

        /// <summary>Samples the track from its captured starting pose through the last key.</summary>
        /// <param name="time">Elapsed animation time.</param>
        /// <param name="initial">Pose captured when this transition began.</param>
        /// <returns>Pose at the requested time, or the final pose after the last key.</returns>
        public PlayerToolPose Sample(float time, PlayerToolPose initial)
        {
            float previous = 0f;
            foreach (PlayerToolKey key in Keys)
            {
                if (key == null || !float.IsFinite(key.Time) || !key.Pose.IsValid())
                    return initial;
                // Ease from the previous key to the next one.
                if (time < key.Time)
                    return PlayerToolPose.Interpolate(initial, key.Pose, Mathf.SmoothStep(0f, 1f, (time - previous) / (key.Time - previous)), key.RotationDirection);
                previous = key.Time;
                initial = key.Pose;
            }
            return initial;
        }

        #endregion

        #endregion
    }

    /// <summary>Stores reusable clips for switching, idle, use, and reload.</summary>
    [CreateAssetMenu(fileName = "Tool Animation", menuName = "Player Studio/Tool Animation Preset")]
    public sealed class PlayerToolAnimationPreset : ScriptableObject
    {
        #region Fields

        [Header("Animation")]
        [Tooltip("Clip length in seconds. All keys must fit within it.")]
        [Range(0.01f, 10f)]
        public float Duration = 0.3f;
        [Tooltip("Animation tracks, with one track for each target transform.")]
        public PlayerToolTrack[] Tracks = Array.Empty<PlayerToolTrack>();

        #endregion

        #region Methods

        #region Validation

        /// <summary>Reports invalid tracks or times after an Inspector edit.</summary>
        private void OnValidate()
        {
            if (!TryValidate(out string warning))
                Debug.LogWarning(warning, this);
        }

        /// <summary>Checks duration, track paths, and the order and values of the keys.</summary>
        /// <param name="warning">Explains an invalid duration, track, or key.</param>
        /// <returns>True when the clip can be bound and sampled.</returns>
        public bool TryValidate(out string warning)
        {
            warning = "Use a positive animation duration and unique tracks with ordered, finite keys inside that duration.";
            if (!float.IsFinite(Duration) || Duration <= 0f || Tracks == null)
                return false;
            HashSet<string> paths = new HashSet<string>(StringComparer.Ordinal);
            // Require one track per path so tracks cannot overwrite each other's poses.
            foreach (PlayerToolTrack track in Tracks)
            {
                if (track == null || track.Path == null || !paths.Add(track.Path) || track.Keys == null
                    || track.Space is not (PlayerToolSpace.Local or PlayerToolSpace.World))
                    return false;
                float previous = -1f;
                foreach (PlayerToolKey key in track.Keys)
                {
                    if (key == null || !float.IsFinite(key.Time) || key.Time < 0f || key.Time <= previous
                        || key.Time > Duration || !key.Pose.IsValid() || !TransformRotation.IsValid(key.RotationDirection))
                        return false;
                    previous = key.Time;
                }
            }
            warning = string.Empty;
            return true;
        }

        #endregion

        #endregion
    }
}
