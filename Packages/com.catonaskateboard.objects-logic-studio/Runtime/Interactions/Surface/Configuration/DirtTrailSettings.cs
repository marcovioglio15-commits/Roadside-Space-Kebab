using System;
using CatOnASkateboard.StudioIdentity;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Sets which contacts leave dirt and how the marks look.</summary>
    [Serializable]
    public sealed class DirtTrailSettings
    {
        #region Fields

        [Header("Contact")]
        [Tooltip("Layers that can receive dirt marks.")]
        public LayerMask Layers = ~0;
        [Tooltip("Require a matching flag on the receiver's identity.")]
        public bool FilterFlags;
        [Tooltip("Any of these flags lets the receiver accept dirt.")]
        public ObjectFlag[] Flags = Array.Empty<ObjectFlag>();
        [Tooltip("Minimum impact speed in metres per second for a new collision to leave dirt.")]
        [Range(0f, 10f)]
        public float MinimumSpeed = 0.25f;
        [Tooltip("Leave more marks while the object slides or rolls over a surface.")]
        public bool Sliding = true;
        [Tooltip("Minimum distance in metres between sliding marks on the same collider.")]
        [Range(0.001f, 1f)]
        public float Spacing = 0.045f;
        [Tooltip("Seconds to wait between deposits.")]
        [Range(0.01f, 2f)]
        public float Interval = 0.1f;
        [Header("Deposit")]
        [Tooltip("Mark appearance and fade settings. Spray Sauce uses the same controls.")]
        public SurfaceTrailSettings Trail = new SurfaceTrailSettings();

        #endregion
        #region Methods
        #region Validation

        /// <summary>Checks the receiver filters, contact thresholds and mark settings.</summary>
        /// <param name="warning">Receives the first setting to fix.</param>
        /// <returns>True when the trail settings pass.</returns>
        public bool TryValidate(out string warning)
        {
            // Sliding needs spacing only while it is enabled.
            warning = "Choose receiving layers and a valid impact speed. Use a positive interval and, when sliding, positive spacing.";
            if (Layers.value == 0 || !SurfaceValues.Nonnegative(MinimumSpeed) || !InteractionValues.Positive(Interval)
                || Sliding && !InteractionValues.Positive(Spacing))
                return false;
            if (FilterFlags && !ObjectFlagRules.TryValidate(Flags, false, out warning))
                return false;
            warning = "Configure the surface deposit.";
            return Trail != null && Trail.TryValidate(out warning);
        }

        #endregion
        #endregion
    }
}
