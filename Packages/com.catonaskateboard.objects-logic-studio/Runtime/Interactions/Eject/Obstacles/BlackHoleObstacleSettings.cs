using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Sets how the Black Hole guides objects around obstacles and frees stuck bodies.</summary>
    [Serializable]
    public sealed class BlackHoleObstacleSettings
    {
        #region Fields

        [Header("Obstacle Response")]
        [Tooltip("Look for clear routes around solid obstacles using each body's shape.")]
        public bool Enabled = true;
        [Tooltip("Distance between route samples in metres. Smaller steps check tighter gaps and cost more.")]
        [Range(0.1f, 1f)]
        public float PathSpacing = 0.3f;
        [Tooltip("Extra space to leave around obstacles, in metres.")]
        [Range(0.001f, 0.3f)]
        public float Padding = 0.025f;
        [Tooltip("Fraction of top speed to use around obstacles.")]
        [Range(0.1f, 1f)]
        public float SlideSpeed = 0.75f;
        [Tooltip("Fraction of Escape Speed used to bounce away from a blocked path. Zero turns off the bounce.")]
        [Range(0f, 1f)]
        public float Bounce = 0.2f;
        [Tooltip("Seconds without progress before trying another route. Repeated failures wait longer.")]
        [Range(0.1f, 2f)]
        public float RecoveryDelay = 0.35f;
        [Tooltip("Speed in metres per second used to push a stuck body clear.")]
        [Range(0.1f, 20f)]
        public float EscapeSpeed = 4f;
        [Tooltip("Friction while attracted. The original materials return when the body leaves the pull.")]
        [Range(0f, 1f)]
        public float Friction = 0.02f;

        #endregion
        #region Methods
        #region Validation

        /// <summary>Checks clearance, speeds, timing and surface ratios when obstacle handling is on.</summary>
        /// <param name="warning">Receives an unusable clearance, timing or response value.</param>
        /// <returns>True when obstacle handling is off or its settings pass.</returns>
        public bool TryValidate(out string warning)
        {
            // Distances and times can exceed the slider guides. Ratios stay within their bounds.
            warning = string.Empty;
            if (Enabled && (!InteractionValues.Positive(PathSpacing) || !InteractionValues.Positive(Padding)
                || !InteractionValues.Positive(RecoveryDelay) || !InteractionValues.Positive(EscapeSpeed)
                || !InteractionValues.Positive(SlideSpeed) || SlideSpeed > 1f
                || !float.IsFinite(Bounce) || Bounce < 0f || Bounce > 1f || !float.IsFinite(Friction) || Friction < 0f || Friction > 1f))
                warning = "Use positive clearance, timing and speed. Slide Speed must be above 0 and at most 1. Bounce and Friction can also be 0.";
            return warning.Length == 0;
        }

        #endregion
        #endregion
    }
}
