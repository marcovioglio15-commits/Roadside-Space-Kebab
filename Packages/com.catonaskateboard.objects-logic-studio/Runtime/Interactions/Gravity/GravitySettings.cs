using System;
using UnityEngine;
using CatOnASkateboard.PlayerStudio;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Chooses between gravity pulses and continuous floating.</summary>
    public enum GravityMode { Pulse, ContinuousFloating }

    /// <summary>Chooses what can end a gravity pulse.</summary>
    public enum GravityRestoreMode { Timer, Interaction, TimerOrInteraction }

    /// <summary>Sets which bodies a gravity generator affects and how it moves or releases them.</summary>
    [Serializable]
    public sealed class GravitySettings
    {
        #region Fields

        [Header("Gravity")]
        [Tooltip("Run timed pulses or keep matching objects floating inside the area.")]
        public GravityMode Mode;

        [Header("Pulse")]
        [Tooltip("Affect matching movable Rigidbody objects.")]
        public bool AffectObjects = true;
        [Tooltip("Layers, flags, and interactions that qualify an object for this field.")]
        public GravityFilter Filter = new GravityFilter();
        [Tooltip("Optional sphere or box that limits where the field can affect objects or players.")]
        public GravityArea Area = new GravityArea();
        [Tooltip("Pick a new delay before each pulse.")]
        public bool RandomInterval;
        [Tooltip("Scaled seconds between restoration and the next pulse.")]
        [Range(0.1f, 120f)]
        public float Interval = 10f;
        [Tooltip("Minimum and maximum wait for a random pulse delay, in scaled seconds.")]
        public Vector2 IntervalRange = new Vector2(5f, 15f);
        [Tooltip("End the pulse when its timer finishes, the player requests it, or either happens.")]
        public GravityRestoreMode Restore;
        [Tooltip("Pulse length in scaled seconds when using a timer.")]
        [Range(0.1f, 60f)]
        public float Duration = 5f;
        [Tooltip("Aim, reach, and line-of-sight checks for restoring gravity by input.")]
        public TransferTargetSettings Target = new TransferTargetSettings();
        [Header("Continuous Floating")]
        [Tooltip("Float height, path, and rotation for continuous fields.")]
        public GravityFloatSettings Float = new GravityFloatSettings();

        [Header("Physical Force")]
        [Tooltip("Push affected bodies during a pulse.")]
        public bool Push = true;
        [Tooltip("Use directions relative to the generator. Turn off to use world axes.")]
        public bool LocalDirection;
        [Tooltip("Pick a separate direction for each body within the component limits.")]
        public bool RandomDirection;
        [Tooltip("Direction of the push. Intensity sets its strength.")]
        public Vector3 Direction = Vector3.up;
        [Tooltip("Lowest X, Y, and Z values used to pick a random direction.")]
        public Vector3 DirectionMinimum = new Vector3(-1f, 0.2f, -1f);
        [Tooltip("Highest X, Y, and Z values used to pick a random direction.")]
        public Vector3 DirectionMaximum = Vector3.one;
        [Tooltip("Pick a different push strength for each body.")]
        public bool RandomIntensity;
        [Tooltip("Impulse in newton-seconds for zero force duration; otherwise acceleration in metres per second squared.")]
        [Range(0f, 20f)]
        public float Intensity = 1f;
        [Tooltip("Minimum and maximum strength for a random push.")]
        public Vector2 IntensityRange = new Vector2(0.5f, 2f);
        [Tooltip("Pick a different force duration for each body.")]
        public bool RandomForceDuration;
        [Tooltip("Seconds to apply acceleration. Use 0 for a single impulse.")]
        [Range(0f, 10f)]
        public float ForceDuration;
        [Tooltip("Minimum and maximum acceleration duration in scaled seconds.")]
        public Vector2 ForceDurationRange = new Vector2(0.1f, 1f);
        [Header("Player Suspension")]
        [Tooltip("Let the field suspend the player through the movement motor.")]
        public bool AffectPlayer;
        [Tooltip("Apply the object filters to the player as well.")]
        public bool FilterPlayer;
        [Tooltip("Player float controls and push assistance. Push assistance works with Affect Player off.")]
        public PlayerFloatSettings Player = new PlayerFloatSettings();

        #endregion
        #region Properties

        /// <summary>Whether the field uses continuous floating.</summary>
        public bool Continuous => Mode == GravityMode.ContinuousFloating;

        /// <summary>Whether player input can end this pulse.</summary>
        public bool UsesRestoreInput => !Continuous && Restore != GravityRestoreMode.Timer;

        #endregion
        #region Methods
        #region Validation

        /// <summary>Checks the active field mode and the settings it uses before Play.</summary>
        /// <param name="warning">Explains the first missing or invalid setting.</param>
        /// <returns>True when the selected gravity mode can run.</returns>
        public bool TryValidate(out string warning)
        {
            warning = "Choose Pulse or Continuous Floating and configure gravity selection.";
            if (Mode is not (GravityMode.Pulse or GravityMode.ContinuousFloating) || Area == null || !Area.TryValidate(out warning))
                return false;
            if ((AffectObjects || AffectPlayer && FilterPlayer) && (Filter == null || !Filter.TryValidate(out warning)))
                return false;
            warning = "Enable affected objects, the player, or both.";
            if (!AffectObjects && !AffectPlayer)
                return false;
            warning = "Configure player suspension.";
            if (Player == null || !Player.ValidatePush(out warning) || AffectPlayer && !Player.TryValidate(out warning))
                return false;
            // Continuous fields need an area and float motion. The remaining checks are for pulses.
            if (Continuous)
            {
                warning = "Continuous floating needs affected objects and an enabled area with a positive query interval.";
                return AffectObjects && Area.Enabled && InteractionValues.Positive(Area.QueryInterval)
                    && Float != null && Float.TryValidate(out warning);
            }
            warning = "Choose a positive interval, supported restoration mode and positive enabled timer duration.";
            if ((RandomInterval ? !Range(IntervalRange, true) : !InteractionValues.Positive(Interval))
                || Restore is not (GravityRestoreMode.Timer or GravityRestoreMode.Interaction or GravityRestoreMode.TimerOrInteraction)
                || Restore != GravityRestoreMode.Interaction && !InteractionValues.Positive(Duration))
                return false;
            if (Restore != GravityRestoreMode.Timer && (Target == null || !Target.TryValidate(out warning)))
                return false;
            warning = "Force needs a nonzero finite direction, ordered finite ranges and non-negative intensity and duration.";
            if (Push && ((RandomIntensity ? !Range(IntensityRange, false) : !Nonnegative(Intensity))
                || (RandomForceDuration ? !Range(ForceDurationRange, false) : !Nonnegative(ForceDuration))
                || (RandomDirection ? !InteractionValues.Finite(DirectionMinimum) || !InteractionValues.Finite(DirectionMaximum)
                    || DirectionMinimum.x > DirectionMaximum.x || DirectionMinimum.y > DirectionMaximum.y || DirectionMinimum.z > DirectionMaximum.z
                    || DirectionMinimum == Vector3.zero && DirectionMaximum == Vector3.zero
                    : !InteractionValues.Finite(Direction) || Direction.sqrMagnitude < 0.000001f)))
                return false;
            warning = string.Empty;
            return true;
        }

        /// <summary>Checks the bounds before a random delay, strength, or duration is sampled.</summary>
        /// <param name="range">Minimum and maximum values.</param>
        /// <param name="positive">Whether zero is excluded.</param>
        /// <returns>True when the bounds are finite and ordered, with zero allowed when requested.</returns>
        private static bool Range(Vector2 range, bool positive)
        {
            return Nonnegative(range.x) && Nonnegative(range.y) && range.y >= range.x && (!positive || range.x > 0f);
        }

        /// <summary>Checks a strength or duration that may be turned off with zero.</summary>
        /// <param name="value">Setting to check.</param>
        /// <returns>True for finite non-negative values.</returns>
        private static bool Nonnegative(float value)
        {
            return float.IsFinite(value) && value >= 0f;
        }

        #endregion
        #region Sampling

        /// <summary>Chooses the push direction, strength, and duration when a body or player joins a pulse.</summary>
        /// <param name="owner">Generator orientation used for local directions.</param>
        /// <param name="duration">Seconds to apply acceleration, or zero for an impulse.</param>
        /// <returns>World-space push before any player-specific multiplier.</returns>
        internal Vector3 SampleForce(Transform owner, out float duration)
        {
            duration = 0f;
            if (!Push || Continuous)
                return Vector3.zero;
            Vector3 direction = RandomDirection ? new Vector3(
                UnityEngine.Random.Range(DirectionMinimum.x, DirectionMaximum.x),
                UnityEngine.Random.Range(DirectionMinimum.y, DirectionMaximum.y),
                UnityEngine.Random.Range(DirectionMinimum.z, DirectionMaximum.z)) : Direction;
            // Use an endpoint if the random sample is too close to zero to give a direction.
            if (direction.sqrMagnitude < 0.000001f)
                direction = DirectionMaximum.sqrMagnitude > 0f ? DirectionMaximum : DirectionMinimum;
            direction.Normalize();
            if (LocalDirection)
                direction = owner.TransformDirection(direction);
            duration = RandomForceDuration ? UnityEngine.Random.Range(ForceDurationRange.x, ForceDurationRange.y) : ForceDuration;
            return direction * (RandomIntensity ? UnityEngine.Random.Range(IntensityRange.x, IntensityRange.y) : Intensity);
        }

        #endregion
        #endregion
    }
}
