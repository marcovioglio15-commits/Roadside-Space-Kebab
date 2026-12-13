using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Changes visuals and flags when stored items or remaining supply reach a set count.</summary>
    [Serializable]
    public sealed class InventoryFillStep
    {
        #region Fields

        [Header("Fill Step")]
        [Tooltip("Minimum item count for this step. The highest count currently met wins.")]
        [Range(0, 1000)]
        public int Count;
        [Tooltip("Change the container's mesh or show one display piece per occupied magnet.")]
        public InventoryFillMode Mode;
        [Tooltip("Display positions and an optional model for Actual Item Fill.")]
        public InventoryItemFill ItemFill = new InventoryItemFill();
        [Tooltip("Mesh and material changes for this step. Below all steps, the original look returns.")]
        public ItemAppearanceSettings Appearance = new ItemAppearanceSettings();
        [Tooltip("Flag changes to keep while this step is active.")]
        public InventoryFlagSettings Flags = new InventoryFlagSettings();

        #endregion

        #region Methods

        #region Validation

        /// <summary>Checks that each fill count has one usable set of visuals and flags.</summary>
        /// <param name="steps">Fill steps to check.</param>
        /// <param name="warning">First invalid step or missing setting.</param>
        /// <param name="allowItemFill">True for storage with hidden or scooped contents.</param>
        /// <returns>True if each configured count selects one usable step.</returns>
        internal static bool TryValidate(InventoryFillStep[] steps, out string warning, bool allowItemFill = false)
        {
            warning = "Fill steps are missing.";
            if (steps == null)
                return false;
            HashSet<int> counts = new HashSet<int>();
            foreach (InventoryFillStep step in steps)
            {
                // Set a fresh warning so an earlier valid step cannot clear this failure.
                warning = "Give each fill step a unique count of 0 or more and configure its flags.";
                if (step == null || step.Count < 0 || !counts.Add(step.Count) || step.Flags == null)
                    return false;
                switch (step.Mode)
                {
                    case InventoryFillMode.Appearance:
                        warning = "Configure the mesh and material changes for the Appearance step.";
                        if (step.Appearance == null || !step.Appearance.TryValidate(out warning))
                            return false;
                        break;
                    case InventoryFillMode.ActualItemFill when allowItemFill:
                        warning = "Configure the display pieces for the Actual Item Fill step.";
                        if (step.ItemFill == null || !step.ItemFill.TryValidate(step.Count, out warning))
                            return false;
                        break;
                    case InventoryFillMode.ActualItemFill:
                        warning = "Actual Item Fill requires a container with hidden contents or Scoop From Dispenser.";
                        return false;
                    default:
                        warning = "Choose Appearance or Actual Item Fill for each fill step.";
                        return false;
                }
                if (!step.Flags.TryValidate(out warning))
                    return false;
            }
            warning = string.Empty;
            return true;
        }

        /// <summary>Checks that the appearance steps point to renderers owned by this item.</summary>
        /// <param name="steps">Fill steps that passed settings validation.</param>
        /// <param name="item">Item whose hierarchy will receive the changes.</param>
        /// <param name="warning">Message shown when a target is missing or owned by another item.</param>
        /// <returns>True if all appearance steps can apply to this item.</returns>
        internal static bool CanBind(InventoryFillStep[] steps, ObjectItem item, out string warning)
        {
            warning = "A fill step points to a missing target or a different item. Pick the target again.";
            foreach (InventoryFillStep step in steps)
                if (step.Mode == InventoryFillMode.Appearance && !step.Appearance.CanBind(item))
                    return false;
            warning = string.Empty;
            return true;
        }

        #endregion

        #endregion
    }
}
