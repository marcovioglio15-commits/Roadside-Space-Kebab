using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Sets which collisions squash the visual meshes and how they spring back.</summary>
    [Serializable]
    public sealed class ElasticSettings
    {
        #region Fields

        [Header("Impact")]
        [Tooltip("Squash the mesh on collision. Spray Sauce can still squeeze it when this is off.")]
        public bool Collisions = true;
        [Tooltip("Layers that can squash the mesh on impact.")]
        public LayerMask Layers = ~0;
        [Tooltip("Hits below this change in speed do not squash the mesh. Measured in metres per second.")]
        [Range(0f, 20f)]
        public float MinimumImpact = 0.5f;
        [Tooltip("Change in speed that applies the full compression, in metres per second.")]
        [Range(0.1f, 50f)]
        public float FullImpact = 6f;
        [Tooltip("Maximum squash along the hit direction. The colliders keep their shape.")]
        [Range(0f, 0.65f)]
        public float Compression = 0.065f;
        [Tooltip("Seconds for the squash and rebound to end.")]
        [Range(0.01f, 3f)]
        public float Duration = 0.35f;
        [Tooltip("Number of squash and rebound cycles during that time.")]
        [Range(0.1f, 6f)]
        public float Oscillations = 1.5f;
        [Tooltip("How quickly the rebound weakens. Higher values settle sooner.")]
        [Range(0f, 15f)]
        public float Damping = 4f;
        [Tooltip("How much the mesh widens as it squashes. One keeps its volume.")]
        [Range(0f, 1f)]
        public float Volume = 0.7f;
        [Tooltip("Seconds before another collision can start a squash.")]
        [Range(0f, 1f)]
        public float Cooldown = 0.06f;
        [Tooltip("Ignore a weaker hit while the current squash is still stronger.")]
        public bool StrongestWins = true;
        [Header("Geometry")]
        [Tooltip("Point the mesh squashes around, relative to this object's pivot.")]
        public Vector3 Pivot;
        [Tooltip("Child branch to squash. Leave empty to include all meshes owned by this object.")]
        public string Path = string.Empty;

        #endregion
        #region Methods
        #region Validation

        /// <summary>Checks that impacts can be scaled into a valid squash and rebound.</summary>
        /// <param name="warning">Settings to check when the response is invalid.</param>
        /// <returns>True if the mesh can use these settings.</returns>
        public bool TryValidate(out string warning)
        {
            warning = "Set Full Impact above Minimum Impact. Use a positive duration and oscillation count, and compression from 0 to 0.65.";
            if (!SurfaceValues.Nonnegative(MinimumImpact) || !float.IsFinite(FullImpact) || FullImpact <= MinimumImpact
                || !InteractionValues.Positive(Duration) || !InteractionValues.Positive(Oscillations)
                || !SurfaceValues.Unit(Compression) || Compression > 0.65f)
                return false;
            warning = "Use damping and cooldown of 0 or more, volume from 0 to 1, and a finite pivot. Select a layer if collisions are on.";
            if (!SurfaceValues.Nonnegative(Damping) || !SurfaceValues.Nonnegative(Cooldown)
                || !SurfaceValues.Unit(Volume)
                || !InteractionValues.Finite(Pivot) || Collisions && Layers.value == 0)
                return false;
            warning = string.Empty;
            return true;
        }

        #endregion
        #endregion
    }
}
