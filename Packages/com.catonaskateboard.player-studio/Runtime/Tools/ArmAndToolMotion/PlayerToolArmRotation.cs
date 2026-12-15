using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Adds parent rotation lag on top of the tool arm's current animation pose.</summary>
    internal sealed class PlayerToolArmRotation
    {
        #region State

        private readonly Transform arm;
        private readonly PlayerToolArmSettings settings;
        private PlayerToolRotationFollow follow;
        private Quaternion original;
        private bool applied;

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Starts rotation follow from the arm parent's current orientation.</summary>
        /// <param name="target">Existing arm below the player.</param>
        /// <param name="configuration">Enabled rotation response and maximum delay.</param>
        internal PlayerToolArmRotation(Transform target, PlayerToolArmSettings configuration)
        {
            arm = target;
            settings = configuration;
            follow.Reset(arm != null && arm.parent != null ? arm.parent.rotation : Quaternion.identity);
        }

        #endregion

        #region Arm Follow

        /// <summary>Removes the last follow offset before animation samples the arm again.</summary>
        internal void Restore()
        {
            if (applied && arm != null)
                arm.localRotation = original;
            applied = false;
        }

        /// <summary>Samples parent rotation and adds the remaining lag to the arm pose.</summary>
        /// <param name="delta">Positive scaled frame duration.</param>
        internal void Sample(float delta)
        {
            if (arm == null || delta <= 0f)
                return;
            Quaternion parent = arm.parent != null ? arm.parent.rotation : Quaternion.identity;
            // Save the current local pose so the next update can remove this offset.
            original = arm.localRotation;
            arm.localRotation = follow.Sample(parent, delta, settings.RotationResponse, settings.MaximumRotationLag) * original;
            applied = true;
        }

        #endregion

        #endregion
    }

    /// <summary>Calculates limited rotation lag for the tool arm and weapon rack.</summary>
    internal struct PlayerToolRotationFollow
    {
        #region State

        private Quaternion followed;
        private Quaternion previous;
        private bool initialized;

        #endregion
        #region Methods
        #region Sampling

        /// <summary>Resets follow to the current orientation when the arm or rack is bound.</summary>
        /// <param name="rotation">Current orientation of the followed frame.</param>
        internal void Reset(Quaternion rotation)
        {
            previous = followed = rotation;
            initialized = true;
        }

        /// <summary>Follows the last turn and smooths the remaining lag near its limit.</summary>
        /// <param name="rotation">Latest orientation of the followed frame.</param>
        /// <param name="delta">Scaled time since the previous sample.</param>
        /// <param name="response">Catch-up rate per second.</param>
        /// <param name="maximumLag">Visible angular limit in degrees.</param>
        /// <returns>Rotation to apply in the followed frame.</returns>
        internal Quaternion Sample(Quaternion rotation, float delta, float response, float maximumLag)
        {
            if (!initialized)
            {
                Reset(rotation);
                return Quaternion.identity;
            }

            // Account for rotation during the step so follow speed stays close across frame rates.
            PlayerCameraDamping.GetWeights((double)response * delta, out float targetWeight, out float motionWeight);
            followed = Quaternion.Slerp(followed, previous, targetWeight);
            followed = Quaternion.SlerpUnclamped(Quaternion.identity, rotation * Quaternion.Inverse(previous), motionWeight) * followed;
            followed = Quaternion.RotateTowards(rotation, followed, maximumLag * 4f);
            previous = rotation;

            // Ease into the lag limit so quick turns stay smooth.
            Quaternion lag = Quaternion.Inverse(rotation) * followed;
            float angle = Quaternion.Angle(Quaternion.identity, lag);
            float limited = maximumLag * (float)System.Math.Tanh(angle / maximumLag);
            return Quaternion.SlerpUnclamped(Quaternion.identity, lag, angle > 0.00001f ? limited / angle : 0f);
        }

        #endregion
        #endregion
    }
}
