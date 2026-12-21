using System;
using CatOnASkateboard.PlayerStudio;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Plays parallel transform tracks on top of a visitor's path and Animator pose.</summary>
    internal sealed class SpawnFlowTransformRun
    {
        #region State

        private readonly Track[] tracks;
        private readonly float duration;
        private float elapsed;
        private bool looping;

        #endregion

        #region Properties

        /// <summary>True when a one-shot role has finished its longest track.</summary>
        internal bool Finished => !looping && elapsed >= duration;

        #endregion

        #region Methods
        #region Lifecycle

        /// <summary>Links each track to its transform on the visitor and sets its loop time.</summary>
        /// <param name="settings">Parallel tracks for one role.</param>
        /// <param name="original">Prefab transforms in hierarchy order.</param>
        /// <param name="generated">Matching transforms on the visitor before enable.</param>
        internal SpawnFlowTransformRun(SpawnFlowTransformTrack[] settings, Transform[] original, Transform[] generated)
        {
            // Tracks that share a loop wait for the longest track before restarting.
            foreach (SpawnFlowTransformTrack track in settings)
                duration = Mathf.Max(duration, SpawnFlowPathSampling.Duration(track.Animation));
            tracks = new Track[settings.Length];
            for (int index = 0; index < tracks.Length; index++)
            {
                int target = settings[index].Target != null ? Array.IndexOf(original, settings[index].Target) : 0;
                tracks[index] = new Track(target >= 0 && target < generated.Length ? generated[target] : null, settings[index].Animation,
                    settings[index].IndependentLoop ? SpawnFlowPathSampling.Duration(settings[index].Animation) : duration);
            }
        }

        /// <summary>Removes the old offsets and restarts the role's tracks from their base pose.</summary>
        /// <param name="repeat">True to loop until another role takes over.</param>
        internal void Begin(bool repeat)
        {
            Restore();
            elapsed = 0f;
            looping = repeat;
            foreach (Track track in tracks)
                track.Begin();
        }

        /// <summary>Removes the last offsets before the path or Animator updates the base pose.</summary>
        internal void Restore()
        {
            // Each track restores local values, so parent and child order does not matter here.
            foreach (Track track in tracks)
                track.Restore();
        }

        #endregion
        #region Playback

        /// <summary>Advances each track by the frame's game time.</summary>
        /// <param name="delta">Seconds of game time since the last sample.</param>
        internal void Tick(float delta)
        {
            // A one-shot role holds its last pose after it finishes.
            if (Finished)
                return;
            // Skip full loops after a long frame and keep only the time in the current loop.
            elapsed += delta;
            if (looping && duration > 0f && elapsed >= duration)
                elapsed %= duration;
            foreach (Track track in tracks)
                track.Tick(delta, looping);
        }

        /// <summary>Applies the track offsets in LateUpdate after Unity evaluates the Animator.</summary>
        internal void Apply()
        {
            foreach (Track track in tracks)
                track.Apply();
        }

        #endregion
        #endregion

        /// <summary>Stores one target, its playback and the last offset to remove.</summary>
        private sealed class Track
        {
            #region State

            private readonly Transform target;
            private readonly SpawnFlowAnimation animation;
            private readonly SpawnFlowPosePlayback playback = new SpawnFlowPosePlayback();
            private readonly float cycle;
            private float elapsed;
            private Vector3 translation;
            private Quaternion rotation;
            private Vector3 scale;
            private bool applied;

            #endregion

            #region Methods
            #region Playback

            /// <summary>Sets up one track after finding its target transform.</summary>
            /// <param name="target">Visitor root or child that receives the motion.</param>
            /// <param name="animation">Path containing the local offsets.</param>
            /// <param name="cycle">Loop time in seconds. Zero holds an immediate pose.</param>
            internal Track(Transform target, SpawnFlowAnimation animation, float cycle)
            {
                this.target = target;
                this.animation = animation;
                this.cycle = cycle;
            }

            /// <summary>Restarts playback from the unmodified local pose.</summary>
            internal void Begin()
            {
                elapsed = 0f;
                playback.Begin(animation, PlayerToolPose.Identity);
            }

            /// <summary>Steps this track and skips any full loops elapsed since the last sample.</summary>
            /// <param name="delta">Seconds of game time to advance.</param>
            /// <param name="repeat">True if the current role loops.</param>
            internal void Tick(float delta, bool repeat)
            {
                // A zero-length track holds its pose and never restarts.
                elapsed += delta;
                if (repeat && cycle > 0f && elapsed >= cycle)
                {
                    elapsed %= cycle;
                    playback.Begin(animation, PlayerToolPose.Identity);
                    delta = elapsed;
                }
                playback.Tick(delta);
            }

            /// <summary>Adds the current sample to the target's local transform.</summary>
            internal void Apply()
            {
                if (target == null || applied)
                    return;
                PlayerToolPose pose = playback.Pose;
                translation = target.localRotation * pose.Position;
                rotation = Quaternion.Euler(pose.Rotation);
                scale = pose.Scale;
                target.SetLocalPositionAndRotation(target.localPosition + translation, target.localRotation * rotation);
                target.localScale = Vector3.Scale(target.localScale, scale);
                applied = true;
            }

            /// <summary>Takes off the previous track offset while keeping the visitor's underlying pose.</summary>
            internal void Restore()
            {
                // Reverse only the changes this track wrote last frame.
                if (!applied)
                    return;
                if (target != null)
                {
                    target.SetLocalPositionAndRotation(target.localPosition - translation, target.localRotation * Quaternion.Inverse(rotation));
                    target.localScale = new Vector3(target.localScale.x / scale.x, target.localScale.y / scale.y, target.localScale.z / scale.z);
                }
                applied = false;
            }

            #endregion
            #endregion
        }
    }
}
