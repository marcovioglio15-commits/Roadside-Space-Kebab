using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Chooses an Animator state, transform keys or no animation for a character role.</summary>
    public enum SpawnFlowAnimationMode { Animator, TransformKeyframes, None }

    /// <summary>Moves one prefab branch relative to its starting pose while the visitor runs its path.</summary>
    [Serializable]
    public sealed class SpawnFlowTransformTrack
    {
        #region Fields

        [Header("Transform Track")]
        [Tooltip("Transform to animate on the visitor prefab. Leave empty to use its root.")]
        public Transform Target;
        [Tooltip("Let this track loop at its own speed in Idle, Walk or Talk. Turn off to loop with the longest track.")]
        public bool IndependentLoop;
        [Tooltip("Poses relative to the starting transform. Zero position and rotation with scale one restore the starting pose.")]
        public SpawnFlowAnimation Animation = new SpawnFlowAnimation { Enabled = true };

        #endregion

        #region Methods
        #region Validation

        /// <summary>Checks that each parallel track has one unique target and a usable path.</summary>
        /// <param name="tracks">Tracks for one character animation role.</param>
        /// <param name="prefab">Visitor prefab that owns the target transforms.</param>
        /// <param name="looping">True for a role that needs a loop longer than zero.</param>
        /// <param name="warning">First missing or invalid target, path or duration.</param>
        /// <returns>True if the tracks can play together in this role.</returns>
        internal static bool TryValidate(SpawnFlowTransformTrack[] tracks, GameObject prefab, bool looping, out string warning)
        {
            warning = "Add a transform track with keyframes on this visitor prefab.";
            if (prefab == null || tracks == null || tracks.Length == 0)
                return false;
            float duration = 0f;
            for (int index = 0; index < tracks.Length; index++)
            {
                SpawnFlowTransformTrack track = tracks[index];
                warning = "Each track needs a target on this prefab and an enabled Relative animation.";
                if (track == null || track.Target != null && !track.Target.IsChildOf(prefab.transform)
                    || track.Animation == null || !track.Animation.Enabled || track.Animation.Space != SpawnFlowSpace.Relative)
                    return false;
                if (!track.Animation.TryValidate(out warning))
                    return false;
                // An empty target and the root transform refer to the same branch.
                for (int previous = 0; previous < index; previous++)
                    if ((tracks[previous].Target != null ? tracks[previous].Target : prefab.transform)
                        == (track.Target != null ? track.Target : prefab.transform))
                    {
                        warning = "Use each transform only once within an animation role.";
                        return false;
                    }
                duration = Mathf.Max(duration, SpawnFlowPathSampling.Duration(track.Animation));
            }
            warning = "Use finite total track durations and a positive duration for looping animations.";
            if (!float.IsFinite(duration) || looping && duration <= 0f)
                return false;
            warning = string.Empty;
            return true;
        }

        #endregion
        #endregion
    }
}
