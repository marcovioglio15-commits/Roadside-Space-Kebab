using CatOnASkateboard.StudioIdentity;
using CatOnASkateboard.PlayerStudio;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Shares tool checks, locks, flag changes and lifecycle events across object interactions.</summary>
    [RequireComponent(typeof(ObjectIdentity))]
    public abstract class ObjectInteraction : MonoBehaviour, IPlayerToolImpactTarget
    {
        #region Serialized Fields

        [Header("Interaction")]
        [Tooltip("Name shown in Objects Logic Studio to distinguish interactions on the same object.")]
        [SerializeField]
        private string interactionName = "Interaction";

        [Tooltip("Tools allowed to use this interaction. A projectile hit checks the tool that fired it.")]
        [SerializeField]
        private InteractionToolRequirement toolRequirement = new InteractionToolRequirement();

        [Tooltip("Optional item flag change at a successful start or completion.")]
        [SerializeField]
        private InteractionFlagChange flagChange = new InteractionFlagChange();

        [Header("Start VFX")]
        [Tooltip("Effect played when this interaction successfully starts.")]
        [SerializeField]
        private InteractionVfxSettings visualEffect = new InteractionVfxSettings();

        [Tooltip("Prefab IDs and roots used to find the matching completion source on a spawned copy.")]
        [SerializeField]
        [HideInInspector]
        private CompletionSourceBinding[] completionBindings = Array.Empty<CompletionSourceBinding>();

        #endregion

        #region State

        private HashSet<UnityEngine.Object> unlockOwners;
        private HashSet<ObjectInteractionUnlock> ruleLocks;
        private ObjectItem item;
        private ObjectIdentity identity;
        private int itemSession = -1;
        private bool effectChecked;
        private bool effectReady;
        private PlayerTool projectileTool;
        private static int session;

        #endregion

        #region Properties

        /// <summary>Name used to find this interaction in the workspace.</summary>
        public string InteractionName => interactionName;

        /// <summary>Gives the impact filter the category of this enabled interaction.</summary>
        PlayerToolImpactInteraction IPlayerToolImpactTarget.ImpactInteraction => isActiveAndEnabled
            ? InteractionImpactCategories.Get(this) : PlayerToolImpactInteraction.None;

        /// <summary>Tool identities accepted by this interaction.</summary>
        public InteractionToolRequirement ToolRequirement => toolRequirement;
        /// <summary>Checks the active tool or the recorded firing tool while a hit-started effect is still running.</summary>
        internal bool ToolAllowed => !InteractionProjectileInput.Active && projectileTool != null && VfxRunning
            ? toolRequirement == null || toolRequirement.Accepts(projectileTool) : RequestToolAllowed;
        /// <summary>Checks the current tool for a new request, or the tool recorded by the current impact.</summary>
        internal bool RequestToolAllowed => toolRequirement == null || 
            (InteractionProjectileInput.Active
            ? toolRequirement.Accepts(InteractionProjectileInput.Tool) : 
            toolRequirement.Allows(HoverObserver.ActiveTools, HoverObserver.HasPlayer));

        /// <summary>Effect settings for this interaction's start.</summary>
        public InteractionVfxSettings VisualEffect => visualEffect;
        /// <summary>Duration available for automatic effect timing, or zero if the interaction has none.</summary>
        internal virtual float VfxDuration => 0f;
        /// <summary>Whether the operation that started the effect is still running.</summary>
        internal virtual bool VfxRunning => isActiveAndEnabled;
        /// <summary>Whether the effect should pause and keep its remaining time.</summary>
        internal virtual bool VfxPaused => false;

        /// <summary>Optional flag change configured independently for this interaction.</summary>
        public InteractionFlagChange FlagChange => flagChange;
        /// <summary>Whether any assembly, condition or applied rule lock blocks this interaction.</summary>

        public bool IsLocked => unlockOwners != null && unlockOwners.Count > 0 || ruleLocks != null && ruleLocks.Count > 0;
        /// <summary>Events used by unlock rules, orders and day flow when an interaction starts or completes.</summary>
        public static event Action<ObjectInteraction, InteractionMoment> Signaled;

        /// <summary>Nearest item that owns the interaction's runtime state, when one is present.</summary>
        internal ObjectItem Item
        {
            get
            {
                // Look up the current references once per Play session.
                if (itemSession != session)
                {
                    item = GetComponentInParent<ObjectItem>(true);
                    identity = GetComponent<ObjectIdentity>();
                    itemSession = session;
                }
                return item;
            }
        }

        /// <summary>Cached flags carried by this interaction root.</summary>
        internal ObjectIdentity Identity
        {
            get
            {
                // Both references refresh together on the first read.
                _ = Item;
                return identity;
            }
        }

        #endregion

        #region Methods

        #region Availability

        /// <summary>Sets the label on this runtime instance for local interaction lookup.</summary>
        /// <param name="value">Label used by local interaction selectors.</param>
        internal void SetRuntimeName(string value)
        {
            interactionName = value;
        }

        /// <summary>Clears previous listeners, locks and effect state before a new Play session.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetItemCache()
        {
            session++;
            Signaled = null;
            foreach (ObjectInteraction interaction in FindObjectsByType<ObjectInteraction>(FindObjectsInactive.Include))
            {
                interaction.unlockOwners?.Clear();
                interaction.ruleLocks?.Clear();
                interaction.effectChecked = false;
                interaction.projectileTool = null;
            }
        }

        /// <summary>Checks the component, its tool requirement and the item's block for this interaction group.</summary>
        /// <param name="channels">Interaction family currently being attempted.</param>
        /// <param name="acceptedTool">Tool already accepted for a delayed hit, or null to check the current request.</param>
        /// <returns>True when the interaction may participate.</returns>
        internal bool Available(InteractionChannels channels, PlayerTool acceptedTool = null)
        {
            return isActiveAndEnabled && !IsLocked && (acceptedTool != null ? toolRequirement == null || toolRequirement.Accepts(acceptedTool) : ToolAllowed)
                && (Item == null || !Item.IsBlocked(channels));
        }

        /// <summary>Adds or removes a lock for one owner, such as a recipe or a pending condition.</summary>
        /// <param name="owner">Component that owns this lock.</param>
        /// <param name="locked">Whether the rule is still waiting for its conditions.</param>
        internal void SetLocked(UnityEngine.Object owner, bool locked)
        {
            if (locked)
            {
                unlockOwners ??= new HashSet<UnityEngine.Object>();
                unlockOwners.Add(owner);
            }
            else
                unlockOwners?.Remove(owner);
        }

        /// <summary>Applies an event-driven lock or clears that group when an Unlock event runs.</summary>
        /// <param name="owner">Rule applying this event-driven availability change.</param>
        /// <param name="locked">True adds the caller's lock. False clears the applied rule locks on this target.</param>
        internal void SetRuleLocked(ObjectInteractionUnlock owner, bool locked)
        {
            // An Unlock event clears earlier Lock events. Recipe and pending-condition locks stay in their own set.
            if (locked)
            {
                ruleLocks ??= new HashSet<ObjectInteractionUnlock>();
                ruleLocks.Add(owner);
            }
            else
                ruleLocks?.Clear();
        }


        /// <summary>Releases only the active lock owned by a disabled or reset rule.</summary>
        /// <param name="owner">Rule whose own lock is being withdrawn.</param>
        internal void ReleaseRuleLock(ObjectInteractionUnlock owner)
        {
            ruleLocks?.Remove(owner);
        }

        /// <summary>Checks whether a rule still owns an applied lock before inventory suspension.</summary>
        /// <param name="owner">Rule whose live ownership is captured.</param>
        /// <returns>True when this rule still owns an applied lock.</returns>
        internal bool HasRuleLock(ObjectInteractionUnlock owner)
        {
            // A later Unlock can have cleared the lock after this rule ran.
            return ruleLocks != null && ruleLocks.Contains(owner);
        }
        /// <summary>Finds which root on this clone matches the prefab picked for a spawn completion rule.</summary>
        /// <param name="identity">Stable component identity selected by a spawn condition.</param>
        /// <param name="root">Receives the runtime root remapped by Unity during prefab instantiation.</param>
        /// <returns>True when this interaction belongs to the requested prefab source.</returns>
        internal bool TryResolveCompletionRoot(string identity, out Transform root)
        {
            // Keep nested prefab and containing prefab links available separately.
            foreach (CompletionSourceBinding binding in completionBindings)
                if (binding != null && binding.Identity == identity && binding.Root != null)
                {
                    root = binding.Root;
                    return true;
                }
            root = null;
            return false;
        }

        /// <summary>Applies the flag change and start effect, then tells listeners the interaction reached this moment.</summary>
        /// <param name="moment">Lifecycle boundary reached by this interaction.</param>
        internal void Signal(InteractionMoment moment)
        {
            InteractionProjectileInput.Confirm(this);
            // Keep the firing tool for the running operation even if the player changes tools.
            if (moment == InteractionMoment.Started)
                projectileTool = InteractionProjectileInput.Active ? InteractionProjectileInput.Tool : null;
            else if (moment == InteractionMoment.Completed)
                projectileTool = null;
            ApplyIdentityChange(moment);
            if (moment == InteractionMoment.Started)
                StartEffect();
            Signaled?.Invoke(this, moment);
        }

        /// <summary>Runs the configured flag change on the item for the matching event.</summary>
        /// <param name="moment">Successful start or completion.</param>
        protected virtual void ApplyIdentityChange(InteractionMoment moment)
        {
            // Interactions that need a reversible flag change can override this method.
            flagChange?.Apply(Item != null ? Item.gameObject : gameObject, moment);
        }

        /// <summary>Validates the start effect on first use and creates it for this successful start.</summary>
        private void StartEffect()
        {
            if (visualEffect == null || !visualEffect.Enabled)
                return;
            if (!effectChecked)
            {
                effectChecked = true;
                effectReady = visualEffect.TryValidate(VfxDuration > 0f, out string warning);
                if (!effectReady)
                    Debug.LogWarning(warning, this);
            }
            if (!effectReady)
                return;
            InteractionVfxInstance.Create(this, visualEffect, visualEffect.AutoTiming ? VfxDuration : visualEffect.Duration);
        }

        #endregion

        #endregion
    }
}
