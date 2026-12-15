using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Keeps the smoothed camera target and the last position of the moving target.</summary>
    internal struct PlayerCameraFollowState
    {
        #region State

        private Vector3 position;
        private Vector3 previousTarget;

        #endregion

        #region Methods

        #region Integration

        /// <summary>Snaps the follow state to the target when the camera is initialized or moved directly.</summary>
        /// <param name="target">Initial focus in world space.</param>
        public void Reset(Vector3 target)
        {
            position = previousTarget = target;
        }

        /// <summary>Follows the target as it moves between the previous and current frame.</summary>
        /// <param name="target">Focus after this frame's player and model movement.</param>
        /// <param name="response">Follow response per second.</param>
        /// <param name="duration">Elapsed gameplay time for this frame.</param>
        /// <returns>Smoothed target position used by the camera rig.</returns>
        public Vector3 Advance(Vector3 target, float response, float duration)
        {
            PlayerCameraDamping.GetWeights(response * (double)duration, out float targetWeight, out float motionWeight);
            position += (previousTarget - position) * targetWeight + (target - previousTarget) * motionWeight;
            previousTarget = target;
            return position;
        }

        #endregion

        #endregion
    }
}
