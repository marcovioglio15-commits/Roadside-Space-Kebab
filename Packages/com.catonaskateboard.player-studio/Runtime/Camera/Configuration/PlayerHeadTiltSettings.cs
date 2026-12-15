using System;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Sets first-person camera bob, strafe lean and variation between steps.</summary>
    [Serializable]
    public struct PlayerHeadTiltSettings
    {
        #region Fields

        [Header("Head Tilt")]
        [Tooltip("Move the first-person camera in time with actual player movement.")]
        public bool Enabled;
        [Tooltip("Pause the step cycle and ease the camera back to rest while in the air.")]
        public bool GroundedOnly;
        [Tooltip("Travel in metres for a full left-and-right step cycle. Shorter strides make steps come faster.")]
        [Range(0.1f, 5f)]
        public float StrideLength;
        [Tooltip("Speed in metres per second that produces the full camera movement.")]
        [Range(0.1f, 20f)]
        public float ReferenceSpeed;
        [Tooltip("Vertical bob in metres while moving. Strafing adds sideways motion too.")]
        [Range(0f, 0.2f)]
        public float Height;
        [Tooltip("Sideways travel in metres when strafing.")]
        [Range(0f, 0.2f)]
        public float SideAmplitude;
        [Tooltip("How far the camera leans toward a strafe, in degrees.")]
        [Range(0f, 30f)]
        public float Lean;
        [Tooltip("Extra roll in degrees on each side step. Requires Lean above zero.")]
        [Range(0f, 15f)]
        public float RollAmplitude;
        [Tooltip("How quickly the camera follows changes in movement.")]
        [Range(0.1f, 50f)]
        public float Response;
        [Header("Irregularity")]
        [Tooltip("Vary step timing and size with a repeating noise pattern.")]
        public bool Irregular;
        [Tooltip("How much the step size varies. Zero keeps the same size on each step.")]
        [Range(0f, 1f)]
        public float AmplitudeVariation;
        [Tooltip("How much the timing varies. Zero keeps an even rhythm.")]
        [Range(0f, 0.99f)]
        public float CadenceVariation;
        [Tooltip("How quickly the variation changes from one step cycle to the next.")]
        [Range(0.01f, 5f)]
        public float VariationRate;
        [Tooltip("Use the same number to repeat the same variation pattern.")]
        [Range(0, 1000)]
        public int Seed;

        #endregion

        #region Properties

        /// <summary>Starting values for camera step motion. The effect starts off.</summary>
        public static PlayerHeadTiltSettings Default => new PlayerHeadTiltSettings
        {
            GroundedOnly = true, StrideLength = 1.6f, ReferenceSpeed = 5f, Height = 0.025f,
            SideAmplitude = 0.012f, Lean = 2f, RollAmplitude = 0.5f, Response = 12f,
            AmplitudeVariation = 0.2f, CadenceVariation = 0.15f, VariationRate = 0.7f, Seed = 17
        };

        #endregion

        #region Methods

        #region Validation

        /// <summary>Checks step distance, lean, amplitude and variation when the effect is enabled.</summary>
        /// <param name="warning">Receives the setting that needs correction.</param>
        /// <returns>True when disabled or all active values are usable.</returns>
        public readonly bool TryValidate(out string warning)
        {
            warning = string.Empty;
            if (!Enabled)
                return true;
            if (!Positive(StrideLength) || !Positive(ReferenceSpeed) || !Positive(Response)
                || !NonNegative(Height) || !NonNegative(SideAmplitude) || !NonNegative(Lean)
                || Lean > 0f && (!NonNegative(RollAmplitude) || RollAmplitude > Lean || Lean + RollAmplitude > 45f))
                warning = "Head Tilt needs positive stride, reference speed and response; non-negative amplitudes; roll amplitude no greater than lean; total roll at most 45 degrees.";
            else if (Irregular && (!NonNegative(AmplitudeVariation) || AmplitudeVariation > 1f
                || !NonNegative(CadenceVariation) || CadenceVariation >= 1f
                || (AmplitudeVariation > 0f || CadenceVariation > 0f) && !Positive(VariationRate)))
                warning = "Head Tilt variation needs amplitude in [0, 1], cadence in [0, 1) and a positive variation rate.";
            return warning.Length == 0;
        }

        /// <summary>Checks a step distance or response that must stay above zero.</summary>
        /// <param name="value">Configured rate or distance.</param>
        /// <returns>True for positive finite values.</returns>
        private static bool Positive(float value)
        {
            return float.IsFinite(value) && value > 0f;
        }

        /// <summary>Accepts zero to disable an individual motion axis.</summary>
        /// <param name="value">Configured amplitude.</param>
        /// <returns>True for finite values at least zero.</returns>
        private static bool NonNegative(float value)
        {
            return float.IsFinite(value) && value >= 0f;
        }

        #endregion

        #endregion
    }
}
