using CatOnASkateboard.PlayerStudio;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Moves a Day Flow visitor along its arrival and departure paths.</summary>
    internal sealed class SpawnFlowMotion
    {
        #region State

        private readonly Transform target;
        private readonly Vector3 origin;
        private readonly Quaternion orientation;
        private readonly Vector3 scale;
        private readonly SpawnFlowPosePlayback playback = new SpawnFlowPosePlayback();
        private bool world;
        private bool enabled;

        #endregion

        #region Properties

        /// <summary>Speed in metres per game second, measured along the path between instant moves.</summary>
        internal float Speed { get; private set; }

        #endregion

        #region Methods
        #region Animation

        /// <summary>Saves the spawn pose as the origin of local paths.</summary>
        /// <param name="target">Created instance root.</param>
        internal SpawnFlowMotion(Transform target)
        {
            // Both paths keep the same origin even if the manager moves later.
            this.target = target;
            origin = target.position;
            orientation = target.rotation;
            scale = target.localScale;
        }

        /// <summary>Starts the arrival or departure at the visitor's current pose.</summary>
        /// <param name="animation">Path to play and its coordinate space.</param>
        internal void Begin(SpawnFlowAnimation animation)
        {
            // Convert the live pose to local path coordinates when needed, including any movement during the visit.
            world = animation.Space == SpawnFlowSpace.World;
            enabled = animation.Enabled;
            Speed = 0f;
            playback.Begin(animation, world ? new PlayerToolPose
            {
                Position = target.position,
                Rotation = target.eulerAngles,
                Scale = target.localScale
            } : new PlayerToolPose
            {
                Position = Quaternion.Inverse(orientation) * (target.position - origin),
                Rotation = (Quaternion.Inverse(orientation) * target.rotation).eulerAngles,
                Scale = new Vector3(target.localScale.x / scale.x, target.localScale.y / scale.y, target.localScale.z / scale.z)
            });
            Tick(0f);
        }

        /// <summary>Advances the path and applies its current pose and speed.</summary>
        /// <param name="delta">Seconds of game time since the last update.</param>
        /// <returns>True if the path is finished, disabled or has no visitor left.</returns>
        internal bool Tick(float delta)
        {
            Speed = 0f;
            if (target == null || !enabled)
                return true;
            // Carry leftover frame time across keyframes so slow frames do not stretch the path.
            bool finished = playback.Tick(delta);
            PlayerToolPose pose = playback.Pose;
            Quaternion rotation = Quaternion.Euler(pose.Rotation);
            Speed = delta > 0f ? playback.Distance / delta : 0f;
            target.SetPositionAndRotation(world ? pose.Position : origin + orientation * pose.Position, world ? rotation : orientation * rotation);
            target.localScale = world ? pose.Scale : Vector3.Scale(scale, pose.Scale);
            return finished;
        }

        #endregion
        #endregion
    }
}
