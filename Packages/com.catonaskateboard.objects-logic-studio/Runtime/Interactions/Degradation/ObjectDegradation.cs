using CatOnASkateboard.AudioStudio;
using CatOnASkateboard.PlayerStudio;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Advances an object through time or impact steps and applies its changes at each step.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Objects Logic Studio/Object Degradation")]
    public sealed class ObjectDegradation : ObjectExtendedInteraction, IPlayerToolImpactReceiver
    {
        #region Fields

        [Header("Degradation")]
        [Tooltip("Trigger, carry settings, sequence, and optional fragments for degradation.")]
        [SerializeField]
        private DegradationSettings settings = new DegradationSettings();
        [Tooltip("Prefab ID saved by Apply. Used to match dish clashes between copies of the same prefab.")]
        [SerializeField]
        [HideInInspector]
        private string prefabId = string.Empty;
        private ItemAppearanceChanges[] appearances;
        private ObjectGrab grab;
        private float elapsed;
        private float lastImpact = float.NegativeInfinity;
        private int impacts;
        private bool firstGrab;
        private bool started;
        private bool ready;

        #endregion
        #region Properties

        /// <summary>Applied sequence and settings for this object.</summary>
        public DegradationSettings Settings => settings;
        /// <summary>Number of stages already entered by this instance.</summary>
        public int CompletedSteps { get; private set; }
        /// <summary>Saved prefab ID used by this object's clash filters.</summary>
        internal string PrefabId => prefabId;
        /// <summary>Dish clash playback and cooldown for this object.</summary>
        internal DegradationCollisionAudio CollisionAudio { get; } = new DegradationCollisionAudio();
        /// <summary>Interaction type used by presets and availability rules.</summary>
        public override ExtendedInteractionKind Kind => ExtendedInteractionKind.ObjectDegradation;

        #endregion
        #region Methods
        #region Lifecycle

        /// <summary>Listens for Grab and prepares the step appearances the first time this lifetime starts.</summary>
        private void OnEnable()
        {
            if (InteractionRuntimeState.IsStaging)
                return;
            if (!Application.isPlaying)
                return;
            ObjectInteraction.Signaled += Observe;
            // Temporary storage keeps the prepared appearances and current progress.
            if (appearances != null)
                return;
            grab = GetComponent<ObjectGrab>();
            firstGrab |= grab != null && grab.IsHeld;
            ready = TryValidate(out string warning);
            if (!ready)
            {
                Debug.LogWarning(warning, this);
                return;
            }
            appearances = new ItemAppearanceChanges[settings.Steps.Length];
            // Resolve every step's render targets before impacts or time can advance the sequence.
            for (int index = 0; index < appearances.Length; index++)
                if (!ItemAppearanceChanges.TryPrepare(Item, settings.Steps[index].Appearance, out appearances[index], out warning))
                {
                    ready = false;
                    Debug.LogWarning(warning, this);
                    return;
                }
        }

        /// <summary>Stops listening to Grab while keeping progress for reactivation.</summary>
        private void OnDisable()
        {
            if (InteractionRuntimeState.IsStaging)
                return;
            ObjectInteraction.Signaled -= Observe;
        }

        /// <summary>Resets scene instances on Play entry, including ones Unity left loaded.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Rebuild()
        {
            foreach (ObjectDegradation feature in FindObjectsByType<ObjectDegradation>(FindObjectsInactive.Include))
                feature.ResetProgress();
        }

        /// <summary>Restores the initial appearance and progress before an instance is reused.</summary>
        public void ResetProgress()
        {
            // Undo later steps first because several steps can change the same components.
            OnDisable();
            if (appearances != null)
                for (int index = CompletedSteps - 1; index >= 0; index--)
                    appearances[index]?.Restore();
            appearances = null;
            CompletedSteps = impacts = 0;
            elapsed = 0f;
            lastImpact = float.NegativeInfinity;
            CollisionAudio.Reset();
            ready = firstGrab = started = false;
            if (isActiveAndEnabled)
                OnEnable();
        }

        #endregion
        #region Progress

        /// <summary>Records the first Grab of this object for carry-dependent steps.</summary>
        /// <param name="source">Interaction that sent the event.</param>
        /// <param name="moment">Moment sent by that interaction.</param>
        private void Observe(ObjectInteraction source, InteractionMoment moment)
        {
            if (source == grab && moment == InteractionMoment.Started)
                firstGrab = true;
        }

        /// <summary>Checks availability, reservation, and carry settings before counting progress.</summary>
        /// <param name="simulatedImpact">Whether a simulated weapon hit is asking to count.</param>
        /// <returns>True when this hit or timer may advance the sequence.</returns>
        private bool CanProgress(bool simulatedImpact = false)
        {
            // The optional weapon exception lets this hit count before the first Grab.
            return isActiveAndEnabled && ready && CompletedSteps < settings.Steps.Length && Available(InteractionChannels.Passive) && Item != null && !Item.IsReserved
                && (settings.Carry == DegradationCarryPolicy.FromSpawn
                    || settings.Carry == DegradationCarryPolicy.AfterFirstGrab && (firstGrab || simulatedImpact && settings.AllowSimulatedImpactBeforeGrab)
                    || settings.Carry == DegradationCarryPolicy.OnlyWhileCarried && grab != null && grab.IsHeld);
        }

        /// <summary>Counts time while the object is eligible and enters every step whose duration has passed.</summary>
        private void Update()
        {
            if (settings.Mode != DegradationMode.Time || Time.deltaTime <= 0f || !CanProgress())
                return;
            elapsed += Time.deltaTime;
            // Carry leftover time into the next step when a frame crosses its boundary.
            while (CanProgress() && elapsed >= settings.Steps[CompletedSteps].Duration)
            {
                elapsed -= settings.Steps[CompletedSteps].Duration;
                Advance();
            }
        }

        /// <summary>Passes the collision impulse and optional clash speed to the damage handler.</summary>
        /// <param name="collision">Unity collision event carrying its resolved impulse.</param>
        private void OnCollisionEnter(Collision collision)
        {
            RegisterCollision(collision.impulse.magnitude, collision.collider,
                settings.CollisionAudio is { Enabled: true } ? InteractionValues.ClosingSpeed(collision) : 0f);
        }

        /// <summary>Counts damage first so a hit that reaches the final step can skip the clash.</summary>
        /// <param name="impulse">Resolved or estimated impact impulse.</param>
        /// <param name="collider">Physical or swept counterpart.</param>
        /// <param name="speed">Closing speed used by collision audio.</param>
        internal void RegisterCollision(float impulse, Collider collider, float speed)
        {
            bool progressed = RegisterImpact(impulse);
            if (ready && Time.timeScale > 0f && CompletedSteps < settings.Steps.Length && Available(InteractionChannels.Passive)
                && Item != null && !Item.IsReserved && !Item.IsConsumed)
                CollisionAudio.Play(this, collider, speed, progressed);
        }

        /// <summary>Passes a simulated weapon impulse into impact degradation.</summary>
        /// <param name="impulse">Equivalent impulse supplied by the weapon.</param>
        void IPlayerToolImpactReceiver.ReceiveToolImpact(float impulse) => RegisterImpact(impulse, true);

        /// <summary>Counts an eligible collision, carry sweep, or simulated weapon hit.</summary>
        /// <param name="impulse">Solver impulse, or the equivalent impulse from a simulated hit.</param>
        /// <param name="simulatedImpact">Whether the weapon can count multiple impacts and use the pre-Grab exception.</param>
        /// <returns>True when this hit counted toward degradation.</returns>
        internal bool RegisterImpact(float impulse, bool simulatedImpact = false)
        {
            // Contacts at the same time share one count and the configured cooldown.
            if (settings.Mode != DegradationMode.Impacts || Time.timeScale <= 0f || !CanProgress(simulatedImpact)
                || !float.IsFinite(impulse) || impulse < settings.MinimumImpulse
                || Time.time <= lastImpact || Time.time - lastImpact < settings.ImpactInterval)
                return false;
            lastImpact = Time.time;
            // Physical hits count once. Simulated hits can spend full threshold multiples across steps.
            double budget = simulatedImpact ? (double)impulse / settings.MinimumImpulse : 1d;
            do
            {
                int remaining = settings.Steps[CompletedSteps].Impacts - impacts;
                if (budget < remaining)
                {
                    impacts += (int)budget;
                    return true;
                }
                budget -= remaining;
                impacts = 0;
                if (!Advance())
                    return false;
            }
            while (budget >= 1d && CanProgress(simulatedImpact));
            return true;
        }

        /// <summary>Applies one step and runs the final break if the sequence ends here.</summary>
        /// <returns>True after the current stage was committed.</returns>
        private bool Advance()
        {
            if (!Item.Acquire(this, InteractionChannels.None))
                return false;
            try
            {
                // Change appearance and flags before notifying listeners of progress.
                DegradationStep step = settings.Steps[CompletedSteps];
                appearances[CompletedSteps].Commit();
                if (step.ChangeFlag && !InteractionFlagChange.TryApplyFlag(gameObject, step.Flag, out string warning, step.Operation))
                    Debug.LogWarning(warning, this);
                CompletedSteps++;
                if (!started)
                {
                    started = true;
                    Signal(InteractionMoment.Started);
                }
                if (CompletedSteps != settings.Steps.Length)
                    return true;
                Signal(InteractionMoment.Completed);
                if (!settings.DestroyAtEnd)
                    return true;
                // Spawn fragments in the same scene before consuming the original object.
                foreach (DegradationFragment fragment in settings.Fragments)
                {
                    GameObject created = ObjectSpawnHistory.Create(fragment.Prefab, transform.TransformPoint(fragment.Position), transform.rotation * Quaternion.Euler(fragment.Rotation));
                    SceneManager.MoveGameObjectToScene(created, gameObject.scene);
                }
                grab?.Cancel();
                if (settings.Mode == DegradationMode.Impacts && settings.BreakSound)
                    StudioAudio.Play(settings.BreakMaterial == DegradationBreakSound.Ceramic ? "sfx_ceramicbreak" : "sfx_glassbreak", transform);
                Item.ConsumeSelf();
                Destroy(gameObject);
                return true;
            }
            finally
            {
                Item.Release(this);
            }
        }

        #endregion
        #region Validation

        /// <summary>Checks the saved sequence and this object's required components.</summary>
        /// <param name="warning">Receives invalid data or missing geometry.</param>
        /// <returns>True when runtime progression can begin.</returns>
        public override bool TryValidate(out string warning)
        {
            return TryValidate(settings, out warning);
        }

        /// <summary>Checks that the draft sequence can run on this object's grab, body, and renderers.</summary>
        /// <param name="configuration">Degradation settings from the draft.</param>
        /// <param name="warning">Explains invalid settings, missing components, or invalid targets.</param>
        /// <returns>True when every stage can run on this object.</returns>
        public bool TryValidate(DegradationSettings configuration, out string warning)
        {
            warning = "Configure degradation settings.";
            if (configuration == null || !configuration.TryValidate(out warning))
                return false;
            // Carry modes need Grab. Impact modes need a body and usable carry collisions when held.
            if (configuration.Carry != DegradationCarryPolicy.FromSpawn && GetComponent<ObjectGrab>() == null)
                warning = "Carry-dependent degradation requires Grab on this object.";
            else if (configuration.Mode == DegradationMode.Impacts && configuration.Carry == DegradationCarryPolicy.OnlyWhileCarried
                && GetComponent<ObjectGrab>() is ObjectGrab carrying && !carrying.Settings.WorldCollisions)
                warning = "Enable Grab World Collisions for impact degradation while carried.";
            else if (configuration.Mode == DegradationMode.Impacts && GetComponent<Rigidbody>() == null)
                warning = "Impact degradation requires a Rigidbody on the interaction root.";
            else
                foreach (DegradationStep step in configuration.Steps)
                    if (!step.Appearance.CanBind(Item))
                    {
                        warning = "Rebind degradation appearance targets to this object's hierarchy.";
                        break;
                    }
            return warning.Length == 0;
        }

        #endregion
        #endregion
    }
}
