using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Chooses whether mass affects the launch speed.</summary>
    public enum ThrowStrengthMode { Impulse, Speed }

    /// <summary>Sets the throw strength and direction relative to the camera.</summary>
    [Serializable]
    public sealed class ThrowSettings
    {
        #region Fields

        [Header("Launch")]
        [Tooltip("Impulse moves heavier objects less. Speed adds the same metres per second to every body.")]
        public ThrowStrengthMode Mode = ThrowStrengthMode.Speed;
        [Tooltip("Launch strength in newton-seconds for Impulse or metres per second for Speed.")]
        [Range(0.1f, 40f)]
        public float Strength = 8f;
        [Tooltip("Horizontal turn from the camera aim in degrees. Positive turns right.")]
        [Range(-180f, 180f)]
        public float Yaw;
        [Tooltip("Vertical turn from the camera aim in degrees. Positive aims higher.")]
        [Range(-90f, 90f)]
        public float Elevation = 10f;
        [Tooltip("Starting spin in radians per second around the camera's right, up and forward axes.")]
        public Vector3 Spin;

        [Header("Audio")]
        [Tooltip("Play the throw sound at the object when it launches.")]
        public bool Sound = true;

        #endregion

        #region Methods

        #region Validation

        /// <summary>Checks strength, direction and spin before the player can throw.</summary>
        /// <param name="warning">Message listing the limits when a value is invalid.</param>
        /// <returns>True if the launch settings can be used.</returns>
        public bool TryValidate(out string warning)
        {
            warning = string.Empty;
            if (Mode is not (ThrowStrengthMode.Impulse or ThrowStrengthMode.Speed) || !InteractionValues.Positive(Strength)
                || !InteractionValues.Finite(Yaw) || Mathf.Abs(Yaw) > 180f
                || !InteractionValues.Finite(Elevation) || Mathf.Abs(Elevation) > 90f || !InteractionValues.Finite(Spin))
                warning = "Throw needs positive finite strength, yaw within ±180°, elevation within ±90° and finite spin.";
            return warning.Length == 0;
        }

        #endregion

        #region Launch

        /// <summary>Turns the camera aim by the saved yaw and elevation for the launch and gizmo.</summary>
        /// <param name="rotation">Gameplay camera rotation.</param>
        /// <returns>A normalized launch direction in world space.</returns>
        public Vector3 Direction(Quaternion rotation)
        {
            // Unity's positive X rotation points down, so upward elevation uses its negative.
            return rotation * Quaternion.Euler(-Elevation, Yaw, 0f) * Vector3.forward;
        }

        #endregion

        #endregion
    }
}
