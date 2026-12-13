using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Chooses whether a floating object keeps its rotation, spins, or orbits.</summary>
    public enum GravityFloatRotation { None, Spin, Orbit }

    /// <summary>Sets an orbit center and axis relative to the generator.</summary>
    [Serializable]
    public sealed class GravityOrbitCenter
    {
        #region Fields

        [Header("Orbit Center")]
        [Tooltip("Orbit center relative to the generator.")]
        public Vector3 Position;
        [Tooltip("Tilt the orbit axis in degrees. The rotated Y axis is the axis of the orbit.")]
        public Vector3 Rotation;

        #endregion
    }

    /// <summary>Sets the floating path for bodies in a continuous gravity field.</summary>
    [Serializable]
    public sealed class GravityFloatSettings
    {
        #region Fields

        [Header("Continuous Floating")]
        [Tooltip("Distance the body moves above or below its floating height, in metres.")]
        [Range(0f, 1f)]
        public float Height = 0.12f;
        [Tooltip("Number of up-and-down cycles per second.")]
        [Range(0.1f, 3f)]
        public float Frequency = 0.6f;
        [Tooltip("Maximum acceleration back toward the path. Lower values let hits push the body farther away.")]
        [Range(0.5f, 60f)]
        public float Acceleration = 14f;
        [Tooltip("Choose no rotation, spin in place, or orbit the nearest center.")]
        public GravityFloatRotation Rotation;
        [Tooltip("Spin around the generator's up axis, in degrees per second. Use a negative value to reverse.")]
        [Range(-180f, 180f)]
        public float SpinSpeed = 45f;
        [Tooltip("Orbit around the chosen center's up axis, in degrees per second. Use a negative value to reverse.")]
        [Range(-120f, 120f)]
        public float OrbitSpeed = 24f;
        [Tooltip("Available orbit centers. Each body chooses the nearest one when it starts floating.")]
        public GravityOrbitCenter[] Centers = { new GravityOrbitCenter() };

        #endregion

        #region Methods

        #region Validation

        /// <summary>Checks the active path and rotation settings before a continuous field starts.</summary>
        /// <param name="warning">Explains invalid height, acceleration, rotation, or orbit setup.</param>
        /// <returns>True when bodies can use the requested floating path.</returns>
        internal bool TryValidate(out string warning)
        {
            warning = "Use a non-negative height and positive frequency and acceleration for continuous floating.";
            if (!float.IsFinite(Height) || Height < 0f || Height > 0f && !InteractionValues.Positive(Frequency)
                || !InteractionValues.Positive(Acceleration))
                return false;

            // Only Orbit needs center poses.
            warning = "Choose a valid rotation and a finite speed other than zero.";
            if (Rotation is not (GravityFloatRotation.None or GravityFloatRotation.Spin or GravityFloatRotation.Orbit)
                || Rotation == GravityFloatRotation.Spin && !ValidSpeed(SpinSpeed)
                || Rotation == GravityFloatRotation.Orbit && !ValidSpeed(OrbitSpeed))
                return false;
            if (Rotation == GravityFloatRotation.Orbit)
            {
                warning = "Add at least one orbit center with finite position and rotation.";
                if (Centers == null || Centers.Length == 0)
                    return false;
                foreach (GravityOrbitCenter center in Centers)
                    if (center == null || !InteractionValues.Finite(center.Position) || !InteractionValues.Finite(center.Rotation))
                        return false;
            }
            warning = string.Empty;
            return true;
        }

        /// <summary>Checks that a spin or orbit has a speed it can use.</summary>
        /// <param name="speed">Speed in degrees per second.</param>
        /// <returns>True when the speed is finite and nonzero.</returns>
        private static bool ValidSpeed(float speed)
        {
            return float.IsFinite(speed) && speed != 0f;
        }

        #endregion

        #endregion
    }
}

