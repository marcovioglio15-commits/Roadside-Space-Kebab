using CatOnASkateboard.PlayerStudio;
using CatOnASkateboard.TweeningStudio;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Moves an existing transform between two poses in response to a trigger.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Objects Logic Studio/Trigger Animation")]
    public sealed class ObjectTriggerAnimation : ObjectCommandInteraction
    {
        #region Serialized Fields

        [Header("Transform Animation")]
        [Tooltip("Choose what triggers the animation, which transform moves and the two poses it can reach.")]
        [SerializeField]
        private TriggerAnimationSettings settings = new TriggerAnimationSettings();
        [Tooltip("Scene ID assigned by Eject. Save the scene to keep the link.")]
        [SerializeField]
        [HideInInspector]
        private string sceneIdentity = string.Empty;

        #endregion

        #region State

        private Transform animated;
        private PlayerToolPose original;
        private PlayerToolPose from;
        private PlayerToolPose destination;
        private TransformRotationDirection direction;
        private float elapsed;
        private bool initialized;
        private bool running;
        private bool atB;
        private bool destinationAtB;
        private bool returnPending;
        private bool automatic;
        private float returnWait;
        private float duration;
        private bool proximityInside;
        private bool proximityCompleted;
        private bool paused;
        private bool resetPending;
        private ObjectInteraction source;
        private bool interactionPending;
        private bool requestedCycle;
        private TriggerAnimationPlayback playback;
        private TriggerAnimationReset reset;
        private TweenPlayback tween;
        private float tweenFrom;

        #endregion

        #region Properties

        /// <summary>Trigger and pose settings used by this animation.</summary>
        public TriggerAnimationSettings Settings => settings;
        /// <summary>Scene ID used by Eject to find this animation.</summary>
        public string SceneIdentity => sceneIdentity;
        /// <summary>Whether a transition currently owns the transform.</summary>
        public bool IsRunning => running || (reset?.IsRunning ?? false);
        /// <summary>Whether the last completed endpoint is State B.</summary>
        public bool IsAtB => atB;
        /// <summary>Interaction type used by the workspace and action router.</summary>
        public override SingleInteractionKind Kind => SingleInteractionKind.TriggerAnimation;
        /// <summary>Whether the trigger uses a player button.</summary>
        public override bool UsesInput => Settings.UsesInput;
        /// <summary>Reach and aiming configuration used by the shared input driver.</summary>
        public override TransferTargetSettings Target => Settings.Target;
        /// <summary>Duration used to time the effect for the current movement.</summary>
        internal override float VfxDuration => automatic ? Settings.AutoReturnDuration : Settings.ToggleDuration;
        /// <summary>Whether a start effect still belongs to an active transition.</summary>
        internal override bool VfxRunning => running || paused;
        /// <summary>Whether tool or interaction locks temporarily pause the current transition.</summary>
        internal override bool VfxPaused => paused || running && !Available(InteractionChannels.Animation);

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Registers the interaction and loads its starting pose when enabled in Play Mode.</summary>
        protected override void OnEnable()
        {
            if (InteractionRuntimeState.IsStaging)
                return;
            base.OnEnable();
            if (Application.isPlaying && reset == null)
                Initialize();
        }

        /// <summary>Stops movement and releases its item reservation when disabled.</summary>
        protected override void OnDisable()
        {
            if (InteractionRuntimeState.IsStaging)
                return;
            Release();
            base.OnDisable();
        }

        /// <summary>Restarts active animations at Play Mode entry, including when scene reload is off.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void ResetSession()
        {
            foreach (ObjectTriggerAnimation interaction in FindObjectsByType<ObjectTriggerAnimation>(FindObjectsInactive.Include))
            {
                interaction.reset?.Dispose();
                if (interaction.isActiveAndEnabled)
                {
                    interaction.Release();
                    interaction.Initialize();
                }
            }
        }

        /// <summary>Captures the original pose and applies the configured initial endpoint.</summary>
        /// <param name="preservePose">Keep the current transform after a day reset releases it.</param>
        private void Initialize(bool preservePose = false)
        {
            // Leave the animation idle until its settings and target pass.
            if (!TryValidate(Settings, out string warning))
            {
                Debug.LogWarning(warning, this);
                return;
            }
            animated = PlayerHierarchy.Resolve(transform, Settings.Path);
            original = PlayerToolPose.Read(animated);
            atB = Settings.StartAtB;
            if (TryBindTween(animated, out tween))
                tween.Capture(atB);
            if (!preservePose)
                ApplyEndpoint(atB);
            initialized = true;
            SceneAnimationRegistry.Register(this);
            // Look up the source on activation so event handling compares the component directly.
            if (Settings.Activation == TriggerAnimationActivation.Interaction)
            {
                source = Settings.Source.Resolve(gameObject);
                Signaled -= Observe;
                Signaled += Observe;
            }
        }

        /// <summary>Clears requests and returns the animated transform to its original pose.</summary>
        private void Release()
        {
            SceneAnimationRegistry.Unregister(this);
            Signaled -= Observe;
            source = null;
            interactionPending = requestedCycle = false;
            playback?.Cancel();
            playback = null;
            // Leave the pose under the day manager's control while a reset is active.
            if (initialized && animated != null && reset == null)
            {
                if (tween != null)
                    tween.Stop(TweenStop.Restore);
                else
                    original.Apply(animated);
            }
            tween = null;
            Item?.Release(this);
            initialized = running = false;
            returnPending = automatic = false;
            proximityInside = proximityCompleted = paused = resetPending = false;
        }

        #endregion

        #region Validation

        /// <summary>Checks the applied animation settings and transform target.</summary>
        /// <param name="warning">Receives the first unusable setting or target.</param>
        /// <returns>True when runtime input can bind this animation.</returns>
        protected override bool TryValidateSettings(out string warning)
        {
            return TryValidate(Settings, out warning);
        }

        /// <summary>Checks the animation's settings, source and transform on this item.</summary>
        /// <param name="configuration">Animation settings to check.</param>
        /// <param name="warning">Receives missing targets or a conflicting dynamic Rigidbody.</param>
        /// <returns>True when the selected transform can be controlled directly.</returns>
        public bool TryValidate(TriggerAnimationSettings configuration, out string warning)
        {
            warning = "Configure the transform animation first.";
            if (configuration == null || !configuration.TryValidate(out warning))
                return false;
            if (configuration.Activation == TriggerAnimationActivation.Interaction && configuration.Source.Resolve(gameObject) == null)
            {
                warning = "Select an existing source interaction on the same GameObject as Trigger Animation.";
                return false;
            }
            // Moving a dynamic body's visual child leaves its physics transform under Unity's control.
            Transform target = PlayerHierarchy.Resolve(transform, configuration.Path);
            if (target == null || Item == null || !Item.Owns(target))
                warning = "Choose an unambiguous transform owned by this object.";
            else if (target.TryGetComponent(out Rigidbody body) && !body.isKinematic)
                warning = "Animate a child transform or use a kinematic Rigidbody on the animation target.";
            return warning.Length == 0;
        }

        #endregion

        #region Execution

        /// <summary>Stops the current cycle and prepares a return for Day Flow.</summary>
        /// <returns>The reset request, or null when the return settings or target are invalid.</returns>
        internal TriggerAnimationReset ResetToInitial()
        {
            if (reset != null)
                return reset;
            // Day Flow uses Auto Return settings even when Auto Return is off.
            if (!TryValidate(Settings, out string warning) || !float.IsFinite(Settings.AutoReturnDuration)
                || Settings.AutoReturnDuration < 0f || Settings.Tween == null && !TransformRotation.IsValid(Settings.AutoReturnRotation))
            {
                Debug.LogWarning("Day Flow could not reset Trigger Animation. " + (warning.Length > 0 ? warning
                    : "Check Auto Return Rotation and use a duration of zero or more."), this);
                return null;
            }
            // Cancel pending Eject requests before the day reset takes over.
            running = paused = returnPending = automatic = false;
            interactionPending = requestedCycle = resetPending = proximityInside = proximityCompleted = false;
            TriggerAnimationPlayback request = playback;
            playback = null;
            request?.Cancel();
            Item?.Release(this);
            elapsed = returnWait = 0f;
            Transform target = initialized && animated != null ? animated : PlayerHierarchy.Resolve(transform, Settings.Path);
            reset = new TriggerAnimationReset(this, target);
            return reset;
        }

        /// <summary>Records arrival at the initial pose when the day reset finishes.</summary>
        /// <param name="request">Reset that reached its initial endpoint.</param>
        internal void CompleteReset(TriggerAnimationReset request)
        {
            if (reset == request)
                atB = destinationAtB = Settings.StartAtB;
        }

        /// <summary>Lets ordinary triggers run again once Day Flow releases the reset.</summary>
        /// <param name="request">Reset whose external owner has released it.</param>
        internal void ReleaseReset(TriggerAnimationReset request)
        {
            if (reset != request)
                return;
            reset = null;
            // If enabled during the reset, initialize using the pose the reset left behind.
            if (!initialized && isActiveAndEnabled)
                Initialize(true);
        }

        /// <summary>Checks whether the animation can start a new move with the current locks and carry state.</summary>
        /// <returns>True when a new endpoint transition may start.</returns>
        internal override bool CanExecute()
        {
            return reset == null && initialized && animated != null && !running && !(playback?.AwaitingEffect ?? false) && Available(InteractionChannels.Animation)
                && Item != null && !Item.IsReserved && (animated != Item.transform || !Item.IsCarried);
        }

        /// <summary>Starts a toggle to the opposite pose if an external request does not own the cycle.</summary>
        /// <returns>True when one transition successfully acquired its item.</returns>
        internal override bool Execute()
        {
            if (requestedCycle)
                return false;
            return Begin(false);
        }

        /// <summary>Starts or reuses the outward pose for an Eject request.</summary>
        /// <param name="request">Receives the playback state for the accepted request.</param>
        /// <param name="waitForReturn">Wait for the scheduled automatic return, if this transition has one.</param>
        /// <param name="forceAutoReturn">Hold an already reached endpoint until Eject requests the configured return.</param>
        /// <returns>True when the animation accepted ownership for this request.</returns>
        internal bool TryRequest(out TriggerAnimationPlayback request, bool waitForReturn = false, bool forceAutoReturn = false)
        {
            // Reject requests while another cycle, pause or hold is active.
            request = null;
            if (paused || (playback?.available ?? false) || returnPending && atB == Settings.StartAtB || !CanExecute())
                return false;
            playback = request = new TriggerAnimationPlayback(this, waitForReturn, forceAutoReturn && !waitForReturn);
            requestedCycle = true;
            interactionPending = false;
            // If the target is already at the outward pose, reuse it and handle any requested return.
            if (atB != Settings.StartAtB)
            {
                if (request.HoldEndpoint)
                {
                    returnPending = false;
                    request.Complete(false);
                }
                else if (waitForReturn && Settings.AutoReturn)
                {
                    if (!returnPending)
                        returnWait = Settings.ReturnDelay;
                    returnPending = true;
                    request.Advance(Settings.ToggleDuration + Settings.ReturnDelay - returnWait);
                    request.Complete(true);
                }
                else
                    request.Complete(false);
                return true;
            }
            if (Begin(false))
                return true;
            request.Cancel();
            requestedCycle = false;
            return false;
        }

        /// <summary>Starts the move for a matching local signal or queues it until the item is free.</summary>
        /// <param name="interaction">Interaction that emitted the event.</param>
        /// <param name="moment">Actual event phase emitted by that component.</param>
        private void Observe(ObjectInteraction interaction, InteractionMoment moment)
        {
            // Ignore the start signal from an Eject that already requests this animation.
            if (reset != null || interaction != source || moment != Settings.Moment || !initialized || running || paused || returnPending || requestedCycle
                || !isActiveAndEnabled || IsLocked || !ToolAllowed || interaction is ObjectEject eject && eject.Settings.AnimateBeforeEject && eject.Prerequisite == this)
                return;
            interactionPending = true;
            if (CanExecute())
                Begin(false);
        }

        /// <summary>Reserves the item and begins a toggle or automatic return from the current pose.</summary>
        /// <param name="returning">Whether to use the independent automatic return Settings.</param>
        /// <returns>True when the target was acquired and the transition started.</returns>
        private bool Begin(bool returning)
        {
            // Root motion blocks pickup. Child motion can run while the item is held.
            if (!CanExecute() || !Item.Acquire(this, animated == Item.transform ? InteractionChannels.Grab : InteractionChannels.None))
                return false;
            automatic = returning;
            interactionPending = false;
            returnPending = false;
            from = PlayerToolPose.Read(animated);
            if (Quaternion.Angle(Quaternion.Euler(from.Rotation), Quaternion.Euler((atB ? Settings.StateB : Settings.StateA).Rotation)) < 0.001f)
                from.Rotation = (atB ? Settings.StateB : Settings.StateA).Rotation;
            destinationAtB = returning ? Settings.StartAtB : !atB;
            destination = destinationAtB ? Settings.StateB : Settings.StateA;
            direction = automatic ? Settings.AutoReturnRotation : atB ? Settings.ReturnRotation : Settings.ForwardRotation;
            duration = automatic ? Settings.AutoReturnDuration : Settings.ToggleDuration;
            tweenFrom = tween?.Time ?? 0f;
            elapsed = 0f;
            running = true;
            Signal(InteractionMoment.Started);
            if (running && duration <= 0f)
                Complete();
            return true;
        }

        /// <summary>Checks proximity and advances pending triggers, return delay and active movement.</summary>
        private void Update()
        {
            // Day Flow advances its own reset and keeps the ordinary triggers idle.
            if (reset != null)
                return;
            // Cancel the request if its animated transform disappeared.
            if (initialized && animated == null)
            {
                Release();
                return;
            }
            if (initialized && !requestedCycle && Settings.Activation == TriggerAnimationActivation.Proximity && Time.deltaTime > 0f)
                UpdateProximity();
            if (!requestedCycle && Settings.Activation == TriggerAnimationActivation.Proximity
                && !proximityInside && Settings.OnExit is TriggerAnimationExit.Pause or TriggerAnimationExit.Reset)
                return;
            // Locks and paused game time suspend movement and return timing.
            if (animated == null || !Available(InteractionChannels.Animation) || Time.deltaTime <= 0f)
                return;
            if (!running)
            {
                if (interactionPending && CanExecute())
                    Begin(false);
                else if (returnPending && CanExecute())
                {
                    playback?.Advance(Mathf.Min(Time.deltaTime, Mathf.Max(0f, returnWait)));
                    returnWait -= Time.deltaTime;
                    if (returnWait <= 0f)
                        Begin(true);
                }
                return;
            }
            playback?.Advance(Mathf.Min(Time.deltaTime, Mathf.Max(0f, duration - elapsed)));
            elapsed += Time.deltaTime;
            if (elapsed >= duration)
                Complete();
            else if (tween != null)
                tween.Sample(Mathf.Lerp(tweenFrom, destinationAtB ? tween.Duration : 0f, elapsed / duration));
            else
                PlayerToolPose.Interpolate(from, destination, Mathf.SmoothStep(0f, 1f, elapsed / duration), direction).Apply(animated);
        }

        /// <summary>Sets the exact endpoint, schedules any return and publishes completion.</summary>
        private void Complete()
        {
            // Snap to the endpoint to keep repeated toggles from drifting.
            if (tween != null)
                tween.Sample(destinationAtB ? tween.Duration : 0f);
            else
                destination.Apply(animated);
            atB = destinationAtB;
            running = false;
            returnPending = Settings.AutoReturn && atB != Settings.StartAtB && !(playback?.HoldEndpoint ?? false);
            returnWait = Settings.ReturnDelay;
            Item.Release(this);
            playback?.Complete(returnPending);
            if (!returnPending && !(playback?.AwaitingEffect ?? false))
                requestedCycle = false;
            if (Settings.Activation == TriggerAnimationActivation.Proximity && !returnPending)
                proximityCompleted = !Settings.Loop || !proximityInside;
            Signal(InteractionMoment.Completed);
        }

        /// <summary>Releases the Eject request and starts a return if the caller asks for one.</summary>
        /// <param name="request">Playback handle owned by the requesting Eject.</param>
        /// <param name="forceReturn">Whether to return to the configured initial endpoint regardless of Auto Return.</param>
        internal void ReleaseRequest(TriggerAnimationPlayback request, bool forceReturn)
        {
            if (playback != request)
                return;
            if (forceReturn && (running || atB != Settings.StartAtB))
            {
                // End the current move at its live pose and queue the return immediately.
                running = false;
                paused = false;
                Item?.Release(this);
                returnPending = true;
                returnWait = 0f;
                requestedCycle = true;
                playback = null;
                return;
            }
            if (!running && !returnPending)
                requestedCycle = false;
            playback = null;
        }

        #endregion

        #region Proximity

        /// <summary>Checks the player's entry or exit distance and starts or resumes a proximity cycle.</summary>
        private void UpdateProximity()
        {
            Transform player = HoverObserver.ActivePlayer;
            float distance = proximityInside ? Settings.ExitDistance : Settings.ProximityDistance;
            bool inside = player != null && (player.position - transform.position).sqrMagnitude <= distance * distance;
            if (inside != proximityInside)
            {
                proximityInside = inside;
                if (!inside)
                {
                    ExitProximity();
                    return;
                }
                proximityCompleted = false;
                // Keep a finishing cycle or a pause configured to resume. Otherwise restart the pose.
                if (!running && !(returnPending && Settings.OnExit is TriggerAnimationExit.Finish or TriggerAnimationExit.ReturnToStart)
                    && (Settings.OnExit != TriggerAnimationExit.Pause || !Settings.ResumeOnReentry || !paused && !returnPending))
                    resetPending = true;
            }
            if (resetPending)
            {
                if (!CanExecute())
                    return;
                ResetProximity();
            }
            if (!inside || proximityCompleted || !Available(InteractionChannels.Animation))
                return;
            // Resume paused movement after the item is free again.
            if (paused && CanExecute() && Item.Acquire(this, animated == Item.transform ? InteractionChannels.Grab : InteractionChannels.None))
            {
                paused = false;
                running = true;
            }
            else if (!paused && !running && !returnPending)
                Begin(false);
        }

        /// <summary>Pauses, resets, finishes or returns when the player leaves proximity range.</summary>
        private void ExitProximity()
        {
            // Keep the starting pose if the animation never acquired the item.
            if (!running && !paused && !returnPending && atB == Settings.StartAtB)
            {
                resetPending = false;
                return;
            }
            switch (Settings.OnExit)
            {
                case TriggerAnimationExit.Pause:
                    paused = running;
                    running = false;
                    Item.Release(this);
                    break;
                case TriggerAnimationExit.Reset:
                    if (Item.IsOwnedBy(this) || CanExecute())
                        ResetProximity();
                    else
                        resetPending = true;
                    break;
                case TriggerAnimationExit.ReturnToStart:
                    running = paused = returnPending = false;
                    Item.Release(this);
                    returnPending = true;
                    returnWait = 0f;
                    break;
                case TriggerAnimationExit.Finish:
                    break;
            }
        }

        /// <summary>Restores the initial endpoint before restarting a new proximity cycle.</summary>
        private void ResetProximity()
        {
            running = paused = returnPending = resetPending = false;
            Item.Release(this);
            atB = Settings.StartAtB;
            ApplyEndpoint(atB);
        }

        /// <summary>Binds a configured tween to the card's target for ordinary playback or a day reset.</summary>
        /// <param name="target">Resolved transform owned by this card.</param>
        /// <param name="play">Independent evaluator for the selected target.</param>
        /// <returns>True when a tween is assigned and binds to the target.</returns>
        internal bool TryBindTween(Transform target, out TweenPlayback play)
        {
            return TweenPlayback.TryBind(Settings.Tween, slot => slot == TweenPreset.Root ? target : null, out play, out _);
        }

        /// <summary>Finds the current normalized progress for a day reset.</summary>
        /// <returns>Time between State A at zero and State B at one.</returns>
        internal float TweenProgress => tween != null && tween.Duration > 0f ? tween.Time / tween.Duration : atB ? 1f : 0f;

        /// <summary>Applies an endpoint using the card's current animation format.</summary>
        /// <param name="end">True for State B.</param>
        private void ApplyEndpoint(bool end)
        {
            if (tween != null)
                tween.Sample(end ? tween.Duration : 0f);
            else
                (end ? Settings.StateB : Settings.StateA).Apply(animated);
        }

        /// <summary>Draws the entry and exit radii for the selected proximity animation.</summary>
        private void OnDrawGizmosSelected()
        {
            if (Settings == null || Settings.Activation != TriggerAnimationActivation.Proximity)
                return;
            Gizmos.color = new Color(0.25f, 0.85f, 0.65f, 0.8f);
            Gizmos.DrawWireSphere(transform.position, Settings.ProximityDistance);
            Gizmos.color = new Color(1f, 0.7f, 0.2f, 0.45f);
            Gizmos.DrawWireSphere(transform.position, Settings.ExitDistance);
        }

        #endregion

        #endregion
    }
}
