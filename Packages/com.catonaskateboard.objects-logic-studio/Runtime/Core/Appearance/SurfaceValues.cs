using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Checks saved values for deformation, surface deposits, and liquid spray.</summary>
    internal static class SurfaceValues
    {
        #region Methods
        #region Validation

        /// <summary>Checks settings that allow zero, such as a delay or an offset.</summary>
        /// <param name="value">Setting to check.</param>
        /// <returns>True when the value is finite and at least zero.</returns>
        internal static bool Nonnegative(float value) => float.IsFinite(value) && value >= 0f;

        /// <summary>Checks settings expressed as a fraction.</summary>
        /// <param name="value">Fraction to check.</param>
        /// <returns>True from zero to one, inclusive.</returns>
        internal static bool Unit(float value) => Nonnegative(value) && value <= 1f;

        /// <summary>Checks that a positive range can be used as saved.</summary>
        /// <param name="value">Minimum in X and maximum in Y.</param>
        /// <returns>True when the bounds are finite and the maximum is at least the positive minimum.</returns>
        internal static bool Range(Vector2 value) => InteractionValues.Positive(value.x) && float.IsFinite(value.y) && value.y >= value.x;

        /// <summary>Checks an effect color before it reaches a renderer.</summary>
        /// <param name="value">Color and opacity to check.</param>
        /// <returns>True when RGB is finite and alpha is between zero and one.</returns>
        internal static bool Color(Color value) => InteractionValues.Finite(new Vector3(value.r, value.g, value.b)) && Unit(value.a);

        #endregion
        #endregion
    }
}
