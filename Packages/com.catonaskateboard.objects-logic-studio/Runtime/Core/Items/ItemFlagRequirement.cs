using CatOnASkateboard.StudioIdentity;
using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Sets the required unit count for a group of accepted flags.</summary>
    [Serializable]
    public class ItemFlagRequirement
    {
        #region Fields

        [Header("Flag and Quantity")]
        [Tooltip("Flags accepted by this row. An item can qualify with any one of them.")]
        public ObjectFlag[] Flags = Array.Empty<ObjectFlag>();
        [Tooltip("Number of matching units needed. Use the item's Grab Units, or one if it has no Grab.")]
        public int Count = 1;

        #endregion

        #region Methods

        #region Validation

        /// <summary>Checks that the row asks for positive units and names at least one valid flag.</summary>
        /// <param name="warning">Receives invalid membership or quantity.</param>
        /// <returns>True when the alternatives are distinct and the quantity is positive.</returns>
        public bool TryValidate(out string warning)
        {
            warning = "Use a positive whole-number quantity.";
            return Count > 0 && ObjectFlagRules.TryValidate(Flags, false, out warning);
        }

        #endregion

        #endregion
    }
}
