using System;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Sets how the player's CharacterController moves and pushes objects in gravity fields.</summary>
    [Serializable]
    public sealed class PlayerFloatSettings
    {
        #region Fields

        [Header("Virtual Body")]
        [Tooltip("Player mass in kilograms for impulses and pushes inside gravity fields.")]
        [Range(1f, 200f)]
        public float Mass = 75f;
        [Tooltip("Scales the gravity field's impulses and acceleration on the player.")]
        [Range(0f, 10f)]
        public float ForceMultiplier = 1f;
        [Tooltip("Fraction of player velocity kept on entering the first field. Use 0 to clear it or 1 to keep it.")]
        [Range(0f, 2f)]
        public float InitialMomentum = 1f;
        [Tooltip("How quickly floating movement slows by itself. Use 0 to turn damping off.")]
        [Range(0f, 5f)]
        public float Damping = 0.15f;
        [Tooltip("Top floating speed in metres per second.")]
        [Range(0.1f, 50f)]
        public float MaximumSpeed = 12f;
        [Tooltip("Constant acceleration along world axes while floating. Use zero for no extra drift.")]
        public Vector3 DriftAcceleration;
        [Header("Air Control")]
        [Tooltip("Acceleration from movement input, in metres per second squared. Use 0 to turn it off.")]
        [Range(0f, 30f)]
        public float ControlAcceleration = 3f;
        [Tooltip("Look up or down to steer forward and backward movement vertically.")]
        public bool FollowCameraPitch;
        [Tooltip("Hold Jump to rise while floating.")]
        public bool JumpThrust;
        [Tooltip("Upward acceleration while Jump is held, in metres per second squared.")]
        [Range(0f, 30f)]
        public float JumpAcceleration = 3f;
        [Header("Contact and Restoration")]
        [Tooltip("How much speed rebounds from a surface. Use 0 for no bounce or 1 for full bounce.")]
        [Range(0f, 1f)]
        public float Bounce;
        [Tooltip("How much sliding speed contact removes. Use 0 to keep sliding or 1 to stop.")]
        [Range(0f, 1f)]
        public float ContactFriction;
        [Tooltip("Reduce resistance when pushing floating objects. Works with Affect Player off.")]
        public bool PushSuspendedBodies;
        [Tooltip("Scales the object's mass for the push calculation. Lower values make the push easier.")]
        [Range(0.001f, 1f)]
        public float SuspendedMassScale = 0.01f;
        [Tooltip("Scales the speed passed to objects you push. Use 1 or higher.")]
        [Range(0f, 5f)]
        public float SuspendedPushSpeed = 1.1f;
        [Tooltip("Fraction of floating velocity kept after leaving the last field. Use 0 to clear it or 1 to keep it.")]
        [Range(0f, 2f)]
        public float RestoredMomentum = 1f;

        #endregion
        #region Methods
        #region Validation

        /// <summary>Checks the settings needed to float the player in a field.</summary>
        /// <param name="warning">Explains the failed movement or push checks.</param>
        /// <returns>True when the floating settings and enabled push settings can be used.</returns>
        public bool TryValidate(out string warning)
        {
            warning = "Player suspension needs positive mass and maximum speed, non-negative acceleration/damping, and momentum/contact fractions from zero to one.";
            if (!Nonnegative(Mass) || Mass <= 0f || !Nonnegative(MaximumSpeed) || MaximumSpeed <= 0f
                || !Nonnegative(ForceMultiplier) || !Nonnegative(Damping) || !Nonnegative(ControlAcceleration)
                || JumpThrust && !Nonnegative(JumpAcceleration) || !Fraction(InitialMomentum) || !Fraction(RestoredMomentum)
                || !Fraction(Bounce) || !Fraction(ContactFriction) || !float.IsFinite(DriftAcceleration.x)
                || !float.IsFinite(DriftAcceleration.y) || !float.IsFinite(DriftAcceleration.z))
                return false;
            return ValidatePush(out warning);
        }

        /// <summary>Checks assisted pushing even when the field does not float the player.</summary>
        /// <param name="warning">Explains invalid mass or push speed.</param>
        /// <returns>True when pushing is disabled or its settings can be used.</returns>
        public bool ValidatePush(out string warning)
        {
            warning = string.Empty;
            if (PushSuspendedBodies && (!Nonnegative(Mass) || Mass <= 0f || !Nonnegative(SuspendedMassScale)
                || !float.IsFinite(SuspendedPushSpeed) || SuspendedPushSpeed < 1f))
                warning = "Suspended-body pushing needs positive player mass, non-negative mass scale and a push-speed multiplier of at least one.";
            return warning.Length == 0;
        }

        /// <summary>Checks rates that can be set to zero, such as damping or control acceleration.</summary>
        /// <param name="value">Setting to check.</param>
        /// <returns>True for finite, non-negative values.</returns>
        private static bool Nonnegative(float value)
        {
            return float.IsFinite(value) && value >= 0f;
        }

        /// <summary>Checks the fraction used for bounce, friction, or retained velocity.</summary>
        /// <param name="value">Fraction to check.</param>
        /// <returns>True for values in the inclusive zero-to-one range.</returns>
        private static bool Fraction(float value)
        {
            return Nonnegative(value) && value <= 1f;
        }

        #endregion
        #endregion
    }
}
