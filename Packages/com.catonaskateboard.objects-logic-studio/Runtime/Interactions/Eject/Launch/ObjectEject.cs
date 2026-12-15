using System.Collections.Generic;
using CatOnASkateboard.PlayerStudio;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Launches this object or nearby bodies, or pulls bodies to a Black Hole before launching them.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Objects Logic Studio/Eject Interaction")]
    public sealed class ObjectEject : ObjectCommandInteraction
    {
        #region Serialized Fields

        [Header("Ejection")]
        [Tooltip("Choose what to launch, when to launch it and what happens afterward.")]
        [SerializeField]
        private EjectSettings settings = new EjectSettings();

        #endregion

        #region State

        private readonly FlagContactQuery query = new FlagContactQuery();
        private readonly HashSet<Collider> contacts = new HashSet<Collider>();
        private readonly HashSet<Rigidbody> ejected = new HashSet<Rigidbody>();
        private bool executing;
        private readonly BlackHoleRun attraction = new BlackHoleRun();
        private readonly EjectBodyState temporary = new EjectBodyState();
        private readonly EjectSpin spin = new EjectSpin();
        private TriggerAnimationPlayback pendingAnimation;
        private bool effectStarted;
        private Vector3 bulletImpulse;
        private PlayerTool pendingTool;

        #endregion

        #region Properties

        /// <summary>Settings for the current launch or Black Hole run.</summary>
        public EjectSettings Settings => settings;
        /// <summary>Uses the incoming projectile velocity to launch this object.</summary>
        private bool UsesBulletImpulse => settings.Behavior == EjectBehavior.Impulse && settings.SelfEject && settings.UseBulletImpulse;
        /// <summary>Finds the local or linked animation that plays before launch.</summary>
        internal ObjectTriggerAnimation Prerequisite => settings.ExternalAnimation ? SceneAnimationRegistry.Resolve(settings.AnimationIdentity) : GetComponent<ObjectTriggerAnimation>();
        /// <summary>Identifies the Eject card in the interaction stack.</summary>
        public override SingleInteractionKind Kind => SingleInteractionKind.Eject;
        /// <summary>Sets how the player can target the ejector.</summary>
        public override TransferTargetSettings Target => settings.Target;
        /// <summary>Keeps Day Flow waiting until the temporary self-launch despawns.</summary>
        internal bool AwaitingDespawn => settings.Despawn && (temporary.Active || pendingAnimation is { Cancelled: false }
            && settings.Behavior == EjectBehavior.Impulse && settings.SelfEject && settings.TemporaryPhysics);

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Clears the launch state before this object can be used again.</summary>
        protected override void OnDisable()
        {
            if (InteractionRuntimeState.IsStaging)
                return;
            // Cancel the animation request so it cannot launch the next instance of this pooled object.
            CancelAnimation();
            attraction.Cancel();
            spin.Restore();
            temporary.Restore();
            base.OnDisable();
        }

        /// <summary>Steps the pull and spin, then reports completion when the pull ends.</summary>
        private void FixedUpdate()
        {
            // Start the pull or launch once the linked animation reaches its cue.
            UpdatePrerequisite();
            spin.Tick();
            bool completed = attraction.Pending && attraction.Tick(Time.fixedDeltaTime);
            // Start the return at the chosen point in the pull, or after the pull ends.
            if (effectStarted && (!attraction.Active || settings.ReturnOverlap > 0f
                && attraction.Progress >= 1f - settings.ReturnOverlap * 0.01f))
                FinishAnimation();
            if (completed)
                Signal(InteractionMoment.Completed);
        }

        /// <summary>Starts the effect when the linked animation and item are ready.</summary>
        private void UpdatePrerequisite()
        {
            if (pendingAnimation == null || effectStarted)
                return;
            if (pendingAnimation.Cancelled)
            {
                CancelAnimation();
                return;
            }
            if (!CanStartEffect() || !CanApplyEffect())
                return;
            // Release requests that need no return before listeners can disable or run Eject again.
            TriggerAnimationPlayback request = pendingAnimation;
            if (!request.HoldEndpoint)
            {
                pendingAnimation = null;
                request.Release();
            }
            bool applied = ApplyEffect();
            pendingTool = null;
            if (pendingAnimation != request)
                return;
            effectStarted = applied && settings.Behavior == EjectBehavior.BlackHole;
            if (!effectStarted)
                FinishAnimation();
        }

        /// <summary>Asks the linked animation to return from its current pose.</summary>
        private void FinishAnimation()
        {
            // Clear the request before the animation can call a listener.
            TriggerAnimationPlayback request = pendingAnimation;
            pendingAnimation = null;
            effectStarted = false;
            request?.Return();
        }

        /// <summary>Clears launch state when Play Mode starts with the scene still loaded.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void ResetAttractions()
        {
            // Clear state on disabled ejectors too. A pool can enable them later.
            foreach (ObjectEject ejector in FindObjectsByType<ObjectEject>(FindObjectsInactive.Include))
            {
                ejector.CancelAnimation();
                ejector.attraction.Cancel();
                ejector.spin.Restore();
                ejector.temporary.Restore();
            }
        }

        /// <summary>Cancels this ejector's request on the linked animation.</summary>
        private void CancelAnimation()
        {
            TriggerAnimationPlayback request = pendingAnimation;
            pendingAnimation = null;
            effectStarted = false;
            pendingTool = null;
            request?.Cancel();
        }

        #endregion

        #region Validation

        /// <summary>Checks whether a dialogue step can launch the object that owns it.</summary>
        /// <param name="owner">Object with the dialogue and any Eject cards.</param>
        /// <returns>True if the object has a Self-Eject card in Impulse mode.</returns>
        internal static bool SupportsDialogueTrigger(GameObject owner)
        {
            // Count disabled cards too. A previous interaction can unlock them.
            foreach (ObjectEject eject in owner.GetComponents<ObjectEject>())
                if (eject.Settings is { SelfEject: true, Behavior: EjectBehavior.Impulse })
                    return true;
            return false;
        }

        /// <summary>Checks the saved settings before registering for input.</summary>
        /// <param name="warning">First setting or collider that needs attention.</param>
        /// <returns>True if the ejector can register for input.</returns>
        protected override bool TryValidateSettings(out string warning)
        {
            return TryValidate(settings, out warning);
        }

        /// <summary>Checks whether the object can use the saved or draft Eject settings.</summary>
        /// <param name="configuration">Settings to check.</param>
        /// <param name="warning">First missing reference or invalid setting.</param>
        /// <param name="connection">Linked scene animation supplied by the editor draft, when available.</param>
        /// <returns>True if the selected mode has the settings and components it needs.</returns>
        public bool TryValidate(EjectSettings configuration, out string warning, ObjectTriggerAnimation connection = null)
        {
            warning = "Configure Eject settings first.";
            if (configuration == null || !configuration.TryValidate(out warning))
                return false;
            if (configuration.AnimateBeforeEject)
            {
                // Use the draft connection first. Its scene reference may still be unsaved.
                ObjectTriggerAnimation selected = configuration.ExternalAnimation
                    ? connection != null ? connection : SceneAnimationRegistry.Resolve(configuration.AnimationIdentity)
                    : GetComponent<ObjectTriggerAnimation>();
                warning = "Assign an enabled scene Trigger Animation, or enable the local animation.";
                if (selected != null)
                {
                    if (!selected.enabled || !selected.TryValidate(selected.Settings, out warning))
                        return false;
                    if (configuration.ForceAutoReturn && !configuration.WaitForAnimationReturn
                        && (!float.IsFinite(selected.Settings.AutoReturnDuration) || selected.Settings.AutoReturnDuration < 0f
                            || !TransformRotation.IsValid(selected.Settings.AutoReturnRotation)))
                    {
                        warning = "The connected animation needs a finite non-negative Auto Return Duration and valid rotation direction.";
                        return false;
                    }
                }
                // A linked animation can be in an unloaded scene. Look it up again at launch.
                else if (!configuration.ExternalAnimation)
                    return false;
                warning = string.Empty;
            }
            if (configuration.Behavior == EjectBehavior.BlackHole)
            {
                // The pull needs a destination and, if enabled, an existing particle system.
                Collider destination = configuration.BlackHole.Resolve(transform);
                warning = "Select an enabled destination collider inside the ejector hierarchy.";
                if (destination == null || !destination.enabled || !destination.gameObject.activeInHierarchy)
                    return false;
                if (configuration.BlackHole.Air)
                {
                    Transform air = CatOnASkateboard.PlayerStudio.PlayerHierarchy.Resolve(transform, configuration.BlackHole.AirPath);
                    warning = "Assign an existing active ParticleSystem inside the ejector for air suction.";
                    if (air == null || !air.gameObject.activeInHierarchy || air.GetComponent<ParticleSystem>() == null)
                        return false;
                }
                warning = string.Empty;
                return true;
            }
            if (configuration.SelfEject)
                return ObjectGrab.ValidateBody(gameObject, out warning, configuration.TemporaryPhysics && !Application.isPlaying);
            // Contact casts work on static ejectors too. Use only colliders owned by this item.
            if (Item != null)
                foreach (Collider shape in GetComponentsInChildren<Collider>(true))
                    if (Item.Owns(shape.transform) && ContactDetection.Usable(shape, configuration.IncludeTriggers))
                        return true;
            warning = "Eject requires an enabled owned primitive or convex collider compatible with Include Triggers.";
            return false;
        }

        #endregion

        #region Execution

        /// <summary>Checks whether the input driver can select this ejector.</summary>
        /// <returns>True if the ejector is free and the input provides any required projectile velocity.</returns>
        internal override bool CanExecute()
        {
            // Collect contacts only after the input driver picks this object.
            return pendingAnimation == null && CanApplyEffect() && (!UsesBulletImpulse
                || InteractionProjectileInput.Active && InteractionProjectileInput.Allows(this) && InteractionProjectileInput.Velocity.sqrMagnitude > 0f);
        }

        /// <summary>Applies the effect now or asks the linked animation to play first.</summary>
        /// <returns>True if Eject starts or the linked animation accepts the request.</returns>
        internal override bool Execute()
        {
            if (!CanExecute())
                return false;
            // Save the incoming velocity and tool before the projectile callback ends.
            bulletImpulse = UsesBulletImpulse ? InteractionProjectileInput.Velocity * settings.BulletImpulseMultiplier : Vector3.zero;
            // Read contacts when the effect starts so it uses the pose at launch.
            if (!settings.AnimateBeforeEject)
                return ApplyEffect();
            pendingTool = InteractionProjectileInput.Active ? InteractionProjectileInput.Tool : null;
            ObjectTriggerAnimation selected = Prerequisite;
            if (selected == null || !selected.TryRequest(out pendingAnimation, settings.WaitForAnimationReturn,
                settings.ForceAutoReturn && !settings.WaitForAnimationReturn))
            {
                pendingTool = null;
                return false;
            }
            // A listener can disable Eject while the request is starting.
            if (isActiveAndEnabled)
                return true;
            CancelAnimation();
            return false;
        }

        /// <summary>Checks for a busy ejector, blocked input or an item held by another interaction.</summary>
        /// <returns>True if Eject can start, including when its own animation holds the item.</returns>
        private bool CanApplyEffect()
        {
            return !executing && !attraction.Active && !temporary.Active && !spin.Active && Available(InteractionChannels.Eject, pendingTool)
                && Item != null && (!Item.IsReserved || pendingAnimation != null && Item.IsOwnedBy(pendingAnimation.Source));
        }

        /// <summary>Checks the cue for starting Eject during the linked animation.</summary>
        /// <returns>True once the animation ends or reaches the early start set for Black Hole.</returns>
        private bool CanStartEffect()
        {
            return pendingAnimation.Completed || settings.Behavior == EjectBehavior.BlackHole
                && settings.AnimationOverlap > 0f && pendingAnimation.Progress >= 1f - settings.AnimationOverlap * 0.01f;
        }

        /// <summary>Starts the Black Hole pull or launches bodies with an impulse.</summary>
        /// <returns>True if the pull started or at least one body launched.</returns>
        private bool ApplyEffect()
        {
            if (settings.Behavior == EjectBehavior.BlackHole)
            {
                attraction.Begin(this);
                Signal(InteractionMoment.Started);
                return true;
            }
            // Skip the launch if the contact query cannot return the full set.
            if (!settings.SelfEject && !query.Collect(Item, Colliders, settings.Tolerance, settings.IncludeTriggers, contacts))
                return false;
            executing = true;
            ejected.Clear();
            try
            {
                // The first matching rule wins, even when child colliders have different flags.
                if (settings.SelfEject)
                    Eject(GetComponent<Rigidbody>(), settings.SelfImpulse);
                else
                    foreach (EjectRule rule in settings.Rules)
                        foreach (Collider contact in contacts)
                            if (contact != null && FlagContactQuery.Matches(contact.transform, rule.Flags, rule.Match))
                                Eject(contact.attachedRigidbody, rule);
                if (ejected.Count == 0)
                    return false;
                if (settings.SelfEject)
                    Item.RecordEjection();
                Signal(InteractionMoment.Started);
                Signal(InteractionMoment.Completed);
                return true;
            }
            finally
            {
                executing = false;
                contacts.Clear();
                ejected.Clear();
            }
        }

        /// <summary>Launches one available body and schedules its despawn when enabled.</summary>
        /// <param name="body">Body to launch, if present.</param>
        /// <param name="rule">First matching flag rule or the self-launch settings.</param>
        private void Eject(Rigidbody body, EjectRule rule)
        {
            // Skip static bodies, bodies already launched and items held by other interactions.
            if (body == null || ejected.Contains(body) || body.gameObject.isStatic
                || !settings.SelfEject && (body.transform.IsChildOf(transform) || transform.IsChildOf(body.transform))
                || !settings.ReleaseKinematic && !(settings.SelfEject && settings.TemporaryPhysics) && body.isKinematic)
                return;
            ObjectItem item = body.GetComponentInParent<ObjectItem>();
            if (item != null && (!item.isActiveAndEnabled || item.IsReserved || item.IsBlocked(InteractionChannels.Eject)))
                return;
            if (body.TryGetComponent(out ObjectGrab grab) && grab.IsHeld)
            {
                if (!settings.ReleaseKinematic)
                    return;
                grab.Cancel();
            }
            // Set up self-launch physics and let the body move before adding force.
            if (settings.SelfEject && settings.TemporaryPhysics)
                temporary.Begin(body, settings.Physics);
            body.isKinematic = false;
            body.detectCollisions = true;
            body.WakeUp();
            if (settings.IgnoreCollisions)
                EjectCollisionGrace.Apply(body, settings.IgnoredLayers, settings.IgnoreDuration);
            // Apply one impulse. Velocity Change gives light and heavy bodies the same speed change.
            body.AddForce(UsesBulletImpulse ? bulletImpulse : rule.Space == Space.Self ? transform.rotation * rule.Impulse : rule.Impulse,
                settings.Mode == EjectForceMode.Impulse ? ForceMode.Impulse : ForceMode.VelocityChange);
            if (settings.SelfEject && settings.TeamRocketSpin)
                spin.Begin(body, settings.SpinSpeed);
            ejected.Add(body);
            if (settings.Despawn)
                Destroy(item != null ? item.gameObject : body.gameObject, settings.DespawnDelay);
        }

        #endregion

        #endregion
    }
}
