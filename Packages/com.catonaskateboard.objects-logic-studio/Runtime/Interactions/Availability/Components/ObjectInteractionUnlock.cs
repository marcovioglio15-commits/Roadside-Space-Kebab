using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Locks, unlocks or replaces an interaction after the configured signals or actions.</summary>
    [DefaultExecutionOrder(-10000)]
    [AddComponentMenu("Objects Logic Studio/Unlock Interaction")]
    public sealed class ObjectInteractionUnlock : ObjectExtendedInteraction
    {
        #region Serialized Fields

        [Header("Availability Rule")]
        [Tooltip("Choose the target and conditions. Re-enabling resets this rule and its locks.")]
        [SerializeField]
        private InteractionUnlockSettings settings = new InteractionUnlockSettings();

        #endregion

        #region State

        private ObjectInteraction lockedTarget;
        private ObjectDispenser lockingSupply;
        private ObjectInteraction replacementTarget;
        private int[] counts;
        private InteractionButton[] buttons;
        private bool ready;
        private bool applying;

        #endregion

        #region Properties

        /// <summary>Availability settings applied by this rule.</summary>
        public InteractionUnlockSettings Settings => settings;
        /// <summary>Whether this rule has applied its Unlock, Lock or Replace operation during this activation.</summary>
        public bool IsApplied { get; private set; }
        /// <summary>Whether this rule's applied lock is still on the target.</summary>
        internal bool HasAppliedLock => lockedTarget != null && lockedTarget.HasRuleLock(this);
        /// <summary>Interaction type used by the workspace and action router.</summary>
        public override ExtendedInteractionKind Kind => ExtendedInteractionKind.Unlock;

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Sets the initial locks and registers the rule for input.</summary>
        private void OnEnable()
        {
            if (InteractionRuntimeState.IsStaging)
                return;
            Initialize();
            InteractionUnlockRegistry.Register(this);
        }

        /// <summary>Stops listening and releases the locks owned by this rule.</summary>
        private void OnDisable()
        {
            if (InteractionRuntimeState.IsStaging)
                return;
            ObjectInteraction.Signaled -= Observe;
            InteractionUnlockRegistry.Unregister(this);
            ReleaseLocks();
        }

        /// <summary>Revalidates the rule, sets its starting locks and resets its condition counts.</summary>
        internal void Initialize()
        {
            // Release old locks before finding the current target and replacement.
            ObjectInteraction.Signaled -= Observe;
            ObjectInteraction.Signaled += Observe;
            ReleaseLocks();
            IsApplied = false;
            applying = false;
            ready = TryValidate(out string warning);
            lockedTarget = settings != null && InteractionUnlockSettings.IsLocal(settings.Target, transform.root) ? settings.Target : null;
            replacementTarget = settings != null && settings.Operation == InteractionAvailabilityChange.Replace
                && InteractionUnlockSettings.IsLocal(settings.Replacement, transform.root)
                && settings.Replacement != lockedTarget && InteractionUnlockSettings.IsSameKind(lockedTarget, settings.Replacement)
                ? settings.Replacement : null;
            ApplyLocks();
            if (!ready)
            {
                Debug.LogWarning(warning, this);
                return;
            }
            counts = new int[settings.Conditions.Length];
            buttons = new InteractionButton[settings.Conditions.Length];
        }

        /// <summary>Releases rule locks from both interactions and unhooks the dispenser.</summary>
        private void ReleaseLocks()
        {
            BindSupply(null);
            // Other rules can still hold their own locks on these interactions.
            if (lockedTarget != null)
            {
                lockedTarget.SetLocked(this, false);
                lockedTarget.ReleaseRuleLock(this);
            }
            if (replacementTarget != null)
            {
                replacementTarget.SetLocked(this, false);
                replacementTarget.ReleaseRuleLock(this);
            }
            lockedTarget = replacementTarget = null;
        }

        /// <summary>Listens for this rule's active supply to run out.</summary>
        /// <param name="source">Supply whose next empty boundary releases this lock.</param>
        private void BindSupply(ObjectDispenser source)
        {
            if (lockingSupply == source)
                return;
            if (lockingSupply != null)
                lockingSupply.ScoopEmptied -= ReleaseEmptySupply;
            lockingSupply = source;
            if (lockingSupply != null)
                lockingSupply.ScoopEmptied += ReleaseEmptySupply;
        }

        /// <summary>Releases this lock and resets its counts when the watched supply runs out.</summary>
        /// <param name="source">Dispenser that no longer has stock or a pending transfer.</param>
        private void ReleaseEmptySupply(ObjectDispenser source)
        {
            if (source != lockingSupply)
                return;
            BindSupply(null);
            if (lockedTarget != null)
                lockedTarget.ReleaseRuleLock(this);
            IsApplied = false;
            System.Array.Clear(counts, 0, counts.Length);
        }

        /// <summary>Sets the initial locks for Unlock and Replace from the rule's current phase.</summary>
        private void ApplyLocks()
        {
            // Unlock can start with the target locked. Replace starts with the incoming interaction locked.
            if (lockedTarget != null)
                lockedTarget.SetLocked(this, settings.Operation switch
                {
                    InteractionAvailabilityChange.Unlock => settings.InitiallyLocked && !IsApplied,
                    _ => false
                });
            if (replacementTarget != null)
                replacementTarget.SetLocked(this, !IsApplied);
        }

        #endregion

        #region Conditions

        /// <summary>Checks the rule settings against the prefab instance that owns them.</summary>
        /// <param name="warning">Receives the first invalid reference or setting.</param>
        /// <returns>True when every condition is usable.</returns>
        public override bool TryValidate(out string warning)
        {
            warning = "Configure an existing target and at least one availability condition.";
            return settings != null && settings.TryValidate(transform.root, out warning);
        }

        /// <summary>Saves the condition counts before the object goes into storage.</summary>
        /// <returns>A detached progress snapshot, or null for an uninitialized rule.</returns>
        internal int[] CaptureStoredProgress()
        {
            return counts != null ? (int[])counts.Clone() : null;
        }

        /// <summary>Restores the condition counts and owned locks after the object leaves storage.</summary>
        /// <param name="conditions">Progress captured before storage.</param>
        /// <param name="applied">Whether this rule had already committed its availability operation.</param>
        /// <param name="locked">Whether its applied lock was still present before suspension.</param>
        internal void RestoreStoredProgress(int[] conditions, bool applied, bool locked)
        {
            // Restore the saved progress without sending a new completion signal.
            if (!ready || conditions == null || counts.Length != conditions.Length)
                return;
            System.Array.Copy(conditions, counts, conditions.Length);
            IsApplied = applied;
            ApplyLocks();
            if (locked && lockedTarget != null)
            {
                lockedTarget.SetRuleLocked(this, true);
                // Reattach the lock to an existing supply or reset it when no supply remains.
                if (settings.ReleaseOnEmptyScoop)
                    foreach (InteractionUnlockCondition condition in settings.Conditions)
                        if (condition.Source is ObjectDispenser { isActiveAndEnabled: true, CanYieldSupply: false } source)
                        {
                            BindSupply(source);
                            return;
                        }
                if (settings.ReleaseOnEmptyScoop)
                {
                    lockedTarget.ReleaseRuleLock(this);
                    IsApplied = false;
                    System.Array.Clear(counts, 0, counts.Length);
                }
            }
        }

        /// <summary>Looks up the current player actions needed by unfinished or repeatable rules.</summary>
        /// <param name="input">Observer-owned input router.</param>
        internal void Bind(InteractionInputRouter input)
        {
            if (!ready || IsApplied && !settings.Repeat)
                return;
            for (int index = 0; index < buttons.Length; index++)
                buttons[index] = settings.Conditions[index].Trigger == UnlockTrigger.InputAction
                    ? input.Bind(settings.Conditions[index].Action) : null;
        }

        /// <summary>Counts button presses that pass each condition's range and action checks.</summary>
        /// <param name="player">Player transform used to measure target distance.</param>
        /// <param name="input">Router that reads the assigned action or tool action.</param>
        internal void Tick(Transform player, InteractionInputRouter input)
        {
            // Wait if the rule is unavailable or has already completed and cannot repeat.
            if (!ready || applying || IsApplied && !settings.Repeat || settings.Target == null || !Available(InteractionChannels.None))
                return;
            float distance = (settings.Target.transform.position - player.position).sqrMagnitude;
            int fallback = -1;
            bool usedTool = false;
            // Prefer a Tool action assigned directly to a condition before using it as a fallback.
            for (int index = 0; index < buttons.Length; index++)
            {
                if (counts[index] >= settings.Conditions[index].Count || !InteractionProjectileInput.IgnoreRange
                    && distance > settings.Conditions[index].Distance * settings.Conditions[index].Distance
                    || input.Read(this, buttons[index]) is not InteractionButton button)
                    continue;
                if (button == buttons[index])
                {
                    RecordPress(index, button);
                    usedTool |= input.IsToolAction(button);
                }
                else if (fallback < 0)
                    fallback = index;
            }
            if (!usedTool && fallback >= 0 && input.Read(this, buttons[fallback]) is InteractionButton alternate)
                RecordPress(fallback, alternate);
            TryApply();
        }

        /// <summary>Counts a press and marks its action as used for later interaction drivers.</summary>
        /// <param name="index">Condition that received the press.</param>
        /// <param name="button">Targeting or tool button that triggered it.</param>
        private void RecordPress(int index, InteractionButton button)
        {
            // Confirm a projectile contact before the rule can change the target.
            InteractionProjectileInput.Confirm(this);
            counts[index]++;
            InteractionUnlockRegistry.Consume(button.Id);
        }

        /// <summary>Counts signals from the selected interaction, with optional dialogue or receipt filters.</summary>
        /// <param name="source">Interaction that sent the signal.</param>
        /// <param name="moment">Moment the source reported.</param>
        private void Observe(ObjectInteraction source, InteractionMoment moment)
        {
            // Compare the component itself so another interaction with the same name cannot advance the rule.
            if (!ready || applying || IsApplied && !settings.Repeat || !Available(InteractionChannels.None))
                return;
            for (int index = 0; index < counts.Length; index++)
                if (counts[index] < settings.Conditions[index].Count && settings.Conditions[index].Trigger == UnlockTrigger.Interaction
                    && settings.Conditions[index].Source == source
                    && (settings.Conditions[index].Moment == InteractionMoment.Completed
                        ? settings.Conditions[index].Step.Matches(source, moment) : settings.Conditions[index].Moment == moment)
                    && (!settings.Conditions[index].FilterConsumed
                        || source is ObjectContactModifier contact && contact.ConsumedAny(settings.Conditions[index].ConsumedFlags)))
                    counts[index]++;
            TryApply(source as ObjectDispenser);
        }

        /// <summary>Applies the availability change when the configured AND or OR conditions are met.</summary>
        /// <param name="source">Scoop Only source when this rule is tied to its stock cycle.</param>
        private void TryApply(ObjectDispenser source = null)
        {
            // Stop early if any required condition still needs more events.
            bool any = false;
            for (int index = 0; index < counts.Length; index++)
            {
                bool condition = counts[index] >= settings.Conditions[index].Count;
                if (settings.RequireAll && !condition)
                    return;
                any |= condition;
            }
            if (!any)
                return;
            // Make the lock changes before notifying listeners that depend on the result.
            IsApplied = true;
            ApplyLocks();
            lockedTarget.SetRuleLocked(this, settings.Operation != InteractionAvailabilityChange.Unlock);
            if (settings.ReleaseOnEmptyScoop)
                BindSupply(source);
            if (replacementTarget != null)
                replacementTarget.SetRuleLocked(this, false);
            if (settings.Repeat)
                System.Array.Clear(counts, 0, counts.Length);
            applying = true;
            try
            {
                Signal(InteractionMoment.Started);
                Signal(InteractionMoment.Completed);
            }
            finally
            {
                applying = false;
            }
        }

        #endregion

        #endregion
    }
}
