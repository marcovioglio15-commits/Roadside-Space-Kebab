using System;
using CatOnASkateboard.PlayerStudio;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Chooses which stock count controls the dispenser's appearance.</summary>
    public enum DispenseStepCounter { Remaining, Dispensed }

    /// <summary>Chooses how the player receives items from the dispenser.</summary>
    public enum DispenseMode { ToHand, SingleOutput, ContinuousOutput, ScoopOnly }

    /// <summary>Sets the dispenser's supply, output modes and stock changes.</summary>
    [Serializable]
    public sealed class DispenserSettings
    {
        #region Fields

        private const int maximumOutputsPerShot = 32;

        [Header("Targeting")]
        [Tooltip("Range, aim and obstruction checks for the targeting action.")]
        public TransferTargetSettings Target = new TransferTargetSettings();
        [Header("Supply")]
        [Tooltip("Dispense the original items stored in this object's Container. Empty storage stops dispensing.")]
        public bool UseContainer;
        [Tooltip("Prefab for new outputs or portions shown in Scoop Only.")]
        public GameObject Prefab;
        [Tooltip("Where scoop portions float and how the visible stock changes.")]
        public ScoopDisplaySettings ScoopDisplay = new ScoopDisplaySettings();
        [Tooltip("Allow unlimited stock. Turn off to set a stock count or linked storage capacity.")]
        public bool Unlimited = true;
        [Tooltip("Starting prefab stock or storage capacity when dispensing from a Container.")]
        [Range(1, 1000)]
        public int Stock = 1;
        [Tooltip("For finite hand and world output modes. Remove the dispenser when empty and the current transfer ends.")]
        public bool DestroyWhenEmpty;
        [Header("Audio")]
        [Tooltip("Play sfx_ingredientbox when stock is withdrawn. Outputs in the same frame share the cue.")]
        public bool DispenseSound;
        [Tooltip("Play the dispense sound when a weapon hit triggers the withdrawal.")]
        public bool IndirectDispenseSound = true;
        [Header("Output")]
        [Tooltip("Send stock to the hand, release it at an outlet or let a held container scoop it.")]
        public DispenseMode Mode;
        [Tooltip("Use a different output mode for the required tool's own action or a weapon hit.")]
        public bool SeparateToolOutput;
        [Tooltip("Output mode for the required tool's action or weapon hit.")]
        public DispenseMode ToolMode = DispenseMode.ContinuousOutput;
        [Tooltip("Seconds between outputs while the action is held. The first output is immediate. Pausing stops the timer.")]
        [Range(0.02f, 30f)]
        public float Interval = 0.25f;
        [Tooltip("Items released in one hit from the required weapon in Continuous Output.")]
        [Range(1, maximumOutputsPerShot)]
        public int OutputsPerShot = 1;
        [Tooltip("Spread shot outputs outward with lift and spin.")]
        public bool ScatterShotOutputs = true;
        [Tooltip("Scale how far scattered items travel. One keeps the normal launch distance.")]
        [Range(0.001f, 4f)]
        public float ScatterDistanceMultiplier = 1f;
        [Tooltip("Local output poses. Each item picks one outlet at random.")]
        public DispenserOutlet[] Outlets = { new DispenserOutlet() };
        [Tooltip("Seconds to move from the dispenser to the carry pose. Overrides the item's pickup time.")]
        [Range(0.01f, 3f)]
        public float PickupDuration = 0.35f;
        [Tooltip("Local rotation in degrees used before the item moves into the carry pose.")]
        public Vector3 OutputRotation;
        [Header("Fill Steps")]
        [Tooltip("Use remaining stock or the total dispensed to choose the appearance step.")]
        public DispenseStepCounter StepCounter;
        [Tooltip("Appearance steps selected by the stock counter. Refilling can reverse a step based on remaining stock.")]
        public InventoryFillStep[] FillSteps = Array.Empty<InventoryFillStep>();
        /// <summary>Whether this supply mode can use appearance steps.</summary>
        public bool SupportsSteps => !ScoopOnly && (StoredSupply || !Unlimited || StepCounter == DispenseStepCounter.Dispensed);
        /// <summary>Whether stock is displayed for held containers to scoop.</summary>
        public bool ScoopOnly => Mode == DispenseMode.ScoopOnly;
        /// <summary>Whether the dispenser releases items from its linked Container.</summary>
        public bool StoredSupply => !ScoopOnly && UseContainer;

        #endregion

        #region Methods

        #region Output

        /// <summary>Checks whether the required tool can use its own output mode.</summary>
        /// <param name="mode">Output mode used by the targeting action.</param>
        /// <param name="requirement">Dispenser tool filter.</param>
        /// <param name="tool">Tool chosen by a Specific filter.</param>
        /// <returns>True for hand or world output with a specific tool assigned.</returns>
        public static bool CanSeparateToolOutput(DispenseMode mode, InteractionToolMode requirement, PlayerTool tool)
        {
            return (mode == DispenseMode.ToHand || UsesWorldOutput(mode)) && requirement == InteractionToolMode.Specific && tool != null;
        }

        /// <summary>Checks whether the mode releases items at an outlet.</summary>
        /// <param name="mode">Output mode used for the current route.</param>
        /// <returns>True for single or continuous world output.</returns>
        public static bool UsesWorldOutput(DispenseMode mode) => mode is DispenseMode.SingleOutput or DispenseMode.ContinuousOutput;

        /// <summary>Checks whether one weapon hit can release a batch of items.</summary>
        /// <param name="mode">Dispenser output mode.</param>
        /// <param name="requirement">Tool restriction used by the interaction.</param>
        /// <param name="tool">Tool asset selected by the Specific restriction.</param>
        /// <returns>True for Continuous Output with a specific tool that uses impact interactions.</returns>
        public static bool UsesWeaponBatch(DispenseMode mode, InteractionToolMode requirement, PlayerTool tool)
        {
            return mode == DispenseMode.ContinuousOutput && requirement == InteractionToolMode.Specific && tool != null && tool.UsesImpactInteractions;
        }

        #endregion

        #region Validation

        /// <summary>Checks the prefab chosen for automatic restock, when one is assigned.</summary>
        /// <param name="warning">Receives a warning when the prefab root or required components are missing.</param>
        /// <returns>True when no replacement is needed or the replacement can be used.</returns>
        private bool ValidateRestock(out string warning)
        {
            warning = string.Empty;
            GameObject prefab = ScoopDisplay.RestockPrefab;
            if (ScoopDisplay.RestockForNewContainer && prefab != null && (prefab.scene.IsValid() || prefab.transform.parent != null
                || !prefab.activeSelf || !prefab.TryGetComponent(out ObjectItem _) || !prefab.TryGetComponent(out CatOnASkateboard.StudioIdentity.ObjectIdentity _)))
                warning = "Choose an active restock prefab root with Object Item and Object Identity.";
            return warning.Length == 0;
        }

        /// <summary>Checks targeting, stock and the output modes this preset uses.</summary>
        /// <param name="warning">Receives the first prefab or setting to fix.</param>
        /// <param name="requirement">Tool filter to check for separate output and weapon batches.</param>
        /// <returns>True when the active supply and output settings pass.</returns>
        public bool TryValidate(out string warning, InteractionToolRequirement requirement = null)
        {
            // The dispenser component checks the Container link on the destination object.
            warning = "Dispenser targeting is missing.";
            if (Target == null || !Target.TryValidate(out warning))
                return false;
            if (ScoopOnly)
            {
                warning = "Choose an active prefab root with Object Item and configure its floating display.";
                return Prefab != null && !Prefab.scene.IsValid() && Prefab.transform.parent == null && Prefab.activeSelf
                    && Prefab.GetComponent<ObjectItem>() != null && ScoopDisplay != null
                    && ScoopDisplay.TryValidate(Unlimited ? ScoopDisplay.VisibleCount : Stock, out warning)
                    && ValidateRestock(out warning);
            }
            if (SupportsSteps && !InventoryFillStep.TryValidate(FillSteps, out warning))
                return false;
            if (StepCounter is not (DispenseStepCounter.Remaining or DispenseStepCounter.Dispensed))
            {
                warning = "Choose a supported dispense step counter.";
                return false;
            }
            warning = "Select a supported dispenser output mode.";
            if (Mode is not (DispenseMode.ToHand or DispenseMode.SingleOutput or DispenseMode.ContinuousOutput or DispenseMode.ScoopOnly))
                return false;
            // Check the targeting and tool modes together because they share stock and outlets.
            bool separate = SeparateToolOutput && requirement != null && CanSeparateToolOutput(Mode, requirement.Mode, requirement.Tool);
            DispenseMode toolOutput = separate ? ToolMode : Mode;
            if (separate && toolOutput != DispenseMode.ToHand && !UsesWorldOutput(toolOutput))
                return false;
            if (requirement != null && UsesWeaponBatch(toolOutput, requirement.Mode, requirement.Tool))
            {
                if (OutputsPerShot is < 1 or > maximumOutputsPerShot)
                {
                    warning = "Outputs Per Shot must be between 1 and " + maximumOutputsPerShot + ".";
                    return false;
                }
                if (ScatterShotOutputs && (!float.IsFinite(ScatterDistanceMultiplier) || ScatterDistanceMultiplier is < 0.001f or > 4f))
                {
                    warning = "Set Scatter Distance Multiplier from 0.001 to 4.";
                    return false;
                }
            }
            if (UsesWorldOutput(Mode) || UsesWorldOutput(toolOutput))
            {
                warning = "Add at least one outlet with a valid pose. Held Continuous Output also needs a positive interval.";
                bool usesInterval = Mode == DispenseMode.ContinuousOutput
                    || toolOutput == DispenseMode.ContinuousOutput && requirement?.Tool?.UsesImpactInteractions != true;
                if (Outlets == null || Outlets.Length == 0 || usesInterval && !InteractionValues.Positive(Interval))
                    return false;
                foreach (DispenserOutlet outlet in Outlets)
                    if (outlet is not { IsValid: true })
                        return false;
            }
            warning = string.Empty;
            if ((Mode == DispenseMode.ToHand || toolOutput == DispenseMode.ToHand)
                && (!InteractionValues.Positive(PickupDuration) || !InteractionValues.Finite(OutputRotation)))
                warning = "Use a positive pickup duration and a valid output rotation.";
            else if (!Unlimited && Stock <= 0)
                warning = "Dispenser Stock must be a positive whole number.";
            else if (!StoredSupply && !ScoopOnly && (Prefab == null || Prefab.scene.IsValid() || Prefab.transform.parent != null || !Prefab.activeSelf))
                warning = "Choose an active prefab root for supply.";
            else if (!StoredSupply && !ScoopOnly && (!Prefab.TryGetComponent(out ObjectGrab grab) || !grab.enabled))
                warning = "Choose an active prefab root with an enabled Grab.";
            else if (!StoredSupply && !ScoopOnly)
                return Prefab.GetComponent<ObjectGrab>().TryValidate(out warning);
            return warning.Length == 0;
        }

        #endregion

        #endregion
    }
}
