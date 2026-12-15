using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Chooses whether displayed stock uses local slots or follows a contact magnet.</summary>
    public enum ScoopMagnetMode { Custom, ContactMagnet }

    /// <summary>Sets how the dispenser shows, floats and restocks scoop portions.</summary>
    [Serializable]
    public sealed class ScoopDisplaySettings
    {
        #region Fields

        [Header("Floating Supply")]
        [Tooltip("Place portions at custom points or around the contact magnet used to load them.")]
        public ScoopMagnetMode Placement;
        [Tooltip("Maximum portions this ingredient can supply in one scoop.")]
        [Range(1, 32)]
        public int ScoopLimit = 32;
        [Tooltip("Refill empty supply for a new compatible container. Custom placement can also be loaded by packs.")]
        public bool RestockForNewContainer;
        [Tooltip("Prefab to use for refills. Leave empty to reuse the starting portion.")]
        public GameObject RestockPrefab;
        [Tooltip("Scale multiplier for portions made with the restock prefab.")]
        [Range(0.05f, 2f)]
        public float RestockScale = 1f;
        [Tooltip("Visible portions when supply is unlimited.")]
        [Range(1, 100)]
        public int VisibleCount = 1;
        [Tooltip("One point per visible portion. Custom uses the dispenser pivot. Contact Magnet uses the chosen slot.")]
        public Vector3[] Magnets = { Vector3.zero };
        [Tooltip("Maximum drift in metres on each local axis.")]
        public Vector3 Drift = new Vector3(0.02f, 0.015f, 0.02f);
        [Tooltip("How many times per second the portions bob.")]
        [Range(0.05f, 3f)]
        public float Speed = 0.45f;
        [Tooltip("Higher values keep portions low for longer before the top of each bob.")]
        [Range(1f, 5f)]
        public float BobCrestPower = 1f;
        [Tooltip("Stock levels after successive scoops. Each batch can advance one step and remove extra portions to reach it.")]
        public int[] Steps = Array.Empty<int>();

        #endregion

        #region Methods

        #region Validation

        /// <summary>Checks the slots, motion and stock levels needed by the display.</summary>
        /// <param name="count">Number of portions displayed after activation.</param>
        /// <param name="warning">Receives the first configuration problem.</param>
        /// <returns>True when the display can start.</returns>
        internal bool TryValidate(int count, out string warning)
        {
            // Custom needs one offset per portion. A single contact portion can use the magnet pose directly.
            warning = "Use 1–32 as the Scoop Limit. Check the slot count, drift, bob settings and restock scale.";
            if (ScoopLimit is < 1 or > 32 || RestockForNewContainer && RestockPrefab != null && !InteractionValues.Positive(RestockScale)
                || count < 1 || Placement is not (ScoopMagnetMode.Custom or ScoopMagnetMode.ContactMagnet)
                || (Placement == ScoopMagnetMode.Custom || count > 1) && (Magnets == null || Magnets.Length != count)
                || !InteractionValues.Finite(Drift)
                || Drift.x < 0f || Drift.y < 0f || Drift.z < 0f || !InteractionValues.Positive(Speed)
                || !(BobCrestPower is >= 1f and <= 5f))
                return false;
            if (Placement == ScoopMagnetMode.Custom || count > 1)
                foreach (Vector3 magnet in Magnets)
                    if (!InteractionValues.Finite(magnet))
                        return false;

            // Each step must reduce the previous count. The last can empty the display.
            warning = "Each scoop step must be below the previous stock count and at least zero.";
            if (Steps == null)
                return false;
            foreach (int step in Steps)
            {
                if (step < 0 || step >= count)
                    return false;
                count = step;
            }
            warning = string.Empty;
            return true;
        }

        #endregion

        #endregion
    }
}
