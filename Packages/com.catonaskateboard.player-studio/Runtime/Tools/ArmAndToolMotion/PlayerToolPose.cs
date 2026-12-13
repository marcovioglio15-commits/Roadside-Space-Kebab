using System;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Chooses local or world position and rotation. Scale is always local.</summary>
    public enum PlayerToolSpace { Local, World }

    /// <summary>Holds the position, rotation, and scale for a tool slot or animation key.</summary>
    [Serializable]
    public struct PlayerToolPose
    {
        #region Fields

        [Header("Local Pose")]
        [Tooltip("Position in the track's space. Slot positions are relative to their parent.")]
        public Vector3 Position;
        [Tooltip("Rotation in degrees. Use angles beyond 360 to set full turns in an Euler track.")]
        public Vector3 Rotation;
        [Tooltip("Local scale of the animated child. Use positive values on all axes.")]
        public Vector3 Scale;

        #endregion

        #region Properties

        /// <summary>Zero position and rotation at scale one, used for relative keys.</summary>
        public static PlayerToolPose Identity => new PlayerToolPose { Scale = Vector3.one };

        #endregion

        #region Methods

        #region Sampling

        /// <summary>Reads a visual transform before starting a switch or animation.</summary>
        /// <param name="target">Transform to capture.</param>
        /// <param name="space">Coordinate space for position and rotation.</param>
        /// <returns>Saved position, rotation, and local scale.</returns>
        public static PlayerToolPose Read(Transform target, PlayerToolSpace space = PlayerToolSpace.Local)
        {
            return new PlayerToolPose
            {
                Position = space == PlayerToolSpace.World ? target.position : target.localPosition,
                Rotation = space == PlayerToolSpace.World ? target.eulerAngles : target.localEulerAngles,
                Scale = target.localScale
            };
        }

        /// <summary>Applies the saved pose to a visual child in the chosen space.</summary>
        /// <param name="target">Visual child receiving the pose.</param>
        /// <param name="space">Coordinate space for position and rotation.</param>
        public void Apply(Transform target, PlayerToolSpace space = PlayerToolSpace.Local)
        {
            if (space == PlayerToolSpace.World)
                target.SetPositionAndRotation(Position, Quaternion.Euler(Rotation));
            else
                target.SetLocalPositionAndRotation(Position, Quaternion.Euler(Rotation));
            target.localScale = Scale;
        }

        /// <summary>Blends two poses using the track's rotation mode.</summary>
        /// <param name="from">Previous key.</param>
        /// <param name="to">Next key.</param>
        /// <param name="amount">Normalized interpolation weight.</param>
        /// <param name="direction">Turn direction. The default keeps the Euler values as saved.</param>
        /// <returns>Pose sampled between the two keys.</returns>
        public static PlayerToolPose Interpolate(PlayerToolPose from, PlayerToolPose to, float amount,
            TransformRotationDirection direction = TransformRotationDirection.AsAuthored)
        {
            return new PlayerToolPose
            {
                Position = Vector3.LerpUnclamped(from.Position, to.Position, amount),
                Rotation = direction == TransformRotationDirection.Shortest
                    ? TransformRotation.Sample(from.Rotation, to.Rotation, amount, direction).eulerAngles
                    : from.Rotation + TransformRotation.Delta(from.Rotation, to.Rotation, direction) * amount,
                Scale = Vector3.LerpUnclamped(from.Scale, to.Scale, amount)
            };
        }

        #endregion

        #region Validation

        /// <summary>Checks whether the pose can be applied to a transform.</summary>
        /// <returns>True for finite values and strictly positive scale axes.</returns>
        public bool IsValid()
        {
            return Finite(Position) && Finite(Rotation) && Finite(Scale) && Scale.x > 0f && Scale.y > 0f && Scale.z > 0f;
        }

        /// <summary>Checks each vector axis before blending or applying a pose.</summary>
        /// <param name="value">Vector supplied by a preset.</param>
        /// <returns>True when no axis contains infinity or NaN.</returns>
        private static bool Finite(Vector3 value)
        {
            return float.IsFinite(value.x) && float.IsFinite(value.y) && float.IsFinite(value.z);
        }

        #endregion

        #endregion
    }
}
