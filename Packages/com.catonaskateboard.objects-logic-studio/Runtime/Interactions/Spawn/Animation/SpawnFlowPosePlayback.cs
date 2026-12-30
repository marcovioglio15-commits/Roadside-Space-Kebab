using CatOnASkateboard.PlayerStudio;
using CatOnASkateboard.TweeningStudio;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Steps through the poses used by visitor paths and character tracks.</summary>
    internal sealed class SpawnFlowPosePlayback
    {
        #region State

        private SpawnFlowAnimation path;
        private TweenSplinePose splinePose;
        private PlayerToolPose from;
        private Vector3 entryVelocity;
        private Vector3 exitVelocity;
        private int index;
        private int travelBoundary;
        private float elapsed;

        #endregion

        #region Properties

        /// <summary>Latest sampled pose in the path's space.</summary>
        internal PlayerToolPose Pose { get; private set; }
        /// <summary>Distance between timed samples in the last step. Instant moves add no distance.</summary>
        internal float Distance { get; private set; }

        #endregion

        #region Methods
        #region Sampling

        /// <summary>Starts a path or loop and applies any immediate first pose.</summary>
        /// <param name="animation">Path to play.</param>
        /// <param name="initial">Pose before the first move.</param>
        internal void Begin(SpawnFlowAnimation animation, PlayerToolPose initial)
        {
            path = animation;
            splinePose = path.Tween != null ? CompileSpline(path.Tween, initial.Position) : null;
            from = initial;
            Pose = initial;
            index = 0;
            travelBoundary = 1;
            elapsed = 0f;
            entryVelocity = Vector3.zero;
            if (path.Tween == null)
                PrepareSegment();
            Tick(0f);
        }

        /// <summary>Advances the path, carrying leftover time into the next move.</summary>
        /// <param name="delta">Seconds of game time to advance.</param>
        /// <returns>True if the path finished or is disabled.</returns>
        internal bool Tick(float delta)
        {
            Distance = 0f;
            if (path == null || !path.Enabled)
                return true;
            elapsed += delta;
            if (path.Tween != null)
            {
                PlayerToolPose previous = Pose;
                float time = Mathf.Min(elapsed, path.Tween.Duration);
                Pose = SampleTween(path.Tween, from, time, splinePose);
                if (delta > 0f && path.Tween.Duration > 0f)
                {
                    Vector3 position = previous.Position;
                    if (splinePose?.Source.Start is TweenSplineStart.CapturePosition or TweenSplineStart.CaptureContinuousPosition)
                    {
                        TweenTimingKey[] arrivals = splinePose.Source.Timing;
                        while (travelBoundary < arrivals.Length && arrivals[travelBoundary].Time < time)
                        {
                            Vector3 waypoint = splinePose.SamplePosition(arrivals[travelBoundary++].Time);
                            Distance += Vector3.Distance(position, waypoint);
                            position = waypoint;
                        }
                    }
                    Distance += Vector3.Distance(position, Pose.Position);
                }
                return elapsed >= path.Tween.Duration;
            }
            // A long frame can finish several moves. Keep stepping until time runs out.
            while (index < path.Keyframes.Length)
            {
                SpawnFlowKeyframe frame = path.Keyframes[index];
                if (elapsed < frame.Delay)
                    return false;
                float amount = frame.Duration > 0f ? Mathf.Clamp01((elapsed - frame.Delay) / frame.Duration) : 1f;
                float eased = Mathf.SmoothStep(0f, 1f, amount);
                Vector3 position = SpawnFlowPathSampling.Position(path.Interpolation, from.Position, frame.Pose.Position,
                    entryVelocity, exitVelocity, frame.Duration, amount);
                // Ignore instant placements when measuring movement for the Walk animation.
                if (delta > 0f && frame.Duration > 0f)
                    Distance += Vector3.Distance(Pose.Position, position);
                Pose = new PlayerToolPose
                {
                    Position = position,
                    Rotation = TransformRotation.Sample(from.Rotation, frame.Pose.Rotation, eased, frame.Direction).eulerAngles,
                    Scale = Vector3.Lerp(from.Scale, frame.Pose.Scale, eased)
                };
                if (amount < 1f)
                    return false;
                from = frame.Pose;
                elapsed -= frame.Delay + frame.Duration;
                index++;
                entryVelocity = exitVelocity;
                PrepareSegment();
            }
            return true;
        }

        /// <summary>Finds the speed at the next join once per segment.</summary>
        private void PrepareSegment()
        {
            exitVelocity = path != null && path.Enabled && index < path.Keyframes.Length
                ? SpawnFlowPathSampling.ExitVelocity(path, index, from.Position) : Vector3.zero;
        }

        /// <summary>Captures the path used by the visitor or character for repeated sampling.</summary>
        /// <param name="preset">Validated local Root tween.</param>
        /// <param name="initialPosition">Position at the start of the path, in the path's space.</param>
        /// <returns>Frozen spline sampler, or null when the preset has only legacy channels.</returns>
        internal static TweenSplinePose CompileSpline(TweenPreset preset, Vector3 initialPosition)
        {
            TweenSpline spline = preset.PoseSpline(TweenPreset.Root);
            if (spline == null)
                spline = System.Array.Find(preset.Tracks, track => track.HasSpline)?.Spline;
            return spline != null ? new TweenSplinePose(spline, initialPosition) : null;
        }

        /// <summary>Samples a path using the pose overrides compiled when playback began.</summary>
        /// <param name="preset">Validated local Root tween.</param>
        /// <param name="initial">Starting path pose.</param>
        /// <param name="time">Requested path time.</param>
        /// <param name="pose">Optional compiled point overrides.</param>
        /// <returns>Sampled path pose.</returns>
        internal static PlayerToolPose SampleTween(TweenPreset preset, PlayerToolPose initial, float time, TweenSplinePose pose)
        {
            PlayerToolPose result = initial;
            foreach (TweenTrack track in preset.Tracks)
            {
                if (track.PoseOnly || track.Channel == TweenChannel.Rotation && pose is { HasRotation: true }
                    || track.Channel == TweenChannel.Scale && pose is { HasScale: true })
                    continue;
                Vector3 value = pose != null && track.Spline == pose.Source ? pose.SamplePosition(time) : TweenSampler.Sample(track, time);
                switch (track.Channel)
                {
                    case TweenChannel.Position:
                        result.Position = Mask(result.Position, track.Relative ? initial.Position + value : value, track.Axes);
                        break;
                    case TweenChannel.Rotation:
                        if (track.Relative)
                            value = track.Rotation == TweenRotation.Euler ? initial.Rotation + value
                                : (Quaternion.Euler(initial.Rotation) * Quaternion.Euler(value)).eulerAngles;
                        result.Rotation = Mask(result.Rotation, value, track.Axes);
                        break;
                    case TweenChannel.Scale:
                        result.Scale = Mask(result.Scale, track.Relative ? Vector3.Scale(initial.Scale, value) : value, track.Axes);
                        break;
                }
            }
            if (pose is { HasRotation: true })
                result.Rotation = pose.SampleRotation(time, Quaternion.Euler(initial.Rotation)).eulerAngles;
            if (pose is { HasScale: true })
                result.Scale = pose.SampleScale(time, initial.Scale);
            return result;
        }

        /// <summary>Updates only the axes driven by the current track.</summary>
        /// <param name="current">Current path pose channel.</param>
        /// <param name="value">Tween sample in path coordinates.</param>
        /// <param name="axes">Axes to replace.</param>
        /// <returns>Combined channel value.</returns>
        private static Vector3 Mask(Vector3 current, Vector3 value, TweenAxes axes)
        {
            return new Vector3((axes & TweenAxes.X) != 0 ? value.x : current.x,
                (axes & TweenAxes.Y) != 0 ? value.y : current.y, (axes & TweenAxes.Z) != 0 ? value.z : current.z);
        }

        #endregion
        #endregion
    }
}
