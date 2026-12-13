using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Tracks the requested look angles and the angles currently shown by the camera.</summary>
    internal struct PlayerCameraLookState
    {
        #region State

        private Vector2 target;
        private Vector2 angles;

        #endregion

        #region Methods

        #region Integration

        /// <summary>Sets the starting angles when the camera configuration is applied.</summary>
        /// <param name="initial">Validated starting yaw and pitch.</param>
        public void Reset(Vector2 initial)
        {
            target = angles = initial;
        }

        /// <summary>Cancels the remaining smooth turn and keeps the current view.</summary>
        public void DiscardPending()
        {
            target = angles;
        }

        /// <summary>Applies this frame's turn, checks the angle limits and smooths the view when enabled.</summary>
        /// <param name="change">Finite yaw and pitch displacement already scaled by input sensitivity.</param>
        /// <param name="settings">Validated look limits and response options.</param>
        /// <param name="duration">Positive elapsed simulation time, shared with rate input and follow.</param>
        /// <returns>Displayed yaw and pitch, used by both the camera and movement heading.</returns>
        public Vector2 Advance(Vector2 change, in PlayerCameraSettings settings, float duration)
        {
            // Limit the target first so the camera never has to catch up to angles beyond the limit.
            Vector2 previousTarget = target;
            target += change;
            target.y = Mathf.Clamp(target.y, settings.PitchLimits.x, settings.PitchLimits.y);
            if (settings.LimitYaw)
                target.x = Mathf.Clamp(target.x, settings.YawLimits.x, settings.YawLimits.y);
            else
            {
                // Wrap the target and view together so crossing 180 degrees keeps the same turn direction.
                float turns = Mathf.Floor((target.x + 180f) / 360f) * 360f;
                target.x -= turns;
                previousTarget.x -= turns;
                angles.x -= turns;
            }

            // Weight the new turn over the frame separately from the remaining turn from earlier frames.
            if (settings.SmoothLook)
            {
                float response = settings.AdaptiveLookSmoothing
                    ? 1f + change.magnitude / (duration * settings.LookSmoothingSpeed) : 1f;
                PlayerCameraDamping.GetWeights((double)duration * response / settings.LookSmoothingTime,
                    out float targetWeight, out float motionWeight);
                angles += (previousTarget - angles) * targetWeight + (target - previousTarget) * motionWeight;
            }
            else
                angles = target;
            return angles;
        }

        #endregion

        #endregion
    }
}
