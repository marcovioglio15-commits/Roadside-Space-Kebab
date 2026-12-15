using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Sets the shared reach, aim and obstruction rules for targeted interactions.</summary>
    [Serializable]
    public sealed class TransferTargetSettings
    {
        #region Fields

        [Header("Targeting")]
        [Tooltip("Maximum interaction distance from the flagged player, in metres.")]
        [Range(0.1f, 20f)]
        public float Distance = 3f;
        [Tooltip("View Center can use nearby anchors. Cursor follows the unlocked pointer. Center Collider uses the reticle ray.")]
        public HoverTargetMode Mode;
        [Tooltip("Require an exact solid hit in Cursor or View Center mode. Center Collider accepts owned triggers.")]
        public bool SolidHitOnly;
        [Tooltip("How far an anchor can be from the center, as a fraction of the view height.")]
        [Range(0.001f, 1f)]
        public float CenterRadius = 0.15f;
        [Tooltip("Local aim point used by View Center. Visible solid collider centers can also qualify.")]
        public Vector3 Offset;
        [Tooltip("Solid layers that can block sight. The player, held item and target are skipped.")]
        public LayerMask ObstacleMask = ~0;
        [Tooltip("Display the selection anchor, reach and output placement when selected.")]
        public bool DrawGizmos = true;

        #endregion

        #region Methods

        #region Validation

        /// <summary>Checks reach, mode and the anchor settings used by View Center.</summary>
        /// <param name="warning">Gets the first warning about the values.</param>
        /// <returns>True when player targeting is usable.</returns>
        public bool TryValidate(out string warning)
        {
            warning = string.Empty;
            if (!InteractionValues.Positive(Distance) || Mode == HoverTargetMode.ViewCenter && !SolidHitOnly && !InteractionValues.Finite(Offset)
                || Mode is not (HoverTargetMode.ViewCenter or HoverTargetMode.Cursor or HoverTargetMode.CenterCollider)
                || !SolidHitOnly && Mode == HoverTargetMode.ViewCenter && (!InteractionValues.Positive(CenterRadius) || CenterRadius > 1f))
                warning = "Use a positive finite distance, finite offset and centre radius in (0, 1].";
            return warning.Length == 0;
        }

        #endregion

        #endregion
    }
}
