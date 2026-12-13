using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Uses the same range limit for aim and for each drop in flight.</summary>
    internal static class SprayFlightRange
    {
        #region Methods
        /// <summary>Keeps the part of the ray inside the range sphere.</summary>
        /// <param name="outlet">World position of the outlet at launch.</param>
        /// <param name="rangeSquared">Squared distance limit.</param>
        /// <param name="ray">Ray with a unit direction. Its origin moves to the sphere entry if needed.</param>
        /// <param name="distance">Distance to test. Updated to the length inside the sphere.</param>
        /// <returns>True if the clipped ray has length left.</returns>
        internal static bool Clip(Vector3 outlet, float rangeSquared, ref Ray ray, ref float distance)
        {
            // A ray can enter the range sphere when its origin is at the camera.
            Vector3 offset = outlet - ray.origin;
            float center = Vector3.Dot(offset, ray.direction);
            float interval = rangeSquared - (offset - ray.direction * center).sqrMagnitude;
            if (interval <= 0f)
                return false;
            float extent = Mathf.Sqrt(interval);
            float entry = Mathf.Max(0f, center - extent);
            distance = Mathf.Min(distance, center + extent) - entry;
            if (distance <= 0f)
                return false;
            if (entry > 0f)
                ray.origin = ray.GetPoint(entry);
            return true;
        }
        #endregion
    }
}
