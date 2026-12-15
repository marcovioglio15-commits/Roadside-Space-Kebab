using System;
using CatOnASkateboard.StudioIdentity;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Sets the contact rules and the targeting, magnets, pricing and sounds they share.</summary>
    [Serializable]
    public sealed class ContactModificationSettings
    {
        #region Fields

        [Header("Modifications")]
        [Tooltip("Rules checked in list order. Each sets its own flags, timing and effects.")]
        public ContactModificationDefinition[] Modifications = Array.Empty<ContactModificationDefinition>();
        [Tooltip("Range and aim checks when a snapped or docked item waits for a button press.")]
        public TransferTargetSettings Target = new TransferTargetSettings();
        [Tooltip("Magnet slots that can hold matching items while the rule runs.")]
        public ContactMagnetSettings MagnetLock = new ContactMagnetSettings();
        [Tooltip("Lower the dispenser and its stock together. The stock stays down as the dispenser returns.")]
        public ContactScoopAnimationSettings ScoopAnimation = new ContactScoopAnimationSettings();

        [Header("Consumption")]
        [Tooltip("Wait for a local dialogue or step before starting rules that consume an item.")]
        public ContactDialogueGate ConsumeOn = new ContactDialogueGate();
        [Tooltip("Collect recipe and order prices and choose when to show them on the HUD.")]
        public ContactPriceSettings Price = new ContactPriceSettings();
        [Header("Modification Audio")]
        [Tooltip("Play frying audio while a timed visual rule is in progress.")]
        public bool FryingSound;
        [Tooltip("Loop sfx_ovenON while any timed rule is in progress.")]
        public bool OvenSound;

        #endregion

        #region Properties

        /// <summary>Whether a timed visual rule can play frying audio.</summary>
        public bool SupportsFrying => HasTimedRule(true);
        /// <summary>Whether a timed rule can play oven audio.</summary>
        public bool SupportsOven => HasTimedRule(false);

        /// <summary>Whether a snap or magnet rule needs a confirmation button.</summary>
        public bool RequiresInput => Modifications != null && Array.Exists(Modifications,
            definition => definition != null && definition.Settings?.Preparation is { RequireInput: true } preparation && (preparation.Snap || MagnetLock is { Enabled: true }));

        /// <summary>Whether a lasting rule consumes the contacted item and keeps the owner.</summary>
        public bool ConsumesOther => Modifications != null && Array.Exists(Modifications,
            definition => definition != null && definition.Settings != null && !definition.Settings.WhileContact
                && definition.Settings.Other != null && definition.Settings.Other.Consume && definition.Settings.Self != null && !definition.Settings.Self.Consume);
        /// <summary>Whether a rule consumes either participant.</summary>
        public bool ConsumesAny => Modifications != null && Array.Exists(Modifications,
            definition => definition != null && definition.Settings != null
                && (definition.Settings.Self != null && definition.Settings.Self.Consume || definition.Settings.Other != null && definition.Settings.Other.Consume));
        /// <summary>Shortest rule duration used to check shared timing settings.</summary>
        public float MinimumDuration
        {
            get
            {
                float duration = float.PositiveInfinity;
                if (Modifications != null)
                    foreach (ContactModificationDefinition definition in Modifications)
                        if (definition != null && definition.Settings != null)
                            duration = Mathf.Min(duration, definition.Settings.Duration);
                return float.IsPositiveInfinity(duration) ? 0f : duration;
            }
        }

        #endregion

        #region Methods
        #region Audio

        /// <summary>Checks whether a rule has a timed interval for process audio.</summary>
        /// <param name="appearanceOnly">Whether flag-only rules are excluded.</param>
        /// <returns>True when a matching timed modification exists.</returns>
        private bool HasTimedRule(bool appearanceOnly)
        {
            if (Modifications != null)
                foreach (ContactModificationDefinition definition in Modifications)
                    if (definition?.Settings is ContactModificationRule rule && rule.Duration > 0f && (!appearanceOnly || !rule.IdentityOnly))
                        return true;
            return false;
        }

        #endregion
        #region Validation

        /// <summary>Checks the rule list and the shared settings the rules use.</summary>
        /// <param name="warning">Receives the first invalid modification and its array position.</param>
        /// <returns>True when the rule list and required shared settings pass.</returns>
        public bool TryValidate(out string warning)
        {
            if (ScoopAnimation != null && !ScoopAnimation.TryValidate(out warning))
                return false;

            warning = "Add at least one flag-filtered contact modification.";
            if (Modifications == null || Modifications.Length == 0)
                return false;
            for (int index = 0; index < Modifications.Length; index++)
            {
                if (Modifications[index] == null)
                {
                    warning = $"Assign a definition to modification {index + 1} or remove the entry.";
                    return false;
                }
                if (!Modifications[index].TryValidate(out warning))
                {
                    warning = $"Modification {index + 1}. {warning}";
                    return false;
                }
                // A repeated definition would apply the same changes twice.
                for (int previous = 0; previous < index; previous++)
                    if (Modifications[previous] == Modifications[index])
                    {
                        warning = $"Modification {index + 1} repeats '{Modifications[index].name}' from entry {previous + 1}. Assign each definition once.";
                        return false;
                    }
            }
            // Only consuming rules need price settings and a consumption gate.
            warning = "Price collection settings are missing.";
            if (ConsumesAny && (Price == null || !Price.TryValidate(null, out warning)))
                return false;
            warning = string.Empty;
            if (ConsumesAny && (ConsumeOn == null || ConsumeOn.Enabled && (string.IsNullOrWhiteSpace(ConsumeOn.DialogueName) || ConsumeOn.Occurrence < 0)))
            {
                warning = "Select the local Dialogue that enables consumption.";
                return false;
            }
            if (MagnetLock is { Enabled: true, WhenOccupied: ContactMagnetOverflow.ShareNearestCompletion }
                && Array.Exists(Modifications, definition => !definition.Settings.SupportsMagnetParallel && !definition.Settings.IdentityOnly))
            {
                warning = "Shared magnets can only run independent changes on contacted items. Owner effects and consumption need an exclusive slot.";
                return false;
            }
            warning = "Assign contact magnet settings.";
            if (MagnetLock == null || !MagnetLock.TryValidate(out warning))
                return false;
            if (!RequiresInput)
                return true;
            warning = "Assign targeting settings for contact confirmation.";
            return Target != null && Target.TryValidate(out warning);
        }

        #endregion
        #endregion
    }
    /// <summary>Sets the dispenser's batch movement and the flags it waits for before returning.</summary>
    [Serializable]
    public sealed class ContactScoopAnimationSettings
    {
        #region Fields

        [Header("Batch Motion")]
        [Tooltip("Local poses for lowering the dispenser and stock. Portions stay at State B during the return.")]
        public ContactPreparationSettings Motion = new ContactPreparationSettings { Return = true };

        [Tooltip("Each remaining portion needs any of these flags before the dispenser returns.")]
        public ObjectFlag[] ReadyFlags = Array.Empty<ObjectFlag>();

        #endregion
        #region Methods
        #region Validation

        /// <summary>Checks the dispenser root motion and the flags that release its return.</summary>
        /// <param name="warning">Receives the first pose or flag setting to fix.</param>
        /// <returns>True when motion is off or its settings pass.</returns>
        internal bool TryValidate(out string warning)
        {
            warning = string.Empty;
            if (Motion == null || !Motion.Animate)
                return true;
            // Batch movement uses a local animation and return on the dispenser root.
            if (Motion.Snap || Motion.AnimateOther || Motion.RequireInput || !Motion.Return || !string.IsNullOrEmpty(Motion.Path)
                || Motion.AnimationSpace != ContactPoseSpace.Owner)
            {
                warning = "Use owner-local keyframes on the dispenser root with a return pose.";
                return false;
            }
            return Motion.TryValidate(out warning) && ObjectFlagRules.TryValidate(ReadyFlags, false, out warning);
        }

        #endregion
        #endregion
    }

}
