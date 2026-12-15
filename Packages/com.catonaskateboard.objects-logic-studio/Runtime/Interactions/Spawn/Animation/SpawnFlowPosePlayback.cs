using CatOnASkateboard.PlayerStudio;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Steps through the poses used by visitor paths and character tracks.</summary>
    internal sealed class SpawnFlowPosePlayback
    {
        #region State

        private SpawnFlowAnimation path;
        private PlayerToolPose from;
        private Vector3 entryVelocity;
        private Vector3 exitVelocity;
        private int index;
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
            from = initial;
            Pose = initial;
            index = 0;
            elapsed = 0f;
            entryVelocity = Vector3.zero;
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

        #endregion
        #endregion
    }
}
