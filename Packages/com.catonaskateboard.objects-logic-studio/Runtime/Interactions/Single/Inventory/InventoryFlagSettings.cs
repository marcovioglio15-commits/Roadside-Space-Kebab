using System;
using CatOnASkateboard.StudioIdentity;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Chooses whether a fill step keeps, replaces or edits the item's flags.</summary>
    public enum InventoryFlagMode { KeepBase, Replace, AddRemove }

    /// <summary>Stores the flag changes in effect while the chosen fill step is active.</summary>
    [Serializable]
    public sealed class InventoryFlagSettings
    {
        #region Fields

        [Header("Fill Flags")]
        [Tooltip("Choose what happens to the item's flags while this step is active.")]
        public InventoryFlagMode Mode;
        [Tooltip("Flags to use for Replace or to add for Add Remove.")]
        public ObjectFlag[] Flags = Array.Empty<ObjectFlag>();
        [Tooltip("Flags to remove while the Add Remove step is active.")]
        public ObjectFlag[] Remove = Array.Empty<ObjectFlag>();

        #endregion

        #region Methods

        #region Validation

        /// <summary>Checks the mode and any flag lists it uses.</summary>
        /// <param name="warning">First unsupported mode or flag list.</param>
        /// <returns>True if the step can apply these flags.</returns>
        internal bool TryValidate(out string warning)
        {
            warning = "Choose a supported fill flag mode.";
            if (Mode is not (InventoryFlagMode.KeepBase or InventoryFlagMode.Replace or InventoryFlagMode.AddRemove))
                return false;
            warning = string.Empty;
            return Mode == InventoryFlagMode.KeepBase || ObjectFlagRules.TryValidate(Flags, true, out warning)
                && (Mode != InventoryFlagMode.AddRemove || ObjectFlagRules.TryValidate(Remove, true, out warning));
        }

        #endregion

        #endregion
    }
}
