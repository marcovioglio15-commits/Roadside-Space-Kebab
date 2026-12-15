using CatOnASkateboard.StudioIdentity;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Applies the visuals and flags for the current container and dispenser fill steps.</summary>
    internal sealed class InventoryFillRun
    {
        #region State

        private readonly InventoryFillStep[][] steps;
        private readonly ItemAppearanceChanges[][] changes;
        private readonly int[] selected = { -1, -1 };
        private readonly ObjectIdentity identity;
        private readonly ObjectInteraction[] owners;

        #endregion

        #region Methods

        #region Binding

        /// <summary>Stores the prepared steps and the cards that own each set of changes.</summary>
        /// <param name="configuration">Container and dispenser fill steps.</param>
        /// <param name="prepared">Appearance changes ready to apply for each step.</param>
        /// <param name="item">Item whose identity receives the step flags.</param>
        /// <param name="container">Card that tracks stored items.</param>
        /// <param name="dispenser">Card that tracks remaining stock.</param>
        private InventoryFillRun(InventoryFillStep[][] configuration, ItemAppearanceChanges[][] prepared, ObjectItem item,
            ObjectContainer container, ObjectDispenser dispenser)
        {
            steps = configuration;
            changes = prepared;
            identity = item.Identity;
            owners = new ObjectInteraction[] { container, dispenser };
        }

        /// <summary>Prepares both cards' fill steps against the same original appearance.</summary>
        /// <param name="item">Item whose appearance and flags will change.</param>
        /// <param name="container">Storage card, if present.</param>
        /// <param name="dispenser">Supply card, if present.</param>
        /// <param name="run">Fill state shared by both cards after setup.</param>
        /// <param name="warning">First invalid step or missing target.</param>
        /// <returns>True if all steps were prepared.</returns>
        internal static bool TryCreate(ObjectItem item, ObjectContainer container, ObjectDispenser dispenser,
            out InventoryFillRun run, out string warning)
        {
            run = null;
            InventoryFillStep[][] configuration = { container?.Settings.FillSteps ?? System.Array.Empty<InventoryFillStep>(),
                dispenser != null && dispenser.Settings.SupportsSteps
                    ? dispenser.Settings.FillSteps : System.Array.Empty<InventoryFillStep>() };
            ItemAppearanceChanges[][] prepared = new ItemAppearanceChanges[2][];
            // Read the original meshes before either card applies a step.
            for (int group = 0; group < configuration.Length; group++)
            {
                if (!InventoryFillStep.TryValidate(configuration[group], out warning, group == 0 && container != null && container.Settings.SupportsItemFill))
                    return false;
                prepared[group] = new ItemAppearanceChanges[configuration[group].Length];
                for (int index = 0; index < prepared[group].Length; index++)
                    if (configuration[group][index].Mode == InventoryFillMode.Appearance
                        && !ItemAppearanceChanges.TryPrepare(item, configuration[group][index].Appearance, out prepared[group][index], out warning))
                        return false;
            }
            run = new InventoryFillRun(configuration, prepared, item, container, dispenser);
            warning = string.Empty;
            return true;
        }

        #endregion

        #region Counts

        /// <summary>Refreshes display pieces and changes appearance and flags when a fill step changes.</summary>
        /// <param name="stored">Items currently stored in the container.</param>
        /// <param name="remaining">Items left in the dispenser. Use minus one to skip its steps.</param>
        internal void Update(int stored, int remaining)
        {
            int container = Select(steps[0], stored);
            int dispenser = Select(steps[1], remaining);
            if (owners[0] is ObjectContainer receiver)
                receiver.RefreshItemFill(container);
            if (container == selected[0] && dispenser == selected[1])
                return;
            // Undo the old steps and announce flag changes once both new steps are in place.
            using ObjectIdentityChangeScope scope = identity.GroupChanges();
            Restore();
            selected[0] = container;
            selected[1] = dispenser;
            for (int group = 0; group < selected.Length; group++)
                if (selected[group] >= 0)
                {
                    changes[group][selected[group]]?.Commit();
                    InventoryFlagSettings flags = steps[group][selected[group]].Flags;
                    if (flags.Mode != InventoryFlagMode.KeepBase)
                        identity.SetState(owners[group], flags.Mode == InventoryFlagMode.Replace, flags.Flags,
                            flags.Mode == InventoryFlagMode.AddRemove ? flags.Remove : System.Array.Empty<ObjectFlag>(), group);
                }
        }

        /// <summary>Restores the original look and removes flags set by fill steps.</summary>
        internal void Restore()
        {
            using ObjectIdentityChangeScope scope = identity.GroupChanges();
            // Undo the dispenser first. It applied last and can share a target with the container.
            for (int group = selected.Length - 1; group >= 0; group--)
            {
                if (selected[group] >= 0)
                    changes[group][selected[group]]?.Restore();
                if (owners[group] != null)
                    identity.RemoveState(owners[group]);
                selected[group] = -1;
            }
        }

        /// <summary>Picks the highest fill count reached, even if the steps are out of order.</summary>
        /// <param name="configuration">One card's fill steps.</param>
        /// <param name="count">Current item count, or a negative number to skip the steps.</param>
        /// <returns>Step index, or minus one if the count is below every step.</returns>
        private static int Select(InventoryFillStep[] configuration, int count)
        {
            int selected = -1;
            for (int index = 0; index < configuration.Length; index++)
                if (configuration[index].Count <= count && (selected < 0 || configuration[index].Count > configuration[selected].Count))
                    selected = index;
            return selected;
        }

        #endregion

        #endregion
    }
}
