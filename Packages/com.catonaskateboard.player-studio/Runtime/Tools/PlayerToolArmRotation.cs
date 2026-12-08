using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Adds bounded rotational follow without filtering recoil, reload or idle keyframes.</summary>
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

        /// <summary>Starts following the current parent orientation without introducing an activation offset.</summary>
        /// <param name="target">Existing arm below the player.</param>
        /// <param name="configuration">Enabled rotation response and maximum delay.</param>
        internal PlayerToolArmRotation(Transform target, PlayerToolArmSettings configuration)
        {
            // Capture the clean parent before any presentation offset is applied.
            arm = target;
            settings = configuration;
            follow.Reset(arm != null && arm.parent != null ? arm.parent.rotation : Quaternion.identity);
        }

        #endregion

        #region Presentation

        /// <summary>Removes the last additive follow offset before actions capture or restore their poses.</summary>
        internal void Restore()
        {
            // Action sampling always receives the same pose that preceded the last follow offset.
            if (applied && arm != null)
                arm.localRotation = original;
            applied = false;
        }

        /// <summary>Tracks parent turns in world space and applies only their remaining lag to the authored pose.</summary>
        /// <param name="delta">Positive scaled presentation interval.</param>
        internal void Sample(float delta)
        {
            if (arm == null || delta <= 0f)
                return;
            Quaternion parent = arm.parent != null ? arm.parent.rotation : Quaternion.identity;
            // Apply the shared angular filter without changing the saved animation pose.
            original = arm.localRotation;
            arm.localRotation = follow.Sample(parent, delta, settings.RotationResponse, settings.MaximumRotationLag) * original;
            applied = true;
        }

        #endregion

        #endregion
    }

    /// <summary>Follows a moving orientation and returns a bounded offset in its local frame.</summary>
    internal struct PlayerToolRotationFollow
    {
        #region State

        private Quaternion followed;
        private Quaternion previous;
        private bool initialized;

        #endregion
        #region Methods
        #region Sampling

        /// <summary>Starts without an angular offset when the arm is equipped or rebound.</summary>
        /// <param name="rotation">Current orientation of the followed frame.</param>
        internal void Reset(Quaternion rotation)
        {
            previous = followed = rotation;
            initialized = true;
        }

        /// <summary>Integrates the turn between frame samples and softly limits the remaining lag.</summary>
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

            // Integrate a moving target so the same turn has comparable timing across frame rates.
            PlayerCameraDamping.GetWeights((double)response * delta, out float targetWeight, out float motionWeight);
            followed = Quaternion.Slerp(followed, previous, targetWeight);
            followed = Quaternion.SlerpUnclamped(Quaternion.identity, rotation * Quaternion.Inverse(previous), motionWeight) * followed;
            followed = Quaternion.RotateTowards(rotation, followed, maximumLag * 4f);
            previous = rotation;

            // Ease into the limit so a fast turn does not introduce a corner in the motion.
            Quaternion lag = Quaternion.Inverse(rotation) * followed;
            float angle = Quaternion.Angle(Quaternion.identity, lag);
            float limited = maximumLag * (float)System.Math.Tanh(angle / maximumLag);
            return Quaternion.SlerpUnclamped(Quaternion.identity, lag, angle > 0.00001f ? limited / angle : 0f);
        }

        #endregion
        #endregion
    }
}
