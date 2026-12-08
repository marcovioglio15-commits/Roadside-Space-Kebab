using CatOnASkateboard.AudioStudio;
using CatOnASkateboard.PlayerStudio;
using CatOnASkateboard.StudioIdentity;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Emits physical sauce from a held action or an autonomous squeeze and timed burst.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(ObjectElasticDeformation))]
    [AddComponentMenu("Objects Logic Studio/Spray Sauce")]
    public sealed class ObjectSpraySauce : ObjectRequestedInteraction
    {
        #region Fields
        [Header("Spray Sauce")]
        [Tooltip("Nozzle pose, physical flow, surface effects and optional capacity.")]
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
        /// <summary>Locally imported nozzle and flow configuration.</summary>
        public SpraySauceSettings Settings => settings;
        /// <summary>Continuous feature identifier used by presets.</summary>
        public override ExtendedInteractionKind Kind => ExtendedInteractionKind.SpraySauce;
        /// <summary>Continuous emission always uses the observer's private input asset.</summary>
        public override bool UsesInput => Action != null;
        /// <summary>Detection applied when the bottle need not be carried.</summary>
        public override TransferTargetSettings Target => settings.Target;
        /// <summary>Whether normal Grab input has yielded to an additional weapon.</summary>
        internal bool IsWeaponControlled => weaponTool != null;

        /// <summary>Whether the held request is currently producing liquid.</summary>
        public bool IsEmitting { get; private set; }
        /// <summary>Seconds left, or positive infinity for an unlimited source.</summary>
        public float Remaining => settings.Limited ? Mathf.Max(0f, settings.Capacity - used) : float.PositiveInfinity;
        /// <summary>Cached source geometry excluded from droplet collisions.</summary>
        internal Collider[] SourceColliders => sourceColliders;
        /// <summary>Player geometry excluded while spraying from a carried source.</summary>
        internal Collider[] PlayerColliders => playerColliders;
        /// <summary>Layers both the spray and its gameplay view can see when a sample leaves the nozzle.</summary>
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
        /// <summary>World outlet used by both physical samples and the visible column.</summary>
        internal Vector3 Outlet => transform.TransformPoint(LocalOutlet);
        /// <summary>Direction at which the continuous stream first leaves the visible nozzle.</summary>
        internal Vector3 OutletDirection => transform.TransformDirection(DeformedForward(nozzleRotation * Vector3.forward)).normalized;
        /// <summary>Local outlet position on the squeezed or resting bottle.</summary>
        private Vector3 LocalOutlet => elastic != null ? elastic.DeformPoint(settings.Nozzle.Position) : settings.Nozzle.Position;
        /// <summary>Newest live sample, or null after release or pool saturation.</summary>
        internal LiquidDroplet Latest => latest;
        /// <summary>Immutable source flags shared by liquid samples until the emitter's identity changes.</summary>
        internal ObjectFlag[] IngredientFlags => exposure.CaptureFlags();
        /// <summary>Stops automatic start effects when the continuous flow finishes.</summary>
        internal override bool VfxRunning => active;
        #endregion
        #region Methods
        #region Lifecycle
        /// <summary>Resets the flow and capacity once at Play entry, including retained scene objects.</summary>
        internal void BeginSession()
        {
            flowAudio.Stop();
            active = IsEmitting = recompress = false;
            heldInput = null;
            weaponPlayer = null;
            weaponTool = null;
            squeezeRemaining = burstRemaining = 0f;
            used = pending = nextDeposit = 0f;
            depositReceiver = null;
            exposure.Clear();
            OnEnable();
        }

        /// <summary>Registers valid flow once without resetting partially used capacity.</summary>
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
        /// <summary>Stops emission and withdraws input when disabled or stored.</summary>
        protected override void OnDisable()
        {
            if (InteractionRuntimeState.IsStaging)
                return;
            StopEmission();
            exposure.Release();
            ready = false;
            base.OnDisable();
        }
        /// <summary>Rebuilds collision exclusions and colour sources after assembly changes.</summary>
        internal void RefreshGeometry()
        {
            // Update the palette for future samples after an active source changes shape or materials.
            sourceColliders = GetComponentsInChildren<Collider>(true);
            palette ??= new SurfacePalette(Item);
            palette.RefreshGeometry();
            if (active)
                RefreshPalette();
        }

        /// <summary>Resolves the palette at a burst or geometry change so emission can reuse the mix.</summary>
        private void RefreshPalette()
        {
            palette.Refresh(settings.Trail);
            flowColors = palette.ResolveSprayBlend(settings.Trail.ColorBlend);
        }
        #endregion
        #region Emission
        /// <summary>Checks live capacity and locks before competing for a held request.</summary>
        /// <returns>True when a new held request may start emission.</returns>
        internal override bool CanRequest()
        {
            return weaponTool == null && CanContinue() && (!active || settings.Emission == SprayEmissionMode.TimedBurst);
        }
        /// <summary>Checks non-input conditions while an existing held request continues.</summary>
        /// <returns>True while flow is available and capacity remains.</returns>
        internal bool CanContinue()
        {
            return ready && Remaining > 0f && Available(InteractionChannels.Continuous, weaponTool) && (!settings.HeldOnly || Item.IsCarried);
        }
        /// <summary>Starts physical emission after common input arbitration selects this object.</summary>
        /// <returns>True when this request starts the flow.</returns>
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

        /// <summary>Switches this spray between its ordinary request and its carried weapon input.</summary>
        /// <param name="player">Additional weapon owner, or null when dropped.</param>
        /// <param name="tool">Captured tool identity for this source.</param>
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

        /// <summary>Prepares the common flow, discharge geometry and squeeze.</summary>
        /// <param name="duration">Available time for actual emission.</param>
        private void StartEmission(float duration)
        {
            heldInput = null;
            active = true;
            burstRemaining = duration;
            pending = 0f;
            latest = null;
            RefreshPalette();
            SpraySurfaceReceiver.Discover();
            // A coherent burst shares a base speed and width across its physical samples.
            flowSpeed = Random.Range(settings.Speed.x, settings.Speed.y);
            flowRadius = Random.Range(settings.Radius.x, settings.Radius.y);
            playerColliders = Item.IsCarried && HoverObserver.ActivePlayer != null
                ? HoverObserver.ActivePlayer.GetComponentsInChildren<Collider>(true) : null;
            PrepareSqueeze(false);
            // A weapon samples the cursor separately for its rendered pose and each physics step.
            aimPoseFrame = -1;
            if (weaponTool != null || settings.Emission == SprayEmissionMode.Hold || squeezeRemaining <= 0f)
                BeginFlow();
            Signal(InteractionMoment.Started);
        }
        /// <summary>Retains the private held action so physics cannot emit after a release between observer updates.</summary>
        /// <param name="button">Private player action selected by the observer.</param>
        /// <returns>True when the held request started emission.</returns>
        internal bool Request(InteractionButton button)
        {
            if (button == null || settings.Emission == SprayEmissionMode.Hold && !button.Held || !Request())
                return false;
            heldInput = settings.Emission == SprayEmissionMode.Hold ? button : null;
            return true;
        }
        /// <summary>Releases visual pressure without removing liquid that has already left the nozzle.</summary>
        internal void StopEmission()
        {
            flowAudio.Stop();
            if (!active)
                return;
            active = IsEmitting = recompress = aimed = false;
            squeezeRemaining = burstRemaining = 0f;
            heldInput = null;
            pending = 0f;
            latest = null;
            if (settings.Squeeze && elastic != null)
                elastic.SetPressure(0f, settings.SqueezeAxis, settings.SqueezeDuration);
            Signal(InteractionMoment.Completed);
        }
        /// <summary>Consumes capacity in simulation time and emits only from the bounded liquid pool.</summary>
        private void FixedUpdate()
        {
            if (!active)
                return;
            if (!CanContinue() || heldInput != null && !heldInput.Held)
            {
                StopEmission();
                return;
            }
            // Integrate flow and capacity in simulation time, so pausing never drains the source.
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

        /// <summary>Applies a repeated press without duplicating start/completion events or refilling capacity.</summary>
        private void RepeatBurst()
        {
            if (settings.Repeat is SprayRepeatPolicy.ResetDuration or SprayRepeatPolicy.RepeatSqueezeAndReset)
                burstRemaining = settings.BurstDuration;
            if (settings.Repeat is SprayRepeatPolicy.RepeatSqueeze or SprayRepeatPolicy.RepeatSqueezeAndReset)
                PrepareSqueeze(true);
        }

        /// <summary>Prepares pressure before a timed burst, optionally releasing the current compression first.</summary>
        /// <param name="repeat">Whether this preparation follows another press in the same burst.</param>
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

        /// <summary>Consumes preparation time before charging any liquid capacity or burst time.</summary>
        /// <param name="duration">Scaled time available in this physics step.</param>
        /// <returns>Time remaining for actual emission after pressure preparation.</returns>
        private float PrepareFlow(float duration)
        {
            if (IsEmitting)
                return duration;
            // At most two pressure phases can finish in a step, even with very short squeeze durations.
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

        /// <summary>Starts a new connected liquid segment after any preparation gap.</summary>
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
        /// <summary>Captures the tool and input for this physical droplet.</summary>
        /// <param name="position">World nozzle position at launch.</param>
        /// <returns>Weapon contact data for this droplet.</returns>
        internal PlayerAdditionalShot CaptureWeaponShot(Vector3 position)
        {
            return weaponPlayer != null ? weaponPlayer.CaptureAdditionalShot(transform, position) : default;
        }

        /// <summary>Points the bottle along the ballistic launch while the weapon is spraying.</summary>
        /// <param name="pose">Clean carry position and rotation before the collision solver.</param>
        /// <returns>Carry pose with the nozzle aimed at the compensated cursor point.</returns>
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

            // Solve around the held origin. The offset muzzle stays attached to the cap.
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
            aimed = true;
            // The cursor and the emitted samples share the view's receiving layers.
            aimLayers = settings.Layers.value & visibleLayers;
            aimPoint = SpraySurfaceReceiver.Cast(ray, distance, aimLayers, transform,
                HoverObserver.ActivePlayer, out RaycastHit contact, out _) ? contact.point : ray.GetPoint(distance);
        }

        /// <summary>Emits regularly spaced samples with the burst mix and physical variation.</summary>
        /// <param name="age">Fraction of the current physics step already elapsed since this sample was due.</param>
        private void Emit(float age)
        {
            // Cohesion varies launch direction, speed and radius around the current outlet.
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
        /// <summary>Applies shared marks and optional exposure changes at a native liquid hit.</summary>
        /// <param name="contact">Exact surface triangle, hit point and outward normal.</param>
        /// <param name="renderer">Visible mesh associated with this impact.</param>
        /// <param name="velocity">Incoming liquid motion.</param>
        /// <param name="item">Receiving item resolved once by the physical sample.</param>
        /// <param name="colors">Palette retained when the impacting sample was emitted.</param>
        internal void Hit(in RaycastHit contact, Renderer renderer, Vector3 velocity, ObjectItem item, in SprayColorBlend colors)
        {
            // Pick the deposit timing from the receiving rule and use the incoming sample's colour mix.
            SpraySurfaceRule rule = exposure.Hit(this, item);
            bool customTrail = rule != null && rule.TrailMode != SprayTrailMode.Normal;
            if ((settings.LeaveTrail || customTrail) && (settings.DepositLayers.value & 1 << renderer.gameObject.layer) != 0
                && (renderer != depositReceiver || Time.time >= nextDeposit))
            {
                if (!SurfaceMarkPool.Deposit(contact.collider, contact.point, contact.normal, velocity, settings.Trail, null,
                    new SurfaceMarkTiming(settings.Trail, customTrail ? rule : null), colors, renderer, contact))
                    return;
                depositReceiver = renderer;
                nextDeposit = Time.time + settings.DepositInterval;
            }
        }
        #endregion
        #region Validation
        /// <summary>Checks applied data and the required input binding.</summary>
        /// <param name="warning">Receives the first invalid setting.</param>
        /// <returns>True when emission can register with the observer.</returns>
        public override bool TryValidate(out string warning)
        {
            return TryValidate(settings, Action, out warning);
        }
        /// <summary>Checks a detached proposal before Apply.</summary>
        /// <param name="proposal">Pending flow configuration.</param>
        /// <param name="button">Pending Button action reference.</param>
        /// <param name="warning">Receives invalid settings or missing input.</param>
        /// <returns>True when the proposal can run.</returns>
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
