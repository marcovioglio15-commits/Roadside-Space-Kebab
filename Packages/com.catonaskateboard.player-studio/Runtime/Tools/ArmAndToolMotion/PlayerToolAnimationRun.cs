using System;
using System.Collections.Generic;
using CatOnASkateboard.TweeningStudio;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Binds tool animation tracks and samples their poses for idle, switch, use, or reload.</summary>
    internal sealed class PlayerToolAnimationRun
    {
        #region State

        private readonly PlayerToolAnimationPreset preset;
        private readonly Transform[] targets;
        private readonly PlayerToolPose[] initial;
        private readonly PlayerToolPose[] restore;
        private readonly int[] order;
        private readonly TweenPlayback tween;
        private readonly bool tweenBindingValid;
        private bool captured;

        #endregion

        #region Properties

        /// <summary>Duration of the optional animation.</summary>
        internal float Duration => preset != null ? preset.PlaybackDuration : 0f;

        #endregion

        #region Methods

        #region Binding

        /// <summary>Finds each track target when the tool is prepared and sorts them by depth.</summary>
        /// <param name="source">Optional animation asset.</param>
        /// <param name="model">Visual model supplying child transforms.</param>
        internal PlayerToolAnimationRun(PlayerToolAnimationPreset source, Transform model)
        {
            preset = source;
            if (source != null && source.Tween != null)
            {
                List<Transform> moved = new List<Transform>();
                tweenBindingValid = TweenPlayback.TryBind(source.Tween, slot =>
                {
                    Transform target = PlayerHierarchy.Resolve(model, source.TweenPath(slot));
                    if (target != null && !moved.Contains(target))
                        moved.Add(target);
                    return target;
                }, out tween, out _);
                targets = moved.ToArray();
                return;
            }
            targets = source != null ? new Transform[source.Tracks.Length] : Array.Empty<Transform>();
            initial = new PlayerToolPose[targets.Length];
            restore = new PlayerToolPose[targets.Length];
            order = new int[targets.Length];
            for (int index = 0; index < targets.Length; index++)
            {
                targets[index] = PlayerHierarchy.Resolve(model, source.Tracks[index].Path);
                order[index] = index;
            }
            // Move parents first so world-space tracks can set the final child pose.
            Array.Sort(order, CompareDepth);
        }

        /// <summary>Checks track bindings and records the transforms the runtime will restore.</summary>
        /// <param name="moved">Unique transforms whose original poses must be available.</param>
        /// <param name="player">Player root, which must never be animated by Tools.</param>
        /// <returns>True when every animated child exists outside the player root.</returns>
        internal bool CollectTargets(HashSet<Transform> moved, Transform player)
        {
            if (preset != null && preset.Tween != null && !tweenBindingValid)
                return false;
            foreach (Transform target in targets)
            {
                if (target == null || target == player)
                    return false;
                moved.Add(target);
            }
            return true;
        }

        #endregion

        #region Playback

        /// <summary>Saves the starting and restore poses when a track begins.</summary>
        internal void Begin()
        {
            if (tween != null)
            {
                tween.Capture();
                return;
            }
            if (order == null)
                return;
            // Read in track space for sampling and in local space for cleanup.
            for (int index = 0; index < targets.Length; index++)
                if (targets[index] != null)
                {
                    initial[index] = PlayerToolPose.Read(targets[index], preset.Tracks[index].Space);
                    restore[index] = PlayerToolPose.Read(targets[index]);
                }
            captured = true;
        }

        /// <summary>Applies each track at the current animation time.</summary>
        /// <param name="time">Seconds since this animation began.</param>
        internal void Sample(float time)
        {
            if (tween != null)
            {
                tween.Sample(time);
                return;
            }
            if (order == null)
                return;
            foreach (int index in order)
                if (targets[index] != null)
                {
                    PlayerToolTrack track = preset.Tracks[index];
                    PlayerToolPose pose = track.Sample(time, track.RelativeToStart ? PlayerToolPose.Identity : initial[index]);
                    if (track.RelativeToStart)
                    {
                        // Relative tracks add motion to the captured pose.
                        pose.Position += initial[index].Position;
                        pose.Rotation = (Quaternion.Euler(initial[index].Rotation) * Quaternion.Euler(pose.Rotation)).eulerAngles;
                        pose.Scale = Vector3.Scale(initial[index].Scale, pose.Scale);
                    }
                    pose.Apply(targets[index], track.Space);
                }
        }

        /// <summary>Puts back the local poses recorded before this animation.</summary>
        internal void Restore()
        {
            if (tween != null)
            {
                tween.Stop(TweenStop.Restore);
                return;
            }
            if (!captured)
                return;
            for (int index = 0; index < targets.Length; index++)
                if (targets[index] != null)
                    restore[index].Apply(targets[index]);
            captured = false;
        }

        /// <summary>Sorts track targets so parents are applied before their children.</summary>
        /// <param name="left">First track index.</param>
        /// <param name="right">Second track index.</param>
        /// <returns>Parent tracks before descendants, retaining order at equal depth.</returns>
        private int CompareDepth(int left, int right)
        {
            int comparison = Depth(targets[left]).CompareTo(Depth(targets[right]));
            return comparison != 0 ? comparison : left.CompareTo(right);
        }

        /// <summary>Counts a target's parents for playback order.</summary>
        /// <param name="target">Optional bound transform.</param>
        /// <returns>Number of ancestors in the hierarchy.</returns>
        private static int Depth(Transform target)
        {
            int depth = 0;
            for (Transform parent = target != null ? target.parent : null; parent != null; parent = parent.parent)
                depth++;
            return depth;
        }

        #endregion

        #endregion
    }
}
