using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Estimates how the size of a thrown object's colliders affects wobble strength.</summary>
    internal static class KnockbackImpact
    {
        #region Methods

        #region Measurement

        /// <summary>Calculates a size multiplier using the combined collider bounds.</summary>
        /// <param name="shapes">Cached shapes owned by the thrown body.</param>
        /// <param name="contact">Hit collider used to start the bounds.</param>
        /// <param name="settings">Reference volume and how much size affects the hit.</param>
        /// <returns>Multiplier to apply to the measured impact.</returns>
        internal static float VolumeMultiplier(Collider[] shapes, Collider contact, KnockbackSettings settings)
        {
            // Use one box around the shapes so overlapping colliders do not add their volumes twice.
            Bounds bounds = contact.bounds;
            if (shapes != null)
                foreach (Collider shape in shapes)
                    if (shape != null && shape.enabled && !shape.isTrigger && shape.gameObject.activeInHierarchy)
                        bounds.Encapsulate(shape.bounds);
            Vector3 size = bounds.size;
            float ratio = size.x * size.y * size.z / settings.ReferenceVolume;
            // Compare linear size and limit how much it can change the impact.
            float sizeFactor = Mathf.Clamp(Mathf.Pow(ratio, 1f / 3f), 0.25f, 3f);
            return Mathf.Lerp(1f, sizeFactor, settings.VolumeInfluence);
        }

        #endregion

        #endregion
    }
}
