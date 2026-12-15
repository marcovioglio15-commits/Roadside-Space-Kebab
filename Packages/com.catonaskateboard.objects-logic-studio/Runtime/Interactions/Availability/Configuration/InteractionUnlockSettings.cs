using System;
using CatOnASkateboard.StudioIdentity;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Identifies the start, completion or a step reached by an interaction.</summary>
    public enum InteractionMoment { Started, Completed, Progressed }
    /// <summary>Chooses an interaction signal or a player action for a condition.</summary>
    public enum UnlockTrigger { Interaction, InputAction }
    /// <summary>Lists the availability changes an unlock rule can make.</summary>
    public enum InteractionAvailabilityChange { Unlock, Lock, Replace }

    /// <summary>Sets which event or button a rule counts toward its next change.</summary>
    [Serializable]
    public sealed class InteractionUnlockCondition
    {
        #region Fields

        [Header("Condition")]
        [Tooltip("Count an interaction event or a player button press.")]
        public UnlockTrigger Trigger;
        [Tooltip("Interaction whose signal counts toward this condition.")]
        public ObjectInteraction Source;
        [Tooltip("Started counts when the interaction begins. Completed counts when the result is ready.")]
        public InteractionMoment Moment = InteractionMoment.Completed;
        [Tooltip("Optional dialogue entry that counts toward completion.")]
        public DialogueStepReference Step = new DialogueStepReference();
        [Tooltip("Button action to find in the player's active input setup.")]
        public InputActionReference Action;
        [Tooltip("Maximum distance in metres from the player to the target when this button is pressed.")]
        [Range(0.1f, 20f)]
        public float Distance = 3f;
        [Tooltip("Number of matching events or presses needed per cycle.")]
        [Range(1, 100)]
        public int Count = 1;
        [Tooltip("Count only matching items consumed by a completed Modify By Contact rule.")]
        public bool FilterConsumed;
        [Tooltip("Count the receipt once if the consumed item has any of these flags.")]
        public ObjectFlag[] ConsumedFlags = Array.Empty<ObjectFlag>();

        #endregion

        #region Properties

        /// <summary>Whether the source can supply a consumption receipt for this condition.</summary>
        public bool SupportsConsumption => Trigger == UnlockTrigger.Interaction && Moment == InteractionMoment.Completed
            && Source is ObjectContactModifier contact && contact.Settings.ConsumesAny;

        #endregion
    }

    /// <summary>Sets the target, operation and conditions for an availability rule.</summary>
    [Serializable]
    public sealed class InteractionUnlockSettings
    {
        #region Fields

        [Header("Availability")]
        [Tooltip("Unlock releases the target. Lock blocks it. Replace releases another interaction of the same type.")]
        public InteractionAvailabilityChange Operation;
        [Tooltip("In Unlock mode, block the target until the rule first completes.")]
        public bool InitiallyLocked = true;
        [Tooltip("Reset the condition counts after each success so the rule can run again.")]
        public bool Repeat;
        [Tooltip("Release this Lock and reset its counts when the Scoop Only supply runs out. Use Started events with OR.")]
        public bool ReleaseOnEmptyScoop;
        [Tooltip("Existing interaction to unlock, lock or replace.")]
        public ObjectInteraction Target;
        [Tooltip("Incoming interaction of the same type. Replace keeps it locked until the swap.")]
        public ObjectInteraction Replacement;
        [Tooltip("Choose AND to wait for every condition. Choose OR to apply after any one.")]
        public bool RequireAll = true;
        [Tooltip("Events and button presses that count toward the availability change.")]
        public InteractionUnlockCondition[] Conditions = Array.Empty<InteractionUnlockCondition>();

        #endregion

        #region Methods

        #region Validation

        /// <summary>Checks the rule targets, condition sources, actions and distances.</summary>
        /// <param name="root">Prefab root containing this unlock rule.</param>
        /// <param name="warning">Receives the first invalid or missing condition.</param>
        /// <returns>True when the target and every condition are usable.</returns>
        public bool TryValidate(Transform root, out string warning)
        {
            // Keep the targets and interaction sources within the same prefab instance.
            warning = string.Empty;
            if (Operation is not (InteractionAvailabilityChange.Unlock or InteractionAvailabilityChange.Lock or InteractionAvailabilityChange.Replace))
                warning = "Choose Unlock, Lock or Replace.";
            else if (!IsLocal(Target, root))
                warning = "Select an existing interaction in this prefab as the target.";
            else if (Operation == InteractionAvailabilityChange.Replace
                && (!IsLocal(Replacement, root) || Replacement == Target || !IsSameKind(Target, Replacement)))
                warning = "Select a different existing interaction of the same type in this prefab as the replacement.";
            else if (Conditions == null || Conditions.Length == 0)
                warning = "Add at least one availability condition.";
            else if (ReleaseOnEmptyScoop && (Operation != InteractionAvailabilityChange.Lock
                || RequireAll && Conditions.Length > 1 || Array.Exists(Conditions, condition => condition is not
                    { Trigger: UnlockTrigger.Interaction, Moment: InteractionMoment.Started, Source: ObjectDispenser { Settings: { ScoopOnly: true } } })))
                warning = "Release On Empty Scoop requires Lock with OR conditions from Scoop Only Started events.";
            else
                foreach (InteractionUnlockCondition condition in Conditions)
                {
                    if (condition == null || condition.Count < 1 || condition.Trigger is not (UnlockTrigger.Interaction or UnlockTrigger.InputAction))
                        warning = "Choose a supported condition with a count of at least one.";
                    else
                        switch (condition.Trigger)
                        {
                            case UnlockTrigger.Interaction:
                                if (!IsLocal(condition.Source, root)
                                    || Operation == InteractionAvailabilityChange.Unlock && InitiallyLocked && condition.Source == Target
                                    || Operation == InteractionAvailabilityChange.Replace && condition.Source == Replacement
                                    || condition.Moment is not (InteractionMoment.Started or InteractionMoment.Completed))
                                    warning = "Choose a valid event from an existing interaction that this rule does not initially lock.";
                                else if (condition.FilterConsumed && (!condition.SupportsConsumption
                                    || !ObjectFlagRules.TryValidate(condition.ConsumedFlags, false, out warning)))
                                    warning = "Consumed Flags requires a completed Modify By Contact with Consume and at least one valid flag.";
                                else if (condition.Moment == InteractionMoment.Completed)
                                {
                                    warning = "Choose full completion or a dialogue step for this condition.";
                                    if (condition.Step == null || !condition.Step.TryValidate(condition.Source, out warning))
                                        return false;
                                }
                                break;
                            case UnlockTrigger.InputAction:
                                if (condition.FilterConsumed || condition.Action == null || condition.Action.action is not { type: InputActionType.Button }
                                    || !InteractionValues.Positive(condition.Distance))
                                    warning = "Assign a Button action and a positive finite activation distance.";
                                break;
                        }
                    if (warning.Length > 0)
                        break;
                }
            return warning.Length == 0;
        }

        /// <summary>Checks that an interaction belongs to this rule's prefab instance.</summary>
        /// <param name="feature">Existing target or condition source.</param>
        /// <param name="root">Root of the prefab containing the rule.</param>
        /// <returns>True for an ordinary interaction belonging to this prefab instance.</returns>
        internal static bool IsLocal(ObjectInteraction feature, Transform root)
        {
            return feature != null && feature is not ObjectInteractionUnlock && feature.transform.root == root;
        }

        /// <summary>Checks that Replace pairs two interactions of the same type.</summary>
        /// <param name="first">Outgoing interaction selected in the rule.</param>
        /// <param name="second">Proposed incoming interaction.</param>
        /// <returns>True when both components implement the same interaction type.</returns>
        public static bool IsSameKind(ObjectInteraction first, ObjectInteraction second)
        {
            // Shared component families still distinguish Grab from Drop and Dialogue from Contact.
            return first switch
            {
                ObjectHover => second is ObjectHover,
                ObjectSingleInteraction single => second is ObjectSingleInteraction other && single.Kind == other.Kind,
                ObjectExtendedInteraction extended when extended is not ObjectInteractionUnlock =>
                    second is ObjectExtendedInteraction other && extended.Kind == other.Kind,
                _ => false
            };
        }

        #endregion

        #endregion
    }
}
