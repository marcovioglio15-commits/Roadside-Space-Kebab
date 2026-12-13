using CatOnASkateboard.StudioIdentity;
using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Chooses how the container receives items.</summary>
    public enum ContainerMode { StoreObjects, RefillDispenser, ScoopFromDispenser }
    /// <summary>Sets which items the container accepts, how many it holds and how they appear.</summary>
    [Serializable]
    public sealed class ContainerSettings
    {
        #region Fields

        [Header("Targeting")]
        [Tooltip("Range, aim and obstruction checks for the deposit action.")]
        public TransferTargetSettings Target = new TransferTargetSettings();
        [Header("Storage")]
        [Tooltip("Keep the original item, refill a linked dispenser or scoop while holding the container.")]
        public ContainerMode Mode;
        [Tooltip("Flags used to accept deposits and scoop portions.")]
        public ObjectFlag[] AllowedFlags = Array.Empty<ObjectFlag>();
        [Tooltip("Choose whether the item needs any listed flag or all of them.")]
        public ObjectFlagMatch Match;
        [Tooltip("Store any number of accepted objects.")]
        public bool Unlimited = true;
        [Tooltip("Maximum scoop portions, or stored items when Unlimited is off.")]
        [Range(1, 1000)]
        public int Capacity = 10;
        [Tooltip("Use the linked Dispenser's free spaces. It returns the original items placed here.")]
        public bool LimitToDispenserSpace;
        [Tooltip("Show stored items while their physics and interactions are paused.")]
        public bool KeepVisible;
        [Tooltip("Local position of the first stored object.")]
        public Vector3 Position;
        [Tooltip("Local rotation of visible stored items, in degrees.")]
        public Vector3 Rotation;
        [Tooltip("Local offset from one visible storage slot to the next.")]
        public Vector3 Spacing = new Vector3(0f, 0.2f, 0f);
        [Tooltip("Starting portions in Scoop From Dispenser.")]
        [Range(0, 1000)]
        public int InitialFill;
        [Tooltip("Most portions per scoop. The container's free space and available supply can reduce this.")]
        [Range(1, 32)]
        public int ScoopAmount = 1;
        [Tooltip("Movement and fill timing for Scoop From Dispenser.")]
        public ScoopAnimationSettings ScoopAnimation = new ScoopAnimationSettings();
        [Header("Fill Steps")]
        [Tooltip("Use the highest step reached by the fill count. Refill uses dispenser stock. Dispenser steps take priority on shared visuals.")]
        public InventoryFillStep[] FillSteps = Array.Empty<InventoryFillStep>();

        /// <summary>Whether deposits refill this object's dispenser.</summary>
        public bool RefillDispenser => Mode == ContainerMode.RefillDispenser;
        /// <summary>Whether the held container can scoop portions directly from a dispenser.</summary>
        public bool ScoopFromDispenser => Mode == ContainerMode.ScoopFromDispenser;
        /// <summary>Whether visual fill copies can represent scooped or hidden stored items.</summary>
        public bool SupportsItemFill => ScoopFromDispenser || Mode == ContainerMode.StoreObjects && !KeepVisible;

        #endregion

        #region Methods

        #region Validation

        /// <summary>Checks the active storage or scoop settings and their fill steps.</summary>
        /// <param name="warning">Receives the first setting to fix.</param>
        /// <returns>True when the selected mode and its settings pass.</returns>
        public bool TryValidate(out string warning)
        {
            // Scooping uses the held container's action instead of deposit targeting.
            warning = "Container targeting is missing.";
            if (!ScoopFromDispenser && (Target == null || !Target.TryValidate(out warning)))
                return false;
            if (!ObjectFlagRules.TryValidate(AllowedFlags, false, out warning))
                return false;
            if (!InventoryFillStep.TryValidate(FillSteps, out warning, SupportsItemFill))
                return false;
            // Check mode-specific limits, animation and visible item placement.
            if (Mode is not (ContainerMode.StoreObjects or ContainerMode.RefillDispenser or ContainerMode.ScoopFromDispenser))
                warning = "Choose a supported Container mode.";
            else if (Match is not (ObjectFlagMatch.Any or ObjectFlagMatch.All))
                warning = "Choose Any or All for the accepted flags.";
            else if (!RefillDispenser && (ScoopFromDispenser || !Unlimited) && Capacity <= 0)
                warning = "Container Capacity must be a positive whole number.";
            else if (ScoopFromDispenser && ScoopAmount is < 1 or > 32)
                warning = "Scoop Amount must be between 1 and 32.";
            else if (ScoopFromDispenser && (InitialFill < 0 || InitialFill > Capacity))
                warning = "Initial Fill must fit the Scoop Capacity.";
            else if (ScoopFromDispenser)
            {
                warning = "Assign Scoop Animation settings.";
                return ScoopAnimation != null && ScoopAnimation.TryValidate(out warning);
            }
            else if (Mode == ContainerMode.StoreObjects && (!InteractionValues.Finite(Position) || !InteractionValues.Finite(Rotation) || !InteractionValues.Finite(Spacing)))
                warning = "Enter valid numbers for storage position, rotation and spacing.";
            return warning.Length == 0;
        }

        #endregion

        #endregion
    }
}
