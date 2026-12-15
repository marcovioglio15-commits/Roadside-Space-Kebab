using System;
using CatOnASkateboard.StudioIdentity;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Sets which flags count toward the limit and when excess objects can despawn.</summary>
    [Serializable]
    public sealed class PresenceCapSettings
    {
        #region Fields

        [Header("Presence Cap")]
        [Tooltip("Maximum count per flag. The cap can remove excess objects once they are offscreen.")]
        public int Maximum = 20;
        [Tooltip("Count this object's active flags. Turn off to choose flags directly.")]
        public bool UseOwnFlags = true;
        [Tooltip("Let the cap remove fixed scenery as well as movable objects.")]
        public bool IncludeFixedObjects;
        [Tooltip("Flags to count with Use Own Flags off. Any matching flag over the limit can make the object eligible.")]
        public ObjectFlag[] Flags = Array.Empty<ObjectFlag>();
        [Tooltip("Seconds the object must stay offscreen before cleanup. The player and held or reserved objects are protected.")]
        [Range(0f, 10f)]
        public float OffscreenDelay = 0.25f;

        #endregion
        #region Methods
        #region Validation

        /// <summary>Checks the maximum, offscreen delay, and explicitly selected flags.</summary>
        /// <param name="warning">Explains invalid limits or flag settings.</param>
        /// <returns>True when the configured cap can be used.</returns>
        public bool TryValidate(out string warning)
        {
            warning = "Presence Cap needs a positive maximum and finite nonnegative offscreen delay.";
            if (Maximum <= 0 || !float.IsFinite(OffscreenDelay) || OffscreenDelay < 0f)
                return false;
            warning = string.Empty;
            return UseOwnFlags || ObjectFlagRules.TryValidate(Flags, false, out warning);
        }

        #endregion
        #endregion
    }
}
