using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.TweeningStudio
{
    /// <summary>Owns resolved bindings, start poses and playback time for one run.</summary>
    public sealed class TweenPlayback
    {
        #region State

        private readonly TweenBinding[] bindings;
        private readonly TweenClock clock;
        private readonly TweenLoop loop;
        private double elapsed;
        private bool reverse;
        private bool captured;

        #endregion

        #region Properties

        /// <summary>Run length captured when its bindings were built.</summary>
        public float Duration { get; }
        /// <summary>Actual sample time within the preset's duration.</summary>
        public float Time { get; private set; }

        #endregion

        #region Methods

        /// <summary>Keeps the resolved targets and evaluator data together.</summary>
        /// <param name="preset">Validated playback defaults.</param>
        /// <param name="bindings">Frozen tracks grouped and sorted by target depth.</param>
        private TweenPlayback(TweenPreset preset, TweenBinding[] bindings)
        {
            this.bindings = bindings;
            Duration = preset.Duration;
            clock = preset.Clock;
            loop = preset.Loop;
        }

        /// <summary>Validates the whole preset and resolves its bindings before any pose is changed.</summary>
        /// <param name="preset">Animation to bind.</param>
        /// <param name="resolve">Resolves each slot to an owned transform.</param>
        /// <param name="playback">Run ready to capture a starting pose.</param>
        /// <param name="warning">Reason the preset or binding could not be used.</param>
        /// <returns>True when all tracks can be applied together.</returns>
        public static bool TryBind(TweenPreset preset, Func<string, Transform> resolve, out TweenPlayback playback, out string warning)
        {
            playback = null;
            warning = "Assign a tween preset and its targets.";
            if (preset == null || resolve == null || !preset.TryValidate(out warning))
                return false;
            Dictionary<string, Transform> targets = new Dictionary<string, Transform>(StringComparer.Ordinal);
            Dictionary<(Transform Target, TweenChannel Channel), TweenBinding> groups =
                new Dictionary<(Transform Target, TweenChannel Channel), TweenBinding>();
            foreach (TweenTrack track in preset.Tracks)
            {
                if (!targets.TryGetValue(track.Slot, out Transform target))
                {
                    target = resolve(track.Slot);
                    targets.Add(track.Slot, target);
                }
                if (target == null || !track.PoseOnly && track.Space == TweenSpace.Anchored && target is not RectTransform)
                {
                    warning = $"Bind {track.Slot} to an existing target in the required space.";
                    return false;
                }
                TweenSpline poseSpline = preset.PoseSpline(track.Slot);
                if (poseSpline != null)
                {
                    if (track.Channel == TweenChannel.Rotation && poseSpline.HasRotationOverrides
                        || track.Channel == TweenChannel.Scale && poseSpline.HasScaleOverrides)
                        continue;
                    if (track.Spline == poseSpline)
                    {
                        TweenSplinePose pose = new TweenSplinePose(poseSpline);
                        if (pose.HasRotation && !groups.TryAdd((target, TweenChannel.Rotation),
                                new TweenBinding(target, TweenChannel.Rotation, TweenSpace.Local, pose))
                            || pose.HasScale && !groups.TryAdd((target, TweenChannel.Scale),
                                new TweenBinding(target, TweenChannel.Scale, TweenSpace.Local, pose)))
                        {
                            warning = $"The binding for {track.Slot} shares a rotation or scale override with another target slot.";
                            return false;
                        }
                    }
                }
                if (track.PoseOnly)
                    continue;
                (Transform, TweenChannel) address = (target, track.Channel);
                if (!groups.TryGetValue(address, out TweenBinding binding))
                {
                    binding = new TweenBinding(target, track);
                    groups.Add(address, binding);
                }
                if (!binding.Add(track))
                {
                    warning = $"The binding for {track.Slot} drives overlapping {track.Channel} axes or uses different spaces.";
                    return false;
                }
            }
            TweenBinding[] ordered = new TweenBinding[groups.Count];
            groups.Values.CopyTo(ordered, 0);
            Array.Sort(ordered, (left, right) => left.Depth.CompareTo(right.Depth));
            playback = new TweenPlayback(preset, ordered);
            warning = string.Empty;
            return true;
        }

        /// <summary>Records the whole start pose without applying keys.</summary>
        /// <param name="backwards">True when an advancing run starts at its end.</param>
        public void Capture(bool backwards = false)
        {
            foreach (TweenBinding binding in bindings)
                binding.Capture();
            captured = true;
            reverse = backwards;
            elapsed = 0d;
            Time = reverse ? Duration : 0f;
        }

        /// <summary>Applies a sample in seconds, independent of the run's loop settings.</summary>
        /// <param name="time">Requested time in the preset.</param>
        public void Sample(float time)
        {
            if (!captured || !float.IsFinite(time))
                return;
            Time = Mathf.Clamp(time, 0f, Duration);
            foreach (TweenBinding binding in bindings)
                binding.Apply(Time);
        }

        /// <summary>Advances the configured clock and samples the loop or endpoint.</summary>
        /// <param name="scaled">Scaled seconds elapsed.</param>
        /// <param name="unscaled">Unscaled seconds elapsed.</param>
        /// <returns>True after a one-shot or zero-duration run completes.</returns>
        public bool Tick(float scaled, float unscaled)
        {
            if (!captured || clock == TweenClock.Manual)
                return false;
            float delta = clock == TweenClock.Unscaled ? unscaled : scaled;
            if (!float.IsFinite(delta) || delta < 0f)
                return false;
            elapsed += delta;
            if (Duration == 0f || loop == TweenLoop.Once && elapsed >= Duration)
            {
                Sample(reverse ? 0f : Duration);
                return true;
            }
            double seconds = loop switch
            {
                TweenLoop.Loop => elapsed % Duration,
                TweenLoop.PingPong => Duration - Math.Abs(elapsed % (2d * Duration) - Duration),
                _ => elapsed
            };
            Sample(reverse ? Duration - (float)seconds : (float)seconds);
            return false;
        }

        /// <summary>Stops playback with the chosen policy for the driven axes.</summary>
        /// <param name="policy">Keep, restore or finish the pose.</param>
        public void Stop(TweenStop policy)
        {
            if (!captured)
                return;
            if (policy == TweenStop.Restore)
                foreach (TweenBinding binding in bindings)
                    binding.Restore();
            else if (policy == TweenStop.Finish)
                Sample(reverse ? 0f : Duration);
            captured = false;
        }

        #endregion
    }
}
