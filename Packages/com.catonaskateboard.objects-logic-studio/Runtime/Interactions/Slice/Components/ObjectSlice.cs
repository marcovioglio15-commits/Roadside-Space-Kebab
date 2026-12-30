using CatOnASkateboard.AudioStudio;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Runs a sequence of cuts and keeps its progress while the item is stored or disabled.</summary>
    [AddComponentMenu("Objects Logic Studio/Object Slice")]
    public sealed class ObjectSlice : ObjectExtendedInteraction
    {
        #region Serialized Fields

        [Header("Slice")]
        [Tooltip("Choose how to target the item and what changes at each cut.")]
        [SerializeField]
        private SliceSettings settings = new SliceSettings();
        [Header("Input")]
        [Tooltip("Button from the player's Input Actions asset that advances one cut.")]
        [SerializeField]
        private InputActionReference action;

        #endregion

        #region State

        private float nextPress;
        private bool executing;
        private int currentSession = -1;
        private static int session;
        private readonly FlagContactQuery contact = new FlagContactQuery();

        #endregion

        #region Properties

        /// <summary>Saved targeting and step configuration.</summary>
        public SliceSettings Settings => settings;
        /// <summary>Input action used to perform the next cut.</summary>
        public InputActionReference Action => action;
        /// <summary>Number of cuts this object has completed.</summary>
        public int CompletedSteps { get; private set; }
        /// <summary>True once the sequence has no cuts left.</summary>
        public bool IsComplete => settings != null && settings.Steps != null && CompletedSteps >= settings.Steps.Length;
        /// <summary>Identifies the Slice card in the interaction stack.</summary>
        public override ExtendedInteractionKind Kind => ExtendedInteractionKind.Slice;
        /// <summary>Colliders used for contact and aim tests.</summary>
        internal Collider[] Colliders { get; private set; }

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Starts a new progress count when Play Mode starts, including without domain reload.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession()
        {
            session++;
        }

        /// <summary>Refreshes colliders and makes the remaining cuts available after enable.</summary>
        private void OnEnable()
        {
            if (InteractionRuntimeState.IsStaging)
                return;
            Initialize();
            SliceRegistry.Register(this);
        }

        /// <summary>Unregisters input and keeps the count of completed cuts.</summary>
        private void OnDisable()
        {
            if (InteractionRuntimeState.IsStaging)
                return;
            SliceRegistry.Unregister(this);
        }

        /// <summary>Refreshes colliders and resets cut progress when the session changes.</summary>
        internal void Initialize()
        {
            Colliders = GetComponentsInChildren<Collider>(true);
            if (currentSession == session)
                return;
            currentSession = session;
            CompletedSteps = 0;
            nextPress = 0f;
            executing = false;
        }

        #endregion

        #region Validation

        /// <summary>Checks the saved sequence, input and hierarchy before binding.</summary>
        /// <param name="warning">First missing input, setting or target.</param>
        /// <returns>True if every step can run on this item.</returns>
        public override bool TryValidate(out string warning)
        {
            return TryValidate(settings, action, out warning);
        }

        /// <summary>Checks a Slice draft against the object's colliders and visual branches.</summary>
        /// <param name="configuration">Sequence and targeting to check.</param>
        /// <param name="button">Player button to check.</param>
        /// <param name="warning">First setting or dependency to fix.</param>
        /// <returns>True if the draft can run on this item.</returns>
        public bool TryValidate(SliceSettings configuration, InputActionReference button, out string warning)
        {
            warning = "Slice needs settings and an Object Item.";
            if (configuration == null || Item == null || !configuration.TryValidate(out warning))
                return false;
            // The held replacement needs an existing action to put its pieces down or throw them.
            if (System.Array.Exists(configuration.Steps, step => step.Consume && step.KeepOutputsHeld)
                && TryGetComponent(out ObjectGrab grab) && grab.enabled)
            {
                ObjectDrop drop = GetComponent<ObjectDrop>();
                ObjectThrow throwing = GetComponent<ObjectThrow>();
                warning = "Keep Outputs Held requires an enabled Drop or Throw with a valid action on the sliced item.";
                if (!(drop != null && drop.enabled && drop.TryValidate(out _))
                    && !(throwing != null && throwing.enabled && throwing.TryValidate(out _)))
                    return false;
            }
            if (configuration.Contact.Enabled)
            {
                // Required contact needs a supported solid shape, or a trigger if enabled.
                bool usable = false;
                foreach (Collider collider in GetComponentsInChildren<Collider>(true))
                    usable |= collider.enabled && Item.Owns(collider.transform)
                        && (configuration.Contact.IncludeTriggers || !collider.isTrigger)
                        && collider is BoxCollider or SphereCollider or CapsuleCollider or MeshCollider { convex: true, sharedMesh: not null };
                if (!usable)
                {
                    warning = "Required Slice contact needs an enabled owned primitive or convex collider.";
                    return false;
                }
            }
            if (button == null || button.action is not { type: InputActionType.Button })
            {
                warning = "Assign a Button action to advance the Slice sequence.";
                return false;
            }
            // Check each step's renderer and mesh paths before accepting the card.
            foreach (SliceStep step in configuration.Steps)
                if (!SliceStepRun.TryPrepare(Item, step, out _, out warning))
                    return false;
            return true;
        }

        #endregion

        #region Sequence

        /// <summary>Checks locks, time and required contact before the next cut.</summary>
        /// <returns>True if the item is ready for one more step.</returns>
        internal bool CanAdvance()
        {
            // Wait if another interaction has reserved the item to change its appearance.
            return !executing && !IsComplete && Available(InteractionChannels.Slice)
                && (!settings.WeaponHitOnly || InteractionProjectileInput.Active && !InteractionProjectileInput.AreaContact
                    && InteractionProjectileInput.Tool is { IsWeapon: true } && InteractionProjectileInput.Allows(this))
                && !Item.IsReserved && Time.time >= nextPress && contact.Allows(Item, Colliders, settings.Contact);
        }

        /// <summary>Applies the next cut and signals when the sequence starts or finishes.</summary>
        /// <returns>True if the press completed the cut.</returns>
        internal bool Advance()
        {
            if (!CanAdvance())
                return false;
            // Keep the accepted step because listeners can edit settings when signals fire.
            SliceStep step = settings.Steps[CompletedSteps];
            if (!SliceStepRun.TryPrepare(Item, step, out SliceStepRun run, out string warning))
            {
                Debug.LogWarning(warning, this);
                return false;
            }
            executing = true;
            try
            {
                run.Commit(transform);
                if (settings.Sound)
                    StudioAudio.Play(settings.SoundEvent == SliceSound.BottleOpen ? "sfx_bottleopen" : "sfx_ingredientslice", transform,
                        settings.SoundEvent == SliceSound.IngredientSlice ? "Ingredient" : null, settings.Ingredient.ToString());
                CompletedSteps++;
                nextPress = Time.time + settings.Interval;
                if (CompletedSteps == 1)
                    Signal(InteractionMoment.Started);
                if (IsComplete)
                    Signal(InteractionMoment.Completed);
                if (step.Consume && Item != null)
                    Item.ConsumeSelf();
                return true;
            }
            finally
            {
                executing = false;
            }
        }

        #endregion

        #endregion
    }
}
