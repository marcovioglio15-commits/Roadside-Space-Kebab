using System;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Sets the timing, range and movement of a camera shake.</summary>
    [Serializable]
    public sealed class PlayerCameraRumbleSettings
    {
        #region Fields

        [Header("Camera Rumble")]
        [Tooltip("Shake cameras within range of the effect.")]
        public bool Enabled;
        [Tooltip("Play a short pulse when the effect begins.")]
        public bool AtStart = true;
        [Tooltip("Keep oscillating throughout the active effect.")]
        public bool Sustained;
        [Tooltip("Play a short pulse when the effect ends normally.")]
        public bool AtEnd = true;
        [Tooltip("Distance in metres where the shake fades to zero.")]
        [Range(0.5f, 100f)]
        public float Range = 20f;
        [Tooltip("Duration in seconds of the start and end pulses.")]
        [Range(0.01f, 3f)]
        public float PulseDuration = 0.35f;
        [Tooltip("Shake cycles per second.")]
        [Range(0.1f, 50f)]
        public float Frequency = 12f;
        [Tooltip("Shake distance in metres along each camera axis.")]
        public Vector3 Position = new Vector3(0.02f, 0.02f, 0f);
        [Tooltip("Shake angle in degrees around each camera axis.")]
        public Vector3 Rotation = new Vector3(0.7f, 0.5f, 0.8f);
        [Tooltip("Use the curve below for the shape of the shake.")]
        public bool CustomWave;
        [Tooltip("Shape of one shake cycle. Time runs from zero to one. Values usually run from -1 to 1.")]
        public AnimationCurve Wave = AnimationCurve.Linear(0f, -1f, 1f, 1f);

        #endregion
        #region Methods
        #region Validation

        /// <summary>Checks the settings used when the camera shake is enabled.</summary>
        /// <param name="warning">Message about invalid range, timing, amplitudes or curve.</param>
        /// <returns>True if the shake is off or all required settings are valid.</returns>
        public bool TryValidate(out string warning)
        {
            warning = string.Empty;
            if (!Enabled)
                return true;
            if (!float.IsFinite(Range) || Range <= 0f || !float.IsFinite(PulseDuration) || PulseDuration <= 0f
                || !float.IsFinite(Frequency) || Frequency <= 0f || !Finite(Position) || !Finite(Rotation)
                || CustomWave && (Wave == null || Wave.length < 2))
                warning = "Camera rumble needs positive finite range, timing and frequency, finite amplitudes and a complete custom waveform.";
            return warning.Length == 0;
        }

        /// <summary>Checks all axes before they can affect camera rendering.</summary>
        /// <param name="value">Configured displacement or rotation.</param>
        /// <returns>True when every axis is finite.</returns>
        private static bool Finite(Vector3 value)
        {
            return float.IsFinite(value.x) && float.IsFinite(value.y) && float.IsFinite(value.z);
        }

        #endregion
        #endregion
    }
}
