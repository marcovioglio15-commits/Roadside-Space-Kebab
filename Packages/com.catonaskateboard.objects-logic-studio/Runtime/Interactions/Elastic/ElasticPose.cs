using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Shares the same squash between the mesh and attachments such as the spray nozzle.</summary>
    internal readonly struct ElasticPose
    {
        #region State
        private readonly Vector3 pivot;
        private readonly Vector3 impactAxis;
        private readonly Vector3 pressureAxis;
        private readonly Vector2 impactScale;
        private readonly Vector2 pressureScale;
        private readonly Vector2 impactNormalScale;
        private readonly Vector2 pressureNormalScale;
        #endregion
        #region Methods
        #region Construction

        /// <summary>Calculates the squash and rebound scales once for the frame.</summary>
        /// <param name="pivot">Squash centre in the object's local space.</param>
        /// <param name="impactAxis">Unit direction of the hit in local space.</param>
        /// <param name="impact">Current impact squash or rebound.</param>
        /// <param name="volume">Amount of widening used to preserve volume.</param>
        /// <param name="pressureAxis">Unit direction of the squeeze in local space.</param>
        /// <param name="pressure">Current amount of squeeze.</param>
        internal ElasticPose(Vector3 pivot, Vector3 impactAxis, float impact, float volume, Vector3 pressureAxis, float pressure)
        {
            this.pivot = pivot;
            this.impactAxis = impactAxis;
            this.pressureAxis = pressureAxis;
            impactScale = Scale(impact, volume);
            pressureScale = Scale(pressure, volume);
            impactNormalScale = new Vector2(1f / impactScale.x, 1f / impactScale.y);
            pressureNormalScale = new Vector2(1f / pressureScale.x, 1f / pressureScale.y);
        }

        #endregion
        #region Sampling

        /// <summary>Moves a local vertex or nozzle point around the squash centre.</summary>
        /// <param name="point">Original point in the object's local space.</param>
        /// <returns>Deformed point in the same local space.</returns>
        internal Vector3 Point(Vector3 point)
        {
            return Vector(point - pivot) + pivot;
        }

        /// <summary>Scales a tangent or nozzle direction with the two current squash axes.</summary>
        /// <param name="vector">Original direction in the object's local space.</param>
        /// <returns>Direction with its deformation scale. The caller can normalize it.</returns>
        internal Vector3 Vector(Vector3 vector)
        {
            return Stretch(Stretch(vector, impactAxis, impactScale), pressureAxis, pressureScale);
        }

        /// <summary>Uses the inverse scales to keep normals aligned with the deformed surface.</summary>
        /// <param name="normal">Surface normal in the object's local space.</param>
        /// <returns>Normal before normalization and conversion back to mesh space.</returns>
        internal Vector3 Normal(Vector3 normal)
        {
            return Stretch(Stretch(normal, impactAxis, impactNormalScale), pressureAxis, pressureNormalScale);
        }

        /// <summary>Converts a squash amount into scales along and across its axis.</summary>
        /// <param name="compression">Positive for squash and negative for rebound.</param>
        /// <param name="volume">Amount of widening used to preserve volume.</param>
        /// <returns>Along-axis scale in X and cross-axis scale in Y.</returns>
        private static Vector2 Scale(float compression, float volume)
        {
            float axial = 1f - compression;
            return new Vector2(axial, Mathf.Lerp(1f, 1f / Mathf.Sqrt(axial), volume));
        }

        /// <summary>Changes the parts of a vector along and across the squash axis.</summary>
        /// <param name="value">Position offset, tangent or normal.</param>
        /// <param name="axis">Unit deformation axis.</param>
        /// <param name="scale">Along-axis scale in X and cross-axis scale in Y.</param>
        /// <returns>Vector after applying both scales.</returns>
        private static Vector3 Stretch(Vector3 value, Vector3 axis, Vector2 scale)
        {
            return value * scale.y + axis * (Vector3.Dot(value, axis) * (scale.x - scale.y));
        }

        #endregion
        #endregion
    }
}
