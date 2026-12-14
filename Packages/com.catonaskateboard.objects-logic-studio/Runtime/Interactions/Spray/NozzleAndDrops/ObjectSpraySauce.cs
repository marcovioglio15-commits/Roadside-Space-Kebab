using CatOnASkateboard.AudioStudio;
using CatOnASkateboard.PlayerStudio;
using CatOnASkateboard.StudioIdentity;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Runs the bottle's spray and decides what its drops leave on a surface.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(ObjectElasticDeformation))]
    [AddComponentMenu("Objects Logic Studio/Spray Sauce")]
    public sealed class ObjectSpraySauce : ObjectRequestedInteraction
    {
        #region Fields
        [Header("Spray Sauce")]
        [Tooltip("Spray settings for this bottle and its surface effects.")]
        [SerializeField]
        private SpraySauceSettings settings = new SpraySauceSettings();
        private readonly SprayExposure exposure = new SprayExposure();
        private SurfacePalette palette;
        private ObjectElasticDeformation elastic;
        private Rigidbody body;
        private Collider[] sourceColliders;
        private Collider[] playerColliders;
        private LiquidDroplet latest;
        private uint latestGeneration;
        private float flowSpeed;
        private float flowRadius;
        private SprayColorBlend flowColors;
        private float used;
        private float pending;
        private float nextDeposit;
        private Renderer depositReceiver;
        private bool ready;
        private InteractionButton heldInput;
        private float squeezeRemaining;
        private float burstRemaining;
        private bool recompress;
        private bool active;
        private PlayerTools weaponPlayer;
        private PlayerTool weaponTool;
        private int aimPoseFrame = -1;
        private int aimLayers;
        private bool aimed;
        private Vector3 aimPoint;
        private Quaternion nozzleRotation;
        private readonly InteractionAudioLoop flowAudio = new InteractionAudioLoop();
        #endregion
        #region Properties
        /// <summary>Spray settings applied to this bottle.</summary>
        public SpraySauceSettings Settings => settings;
        /// <summary>Interaction type used by presets and the editor.</summary>
        public override ExtendedInteractionKind Kind => ExtendedInteractionKind.SpraySauce;
        /// <summary>Whether the bottle has an action for spraying outside a weapon slot.</summary>
        public override bool UsesInput => Action != null;
        /// <summary>How to target the bottle in the scene when Held Only is off.</summary>
        public override TransferTargetSettings Target => settings.Target;
        /// <summary>Whether an equipped weapon controls the spray.</summary>
        internal bool IsWeaponControlled => weaponTool != null;

        /// <summary>Whether drops are being emitted. A timed burst may still be squeezing.</summary>
        public bool IsEmitting { get; private set; }
        /// <summary>Seconds left, or positive infinity for an unlimited source.</summary>
        public float Remaining => settings.Limited ? Mathf.Max(0f, settings.Capacity - used) : float.PositiveInfinity;
        /// <summary>Bottle colliders excluded from drop collisions.</summary>
        internal Collider[] SourceColliders => sourceColliders;
        /// <summary>Player geometry excluded while spraying from a carried source.</summary>
        internal Collider[] PlayerColliders => playerColliders;
        /// <summary>Spray layers that are also visible to the active camera.</summary>
        internal int ImpactLayers
        {
            get
            {
                if (aimed)
                    return aimLayers;
                Camera view = HoverObserver.ActiveView;
                return settings.Layers.value & (view != null && view.isActiveAndEnabled ? view.cullingMask : ~0);
            }
        }
        /// <summary>Nozzle position in world space, shared by the drops and the jet mesh.</summary>
        internal Vector3 Outlet => transform.TransformPoint(LocalOutlet);
        /// <summary>World direction of the nozzle after bottle deformation.</summary>
        internal Vector3 OutletDirection => transform.TransformDirection(DeformedForward(nozzleRotation * Vector3.forward)).normalized;
        /// <summary>Local outlet position on the squeezed or resting bottle.</summary>
        private Vector3 LocalOutlet => elastic != null ? elastic.DeformPoint(settings.Nozzle.Position) : settings.Nozzle.Position;
        /// <summary>Newest live sample, or null after release or pool saturation.</summary>
        internal LiquidDroplet Latest => latest;
        /// <summary>Copy of the bottle's ingredient flags for the next drops.</summary>
        internal ObjectFlag[] IngredientFlags => exposure.CaptureFlags();
        /// <summary>Spray shared by the droplets launched during the current activation.</summary>
        internal SprayEmission Emission { get; private set; }
        /// <summary>Keeps start effects active through squeezing and spraying.</summary>
        internal override bool VfxRunning => active;
        #endregion
        #region Methods
        #region Lifecycle
        /// <summary>Refills the bottle when a new Play session starts.</summary>
        internal void BeginSession()
        {
            flowAudio.Stop();
            active = IsEmitting = recompress = false;
            Emission = null;
            heldInput = null;
            weaponPlayer = null;
            weaponTool = null;
            squeezeRemaining = burstRemaining = 0f;
            used = pending = nextDeposit = 0f;
            depositReceiver = null;
            exposure.Clear();
            OnEnable();
        }

        /// <summary>Checks the settings and reconnects input while keeping the amount already used.</summary>
        protected override void OnEnable()
        {
            if (InteractionRuntimeState.IsStaging)
                return;
            if (!Application.isPlaying)
                return;
            ready = TryValidate(out string warning);
            if (!ready)
            {
                Debug.LogWarning(warning, this);
                return;
            }
            elastic = GetComponent<ObjectElasticDeformation>();
            nozzleRotation = Quaternion.Euler(settings.Nozzle.Rotation);
            exposure.Bind(Item.Identity);
            body = GetComponent<Rigidbody>();
            RefreshGeometry();
            base.OnEnable();
        }
        /// <summary>Releases the spray input when the bottle is disabled or put away.</summary>
        protected override void OnDisable()
        {
            if (InteractionRuntimeState.IsStaging)
                return;
            StopEmission();
            exposure.Release();
            ready = false;
            base.OnDisable();
        }
        /// <summary>Refreshes the bottle's colliders and palette after an assembly change.</summary>
        internal void RefreshGeometry()
        {
            // Drops already in flight keep their original colors.
            sourceColliders = GetComponentsInChildren<Collider>(true);
            palette ??= new SurfacePalette(Item);
            palette.RefreshGeometry();
            if (active)
                RefreshPalette();
        }

        /// <summary>Samples the colors once for the current spray.</summary>
        private void RefreshPalette()
        {
            palette.Refresh(settings.Trail);
            flowColors = palette.ResolveSprayBlend(settings.Trail.ColorBlend);
        }
        #endregion
        #region Emission
        /// <summary>Checks if the bottle can claim a press from the shared input.</summary>
        /// <returns>True if the press can start or repeat a spray.</returns>
        internal override bool CanRequest()
        {
            return weaponTool == null && CanContinue() && (!active || settings.Emission == SprayEmissionMode.TimedBurst);
        }
        /// <summary>Checks capacity, interaction locks, and the carry requirement.</summary>
        /// <returns>True if the bottle is free to spray.</returns>
        internal bool CanContinue()
        {
            return ready && Remaining > 0f && Available(InteractionChannels.Continuous, weaponTool) && (!settings.HeldOnly || Item.IsCarried);
        }
        /// <summary>Starts the spray or handles another press during a timed burst.</summary>
        /// <returns>True if the request was accepted.</returns>
        internal override bool Request()
        {
            if (!CanRequest())
                return false;
            if (active)
            {
                RepeatBurst();
                return true;
            }
            StartEmission(settings.BurstDuration);
            return true;
        }

        /// <summary>Stops the current spray before changing who controls it.</summary>
        /// <param name="player">Additional weapon owner, or null when dropped.</param>
        /// <param name="tool">Equipped tool used to report weapon hits.</param>
        internal void SetWeapon(PlayerTools player, PlayerTool tool)
        {
            StopEmission();
            weaponPlayer = player;
            weaponTool = tool;
        }

        /// <summary>Starts a burst or continuous stream using the additional weapon's timing.</summary>
        /// <param name="duration">Emission time, or positive infinity until release.</param>
        /// <returns>True when the equipped spray started.</returns>
        internal bool FireWeapon(float duration)
        {
            if (weaponTool == null || !CanContinue())
                return false;
            StopEmission();
            StartEmission(duration);
            return active;
        }

        /// <summary>Sets up a new jet and squeezes the bottle if enabled.</summary>
        /// <param name="duration">Seconds of spray allowed after preparation.</param>
        private void StartEmission(float duration)
        {
            heldInput = null;
            active = true;
            Emission = new SprayEmission();
            burstRemaining = duration;
            pending = 0f;
            latest = null;
            RefreshPalette();
            SpraySurfaceReceiver.Discover();
            // Cohesion blends each drop toward the same speed and radius.
            flowSpeed = Random.Range(settings.Speed.x, settings.Speed.y);
            flowRadius = Random.Range(settings.Radius.x, settings.Radius.y);
            playerColliders = Item.IsCarried && HoverObserver.ActivePlayer != null
                ? HoverObserver.ActivePlayer.GetComponentsInChildren<Collider>(true) : null;
            PrepareSqueeze(false);
            aimPoseFrame = -1;
            if (weaponTool != null || settings.Emission == SprayEmissionMode.Hold || squeezeRemaining <= 0f)
                BeginFlow();
            Signal(InteractionMoment.Started);
        }
        /// <summary>Keeps the button for a held spray so the next physics step can see a release immediately.</summary>
        /// <param name="button">Private player action selected by the observer.</param>
        /// <returns>True when the held request started emission.</returns>
        internal bool Request(InteractionButton button)
        {
            if (button == null || settings.Emission == SprayEmissionMode.Hold && !button.Held || !Request())
                return false;
            heldInput = settings.Emission == SprayEmissionMode.Hold ? button : null;
            return true;
        }
        /// <summary>Stops new drops and releases the squeeze. Airborne drops keep flying.</summary>
        internal void StopEmission()
        {
            flowAudio.Stop();
            if (!active)
                return;
            active = IsEmitting = recompress = aimed = false;
            Emission = null;
            squeezeRemaining = burstRemaining = 0f;
            heldInput = null;
            pending = 0f;
            latest = null;
            if (settings.Squeeze && elastic != null)
                elastic.SetPressure(0f, settings.SqueezeAxis, settings.SqueezeDuration);
            Signal(InteractionMoment.Completed);
        }
        /// <summary>Spends the seconds of spray used in this step and launches the drops due.</summary>
        private void FixedUpdate()
        {
            if (!active)
                return;
            if (!CanContinue() || heldInput != null && !heldInput.Held)
            {
                StopEmission();
                return;
            }
            RefreshAim();
            float duration = PrepareFlow(Time.fixedDeltaTime);
            if (!IsEmitting || duration <= 0f)
                return;
            duration = Mathf.Min(duration, Remaining);
            bool timed = weaponTool != null || settings.Emission == SprayEmissionMode.TimedBurst;
            if (timed)
            {
                duration = Mathf.Min(duration, burstRemaining);
                burstRemaining -= duration;
            }
            used += duration;
            // Keep the fractional drop for the next step so Rate stays consistent.
            pending += duration * settings.Rate;
            while (pending >= 1f)
            {
                pending -= 1f;
                Emit(pending / settings.Rate);
            }
            if (Remaining <= 0f || timed && burstRemaining <= 0f)
                StopEmission();
            flowAudio.Tick(settings.FlowSound && IsEmitting, "sfx_saucespread", transform);
        }

        #endregion
        #region Burst Preparation

        /// <summary>Repeats the squeeze or resets the timer according to Repeat.</summary>
        private void RepeatBurst()
        {
            if (settings.Repeat is SprayRepeatPolicy.ResetDuration or SprayRepeatPolicy.RepeatSqueezeAndReset)
                burstRemaining = settings.BurstDuration;
            if (settings.Repeat is SprayRepeatPolicy.RepeatSqueeze or SprayRepeatPolicy.RepeatSqueezeAndReset)
                PrepareSqueeze(true);
        }

        /// <summary>Moves the bottle and pauses a timed burst until the squeeze is ready.</summary>
        /// <param name="repeat">Release the current squeeze before compressing again.</param>
        private void PrepareSqueeze(bool repeat)
        {
            if (!settings.Squeeze || elastic == null || !elastic.isActiveAndEnabled)
                return;
            elastic.SetPressure(repeat ? 0f : settings.Compression, settings.SqueezeAxis, settings.SqueezeDuration);
            if (!repeat && settings.SqueezeSound)
                StudioAudio.Play("sfx_bottlesqueze", transform);
            if (weaponTool != null || settings.Emission != SprayEmissionMode.TimedBurst)
                return;
            IsEmitting = false;
            flowAudio.Stop();
            latest = null;
            pending = 0f;
            recompress = repeat;
            squeezeRemaining = settings.SqueezeDuration;
        }

        /// <summary>Advances the squeeze before spending the rest of the physics step on spray.</summary>
        /// <param name="duration">Scaled time available in this physics step.</param>
        /// <returns>Seconds left to spray in this step.</returns>
        private float PrepareFlow(float duration)
        {
            if (IsEmitting)
                return duration;
            // A repeated squeeze can release and press again within the same physics step.
            while (squeezeRemaining <= duration)
            {
                duration -= squeezeRemaining;
                if (!recompress)
                {
                    squeezeRemaining = 0f;
                    BeginFlow();
                    return duration;
                }
                recompress = false;
                squeezeRemaining = settings.SqueezeDuration;
                if (elastic != null && elastic.isActiveAndEnabled)
                {
                    elastic.SetPressure(settings.Compression, settings.SqueezeAxis, settings.SqueezeDuration);
                    if (settings.SqueezeSound)
                        StudioAudio.Play("sfx_bottlesqueze", transform);
                }
            }
            squeezeRemaining -= duration;
            return 0f;
        }

        /// <summary>Starts the spray sound and queues or launches the first drop.</summary>
        private void BeginFlow()
        {
            IsEmitting = true;
            flowAudio.Tick(settings.FlowSound, "sfx_saucespread", transform);
            // Let Grab point the bottle in LateUpdate before the first aimed sample leaves it.
            if (weaponTool != null)
                pending = 1f;
            else
                Emit(0f);
        }

        #endregion
        #region Liquid Samples
        /// <summary>Saves who fired the drop so it can report a hit if the bottle is dropped.</summary>
        /// <param name="position">World nozzle position at launch.</param>
        /// <returns>Weapon hit data, or an empty shot for normal spray.</returns>
        internal PlayerAdditionalShot CaptureWeaponShot(Vector3 position)
        {
            return weaponPlayer != null ? weaponPlayer.CaptureAdditionalShot(transform, position) : default;
        }

        /// <summary>Turns the carried bottle so the nozzle points along the aimed shot.</summary>
        /// <param name="pose">Carry pose before aiming and obstacle checks.</param>
        /// <returns>The carry pose with the aim rotation, when aim is available.</returns>
        internal Pose PointOutlet(Pose pose)
        {
            if (!active || weaponPlayer == null)
                return pose;

            // The camera has completed its turn before Grab presents the rack.
            if (!Time.inFixedTimeStep && aimPoseFrame != Time.frameCount)
            {
                aimPoseFrame = Time.frameCount;
                RefreshAim();
            }
            if (!aimed)
                return pose;

            // Rotate around the carry point while accounting for the nozzle offset.
            Vector3 offset = pose.rotation * Vector3.Scale(LocalOutlet, transform.lossyScale);
            Vector3 forward = pose.rotation * DeformedForward(nozzleRotation * Vector3.forward).normalized;
            Vector3 target = aimPoint - settings.WeaponFire.GravityOffset(settings.Lifetime, 0f, out _);
            return new Pose(pose.position, PlayerTools.AlignAdditionalOutlet(pose, offset, forward, target));
        }

        /// <summary>Applies current bottle compression to an object-local nozzle direction.</summary>
        /// <param name="direction">Direction before deformation.</param>
        /// <returns>Local direction to use on the visible bottle.</returns>
        private Vector3 DeformedForward(Vector3 direction)
        {
            return elastic != null ? elastic.DeformDirection(direction) : direction;
        }

        /// <summary>Samples the cursor aim once for all droplets emitted in this step.</summary>
        private void RefreshAim()
        {
            aimed = false;
            if (weaponPlayer == null || !weaponPlayer.TryGetAdditionalAimRay(transform, out Ray ray, out float distance, out int visibleLayers))
                return;
            // Restrict the cursor ray to points the nozzle can reach, even when the camera is offset.
            if (!SprayFlightRange.Clip(Outlet, settings.MaximumRange * settings.MaximumRange, ref ray, ref distance))
                return;
            aimed = true;
            aimLayers = settings.Layers.value & visibleLayers;
            aimPoint = SpraySurfaceReceiver.Cast(ray, distance, aimLayers, transform,
                HoverObserver.ActivePlayer, out SpraySurfaceHit contact) ? contact.Point : ray.GetPoint(distance);
        }

        /// <summary>Launches one drop from the current nozzle pose.</summary>
        /// <param name="age">Seconds since the drop was due in this physics step.</param>
        private void Emit(float age)
        {
            Vector3 position = Outlet;
            float variation = 1f - settings.Cohesion;
            Vector2 spread = Random.insideUnitCircle * Mathf.Tan(settings.Spread * Mathf.Deg2Rad) * variation;
            Vector3 localDirection = nozzleRotation * new Vector3(spread.x, spread.y, 1f);
            Vector3 direction = transform.TransformDirection(DeformedForward(localDirection)).normalized;
            float speed = Mathf.Lerp(flowSpeed, Random.Range(settings.Speed.x, settings.Speed.y), variation) * settings.LaunchPower;
            Vector3 velocity = direction * speed
                + (body != null ? body.GetPointVelocity(position) * settings.InheritVelocity : Vector3.zero);
            float radius = Mathf.Lerp(flowRadius, Random.Range(settings.Radius.x, settings.Radius.y), variation);
            // Aimed shots solve their own launch, without adding random spread or bottle velocity.
            bool aimedShot = aimed && (aimPoint - position).sqrMagnitude > 0.000001f;
            if (aimedShot)
                velocity = settings.WeaponFire.Velocity(aimPoint - position, speed, settings.Lifetime, age);
            latest = LiquidPool.Emit(this, position, velocity, in flowColors, radius, age, aimedShot,
                latest != null && latest.Generation == latestGeneration && latest.gameObject.activeSelf && latest.Source == this ? latest : null);
            latestGeneration = latest != null ? latest.Generation : 0;
        }
        /// <summary>Advances exposure and leaves a mark when the surface allows it.</summary>
        /// <param name="contact">Triangle, point, and normal at impact.</param>
        /// <param name="velocity">Drop velocity on impact.</param>
        /// <param name="item">Item hit by the drop, if any.</param>
        /// <param name="colors">Colors saved when the drop was fired.</param>
        internal void Hit(in SpraySurfaceHit contact, Vector3 velocity, ObjectItem item, in SprayColorBlend colors)
        {
            // Every hit advances exposure, even during the deposit delay.
            SpraySurfaceRule rule = exposure.Hit(this, item);
            bool customTrail = rule != null && rule.TrailMode != SprayTrailMode.Normal;
            Renderer renderer = contact.Surface.Renderer;
            if ((settings.LeaveTrail || customTrail) && (settings.DepositLayers.value & 1 << renderer.gameObject.layer) != 0
                && (renderer != depositReceiver || Time.time >= nextDeposit))
            {
                if (!SurfaceMarkPool.DepositSpray(contact, velocity, settings.Trail,
                    new SurfaceMarkTiming(settings.Trail, customTrail ? rule : null), colors))
                    return;
                depositReceiver = renderer;
                nextDeposit = Time.time + settings.DepositInterval;
            }
        }
        #endregion
        #region Validation
        /// <summary>Checks applied data and the required input binding.</summary>
        /// <param name="warning">Gets the first warning about the settings.</param>
        /// <returns>True when emission can register with the observer.</returns>
        public override bool TryValidate(out string warning)
        {
            return TryValidate(settings, Action, out warning);
        }
        /// <summary>Checks spray settings before applying the editor draft.</summary>
        /// <param name="proposal">Spray settings from the draft.</param>
        /// <param name="button">Action chosen for normal spray.</param>
        /// <param name="warning">First setting or binding that needs a fix.</param>
        /// <returns>True if the draft can run.</returns>
        public bool TryValidate(SpraySauceSettings proposal, InputActionReference button, out string warning)
        {
            warning = "Configure Spray Sauce.";
            if (proposal == null || !proposal.TryValidate(out warning))
                return false;
            bool weapon = TryGetComponent<ObjectTemporaryWeapon>(out _);
            if (weapon && (proposal.WeaponFire == null || !proposal.WeaponFire.IsValid(proposal.Lifetime)))
            {
                warning = "Use positive fire timings. The aimed arc must finish before the droplet lifetime.";
                return false;
            }
            return ValidateInput(!weapon || button != null, button, out warning);
        }
        #endregion
        #endregion
    }
}
