using CatOnASkateboard.AudioStudio;
using CatOnASkateboard.PlayerStudio;
using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Carries one authored rigidbody without parenting it to the player or creating runtime objects.</summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(100)]
    [RequireComponent(typeof(Rigidbody))]
    [AddComponentMenu("Objects Logic Studio/Object Grab")]
    public sealed class ObjectGrab : ObjectSingleInteraction, IPlayerToolShotOwner
    {
        #region Serialized Fields

        [Header("Grab")]
        [Tooltip("Targeting, carry pose, pickup transition and held collision behaviour.")]
        [SerializeField]
        private GrabSettings settings = new GrabSettings();
        [Header("Debug")]
        [Tooltip("Show the target anchor and grab range when this object is selected.")]
        [SerializeField]
        private bool drawGizmos = true;

        #endregion

        #region State

        private readonly CarryCollisions collisions = new CarryCollisions();
        private readonly CarryCollisions sourceCollisions = new CarryCollisions();
        private readonly CarryCollisions scoopCollisions = new CarryCollisions();
        private ScoopRun scoop;
        private readonly CarryMotion motion = new CarryMotion();
        private readonly PhysicalPickup physical = new PhysicalPickup();
        private Rigidbody body;
        private Collider[] colliders;
        private PhysicsMaterial[] surfaces;
        private ObjectHover[] hovers;
        private CarryBodyState original;
        private Transform carryFrame;
        private Transform carryPlayer;
        private Vector3 startPosition;
        private Quaternion startRotation;
        private float started;
        private float pickupDuration;
        private Transform pickupSource;
        private bool firstFollow;
        private bool pickupCompleted;
        private bool grabbedOnce;
        private float nextImpact;
        private ObjectDrop drop;
        private ObjectThrow throwing;
        private ObjectDegradation degradation;
        private ObjectTemporaryWeapon weapon;
        private PlayerTools carryTools;

        #endregion

        #region Properties

        /// <summary>Pickup transition duration available to this interaction's automatic start effect.</summary>
        internal override float VfxDuration => IsHeld ? pickupDuration : settings.Instant ? 0f : settings.TransitionDuration;
        /// <summary>Whether pickup is still progressing rather than already carried or cancelled.</summary>
        internal override bool VfxRunning => IsHeld && !pickupCompleted;

        /// <summary>Settings used for targeting and carrying.</summary>
        public GrabSettings Settings => settings;
        /// <summary>Logical recipe and consumption units contributed by this physical object.</summary>
        public int Units => settings.Units;
        /// <summary>Identifies the Grab feature in the tool.</summary>
        public override SingleInteractionKind Kind => SingleInteractionKind.Grab;
        /// <summary>Whether this object currently belongs to the observer's carry slot.</summary>
        public bool IsHeld { get; private set; }
        /// <summary>Reports Grab ownership to optional weapon force filters.</summary>
        bool IPlayerToolShotOwner.IsCarried => IsHeld;
        /// <summary>Changes once for an explicit Drop or Throw; interrupted carry and passive movement do not count.</summary>
        internal uint ReleaseRevision { get; private set; }
        /// <summary>Changes only after a successful player pickup, rearming rejected-contact dialogue.</summary>
        internal uint PickupRevision { get; private set; }
        /// <summary>Suspended ingredients require a deliberate Drop, Throw or station placement before automatic assembly.</summary>
        internal bool RequiresAssemblyPlacement { get; set; }
        /// <summary>Blocks dismantled ingredients until the player explicitly drops or throws them.</summary>
        internal bool RequiresAssemblyRelease { get; set; }
        /// <summary>Owned rigidbody used by release actions.</summary>
        public Rigidbody Body => body;
        /// <summary>Whether selected-object debug geometry is enabled.</summary>
        public bool DrawGizmos => drawGizmos;
        /// <summary>Current unobstructed carry anchor for selected-object diagnostics.</summary>
        public Vector3 CarryTarget => carryFrame != null ? CarryPose.position : transform.position;
        /// <summary>World point tested against grab distance and camera targeting.</summary>
        public Vector3 WorldTarget => transform.TransformPoint(settings.TargetOffset);
        /// <summary>Cached solid and trigger colliders owned by this body.</summary>
        internal Collider[] Colliders => colliders;
        /// <summary>Player root whose carry motion currently owns this body.</summary>
        internal Transform Carrier => carryPlayer;
        /// <summary>Temporary magnet placement shared by undecided recipes on one assembly table.</summary>
        internal AssemblyIngredientDock Dock { get; set; }
        /// <summary>Container cached at activation for direct held scoops.</summary>
        internal ObjectContainer[] CarryContainers { get; private set; }
        /// <summary>Supply cycle to which a released floating portion can return.</summary>
        internal ScoopDisplay ScoopSupply { get; set; }
        /// <summary>Release revision captured when the portion entered its magnet.</summary>
        internal uint ScoopReleaseRevision { get; set; }
        /// <summary>Scaled time of the latest player Throw in this loose lifetime.</summary>
        internal double LastThrowTime { get; private set; } = double.NegativeInfinity;
        /// <summary>Whether ordinary pickup has finished and can accept a scoop pose.</summary>
        internal bool CanScoop => IsHeld && pickupCompleted && !physical.Active;
        /// <summary>Configured grab offset and rotation in the current carry frame.</summary>
        internal Pose CarryPose => carryTools != null && carryTools.TryGetAdditionalWeaponPose(transform, out Pose pose)
            ? weapon != null && !weapon.UsesRackClearance ? weapon.PointOutlet(pose) : pose
            : new Pose(carryFrame.position + carryFrame.rotation * settings.Offset,
                carryFrame.rotation * Quaternion.Euler(settings.Rotation));

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Clears release eligibility and pickup audio when entering a new Play session with scene reload disabled.</summary>
        internal void ResetSessionState()
        {
            // Inventory suspension within a session preserves first-grab history.
            RequiresAssemblyPlacement = false;
            RequiresAssemblyRelease = false;
            ReleaseRevision = 0;
            LastThrowTime = double.NegativeInfinity;
            PickupRevision = 0;
            grabbedOnce = false;
            nextImpact = 0f;
        }

        /// <summary>Arms collision audio for an output already carried through a successful Slice replacement.</summary>
        internal void RecordCarryTransfer()
        {
            // The carrier performs the pickup; each released piece retains that pickup history without another cue.
            grabbedOnce = true;
        }

        /// <summary>Plays physical impacts only after pickup has armed the item and it is released.</summary>
        /// <param name="collision">Contact manifold supplied by Unity physics.</param>
        private void OnCollisionEnter(Collision collision)
        {
            physical.Contact(collision);
            ScoopSupply?.Return(this, collision.collider, true);
            // Held, consumed and stored items never emit ingredient impact sounds.
            if (!grabbedOnce || IsHeld || Item != null && (Item.IsConsumed || Item.IsReserved)
                || drop == null && throwing == null || !settings.CollisionAudio.Enabled || Time.time < nextImpact)
                return;
            if (InteractionValues.ClosingSpeed(collision) < settings.CollisionAudio.MinimumSpeed)
                return;
            nextImpact = Time.time + settings.CollisionAudio.Cooldown;
            StudioAudio.Play("sfx_ingredientcollision", transform, "Ingredient", settings.CollisionIngredient switch
            {
                CollisionSoundIngredient.Bread => "Bread",
                CollisionSoundIngredient.Crunchy => "Crunchy",
                CollisionSoundIngredient.Full => "Full",
                _ => string.Empty
            });
        }

        /// <summary>Keeps loose objects yielding during the short solver-driven pickup.</summary>
        /// <param name="collision">Continuing contact with the pickup body.</param>
        private void OnCollisionStay(Collision collision)
        {
            physical.Contact(collision);
            ScoopSupply?.Return(this, collision.collider);
        }


        /// <summary>Reinstates a dropped or thrown portion as it enters its original supply volume.</summary>
        /// <param name="other">Trigger on the dispenser the portion touched.</param>
        private void OnTriggerEnter(Collider other)
        {
            ScoopSupply?.Return(this, other, true);
        }

        /// <summary>Handles releases that already overlap their original supply volume.</summary>
        /// <param name="other">Trigger that still overlaps the released portion.</param>
        private void OnTriggerStay(Collider other)
        {
            ScoopSupply?.Return(this, other);
        }

        /// <summary>Caches the body, owned colliders and hover labels at activation.</summary>
        protected override void OnEnable()
        {
            if (InteractionRuntimeState.IsStaging)
                return;
            // Compound colliders belonging to another rigidbody must never inherit these overrides.
            body = GetComponent<Rigidbody>();
            CarryContainers = GetComponents<ObjectContainer>();
            drop = GetComponent<ObjectDrop>();
            throwing = GetComponent<ObjectThrow>();
            degradation = GetComponent<ObjectDegradation>();
            CacheGeometry();
            hovers = GetComponentsInChildren<ObjectHover>(true);
            base.OnEnable();
        }

        /// <summary>Reads current collider ownership at activation and pickup boundaries.</summary>
        private void CacheGeometry()
        {
            // Restore release-owned materials before caching the original references again.
            RestoreSurface(null);
            List<Collider> owned = new List<Collider>();
            foreach (Collider collider in GetComponentsInChildren<Collider>(true))
                if (collider.attachedRigidbody == body)
                    owned.Add(collider);
            colliders = owned.ToArray();
            surfaces = new PhysicsMaterial[colliders.Length];
            for (int index = 0; index < colliders.Length; index++)
                surfaces[index] = colliders[index].sharedMaterial;
        }

        /// <summary>Releases temporary physics and visibility ownership before pooling or teardown.</summary>
        protected override void OnDisable()
        {
            if (InteractionRuntimeState.IsStaging)
                return;
            LastThrowTime = double.NegativeInfinity;
            // Disabling a carried component must not leave a kinematic or collision-free object behind.
            Cancel();
            Dock?.Release();
            collisions.Restore(true);
            sourceCollisions.Restore(true);
            scoopCollisions.Restore(true);
            RestoreSurface(null);
            base.OnDisable();
        }

        /// <summary>Checks outstanding player separation only after an object has been released.</summary>
        private void FixedUpdate()
        {
            if (physical.Active)
                FollowPhysical();
            // Held presentation is aligned to the camera's render frame, not to physics interpolation.
            if (IsHeld)
                return;
            if (collisions.Pending)
                collisions.Restore(false);
            if (sourceCollisions.Pending)
                sourceCollisions.Restore(false);
            if (scoopCollisions.Pending)
                scoopCollisions.Restore(false);
        }

        /// <summary>Follows after the player camera has produced its final pose for this render frame.</summary>
        private void LateUpdate()
        {
            Dock?.Tick();
            // Idle objects never query world geometry or rebuild hierarchy caches.
            if (!IsHeld || Time.deltaTime <= 0f)
                return;
            if (body == null || carryFrame == null || !carryFrame.gameObject.activeInHierarchy)
            {
                Cancel();
                return;
            }
            collisions.Maintain();
            if (scoop != null && scoop.Active)
                scoopCollisions.Maintain();
            else if (scoopCollisions.Pending)
                scoopCollisions.Restore(false);
            if (!pickupCompleted)
                sourceCollisions.Maintain();
            else if (sourceCollisions.Pending)
                sourceCollisions.Restore(false);
            if (physical.Active)
                return;
            Follow();
        }

        #endregion

        #region Validation

        /// <summary>Requires one physical body and supported solid colliders before pickup.</summary>
        /// <param name="warning">Receives the first invalid setting or hierarchy issue.</param>
        /// <returns>True when a single body can safely own this object.</returns>
        protected override bool TryValidateSettings(out string warning)
        {
            // Validation is used at editor Apply and runtime binding, never in the carry loop.
            warning = "Grab settings are missing.";
            return settings != null && settings.TryValidate(out warning) && ValidateBody(gameObject, out warning);
        }

        /// <summary>Checks authored rigidbody ownership without adding or modifying components.</summary>
        /// <param name="target">Object receiving Grab.</param>
        /// <param name="warning">Receives a missing or unsupported physics setup.</param>
        /// <param name="allowMissing">Allows editor validation before Apply prepares a temporary-ejection body.</param>
        /// <returns>True for a non-static object with one rigidbody and at least one solid collider.</returns>
        public static bool ValidateBody(GameObject target, out string warning, bool allowMissing = false)
        {
            // Separate physical children require separate grab roots instead of being silently detached.
            warning = string.Empty;
            Rigidbody rigidbody = target.GetComponent<Rigidbody>();
            if (target.isStatic || rigidbody == null && !allowMissing || HasNestedBody(target, rigidbody)
                || target.transform.parent != null && target.transform.parent.GetComponentInParent<Rigidbody>() != null)
                warning = "Grab needs a non-static root with one Rigidbody and no nested grabbed bodies.";
            else
            {
                bool solid = false;
                foreach (Collider collider in target.GetComponentsInChildren<Collider>(true))
                {
                    if (!collider.enabled || collider.isTrigger || !InteractionHierarchy.ActiveWithin(collider.transform, target.transform))
                        continue;
                    if (collider is not (BoxCollider or SphereCollider or CapsuleCollider or MeshCollider { convex: true, sharedMesh: not null }))
                    {
                        warning = "Grab supports Box, Sphere, Capsule and convex Mesh Colliders.";
                        break;
                    }
                    solid |= collider.GetComponentInParent<Rigidbody>(true) == rigidbody;
                }
                if (warning.Length == 0 && !solid)
                    warning = "Add at least one enabled solid 3D collider before using Grab.";
            }
            return warning.Length == 0;
        }

        /// <summary>Rejects competing bodies while allowing suspended ingredient bodies owned by this assembly.</summary>
        /// <param name="target">Proposed grab root.</param>
        /// <param name="owner">Root body that will own every active solid shape.</param>
        /// <returns>True when another active physical owner is nested under the grab root.</returns>
        internal static bool HasNestedBody(GameObject target, Rigidbody owner)
        {
            // Assembly and inventory retain original bodies while suspending their physical participation.
            foreach (Rigidbody candidate in target.GetComponentsInChildren<Rigidbody>(true))
            {
                if (candidate == owner)
                    continue;
                bool suspended = candidate.isKinematic && !candidate.detectCollisions;
                bool assembly = candidate.TryGetComponent(out ObjectAssemblyPart part)
                    && part.Product != null && part.Product.transform.IsChildOf(target.transform)
                    && candidate.transform.IsChildOf(part.Product.transform);
                ObjectContainer container = candidate.transform.parent.GetComponentInParent<ObjectContainer>(true);
                bool stored = container != null && container.transform.IsChildOf(target.transform) && container.OwnsStoredBody(candidate);
                SliceCarryGroup group = candidate.transform.parent.GetComponentInParent<SliceCarryGroup>(true);
                bool sliced = group != null && group.gameObject == target && group.Owns(candidate);
                if (!suspended || !assembly && !stored && !sliced)
                    return true;
            }
            return false;
        }

        #endregion

        #region Carrying

        /// <summary>Checks this body's normal carry shapes without moving it or applying a contact rotation.</summary>
        /// <param name="start">Slot pose at the rack's retracted origin.</param>
        /// <param name="forward">Normalized direction of extension.</param>
        /// <param name="distance">Maximum travel shared by the remaining slots.</param>
        /// <returns>Allowed travel, or a negative value when the starting pose overlaps.</returns>
        internal float RackTravel(Pose start, Vector3 forward, float distance)
        {
            return settings.WorldCollisions ? motion.RackTravel(start, forward, distance, settings.CollisionPadding) : distance;
        }

        /// <summary>Claims this body after the shared observer has chosen a single eligible target.</summary>
        /// <param name="observer">Player and camera controlling the carry pose.</param>
        /// <param name="source">Optional dispenser whose collisions are excluded during pickup.</param>
        /// <param name="duration">Dispenser transition duration; ordinary pickup uses the Grab settings.</param>
        /// <returns>True when this object acquired the previously empty carry slot.</returns>
        internal bool Begin(HoverObserver observer, Transform source = null, float duration = 0f)
        {
            // Capture current body policy so release never assumes the prefab's original defaults.
            if (!Available(InteractionChannels.Grab) || IsHeld || observer == null || observer.HeldObject is ObjectGrab occupied && !occupied.CanRack(gameObject) || observer.Player == null || observer.View == null)
                return false;
            if (!ValidateBody(gameObject, out string warning))
            {
                Debug.LogWarning(warning, this);
                return false;
            }
            if (source != null && !InteractionValues.Positive(duration))
                return false;
            ContactMagnetRun.Release(Item);
            BlackHoleRun.ReleaseForGrab(body);
            Dock?.Release();
            ScoopDisplay pickupSupply = Item.IsFloatingSupply ? ScoopSupply : null;
            pickupSupply?.Withdraw(Item);
            // Restore visual magnet overrides before capturing the body's carry policy and scaled geometry.
            if (TryGetComponent(out ObjectAssemblyProduct product))
                product.ReleaseTable();
            sourceCollisions.Restore(true);
            pickupSource = source;
            pickupDuration = source != null ? duration : settings.Instant ? 0f : settings.TransitionDuration;
            CacheGeometry();
            original = new CarryBodyState(body);
            carryFrame = settings.Space == CarrySpace.Camera ? observer.View.transform : observer.Player;
            carryPlayer = observer.Player;
            startPosition = body.position;
            startRotation = body.rotation;
            started = Time.time;
            firstFollow = true;
            pickupCompleted = false;
            collisions.Ignore(colliders, observer.Player);
            if (pickupSource != null)
                sourceCollisions.Ignore(colliders, pickupSource);
            else
                pickupSupply?.IgnorePickup(sourceCollisions, colliders);
            motion.Bind(body, colliders, observer.Player);
            if (!body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
            body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            body.isKinematic = true;
            body.detectCollisions = settings.WorldCollisions;
            body.useGravity = false;
            body.constraints = RigidbodyConstraints.None;
            body.interpolation = RigidbodyInterpolation.None;
            if (settings.PhysicalPickup && pickupDuration > 0f)
                physical.Begin(body, settings);
            IsHeld = true;
            LastThrowTime = double.NegativeInfinity;
            Item.LastPlayerReleaseTime = double.NegativeInfinity;
            PickupRevision++;
            grabbedOnce = true;
            if (settings.PickupSound)
                StudioAudio.Play("sfx_pickup", transform);
            SetHoverSuppression(!settings.ShowHover);
            EquipWeapon(observer);
            Signal(InteractionMoment.Started);
            if (pickupDuration <= 0f && (weapon == null || !weapon.UsesRackClearance))
                Follow();
            return true;
        }

        /// <summary>Checks the active rack before accepting another pickup.</summary>
        /// <param name="candidate">Object that would claim a secondary slot.</param>
        /// <returns>True for a compatible, available weapon while this grab owns the arm.</returns>
        internal bool CanRack(GameObject candidate) => carryTools != null && candidate != null
            && candidate.TryGetComponent(out ObjectTemporaryWeapon next) && next.isActiveAndEnabled
            && next.Available(InteractionChannels.Continuous, next.Settings.Tool) && carryTools.CanAddAdditionalWeapon(next.Settings.Tool);

        /// <summary>Equips the carried weapon through the same player resolved by Grab.</summary>
        /// <param name="observer">Observer that provided the player for this pickup.</param>
        private void EquipWeapon(HoverObserver observer)
        {
            // Empty or unavailable bindings retain the ordinary Grab offset.
            if (!TryGetComponent(out weapon))
                return;
            PlayerTools tools = observer.Player.GetComponentInChildren<PlayerTools>();
            if (weapon.Equip(this, tools))
                carryTools = tools;
        }

        /// <summary>Stops firing and frees the independent arm before the body is released.</summary>
        private void ReleaseWeapon()
        {
            weapon?.Release();
            weapon = null;
            carryTools = null;
        }

        /// <summary>Hands one temporary movement to the existing carry pose writer.</summary>
        /// <param name="operation">Prepared scoop owning the current source reservation.</param>
        /// <param name="source">Dispenser and its supply temporarily excluded from carry collisions.</param>
        internal void BeginScoop(ScoopRun operation, ObjectDispenser source)
        {
            scoop = operation;
            scoopCollisions.Restore(true);
            scoopCollisions.Ignore(colliders, source.transform);
            source.IgnoreScoopSupply(scoopCollisions, colliders);
        }

        /// <summary>Hands movement back to normal grab following and releases temporary collision exclusions.</summary>
        internal void EndScoop()
        {
            scoop = null;
            scoopCollisions.Restore(false);
        }

        /// <summary>Refreshes pickup geometry after assembly or mesh replacement, including while the object rests on a table.</summary>
        internal void RefreshCarryGeometry()
        {
            drop = GetComponent<ObjectDrop>();
            throwing = GetComponent<ObjectThrow>();
            degradation = GetComponent<ObjectDegradation>();
            CarryContainers = GetComponents<ObjectContainer>();
            hovers = GetComponentsInChildren<ObjectHover>(true);
            // Contact effects invoke this only after committing geometry, never during ordinary following.
            CacheGeometry();
            if (!IsHeld || carryPlayer == null)
                return;
            collisions.Ignore(colliders, carryPlayer);
            if (!pickupCompleted && pickupSource != null)
                sourceCollisions.Ignore(colliders, pickupSource);
            motion.Bind(body, colliders, carryPlayer, false);
            body.detectCollisions = settings.WorldCollisions;
            SetHoverSuppression(!settings.ShowHover);
        }

        /// <summary>Applies pickup easing and constrained motion on the same frame as the camera.</summary>
        private void Follow()
        {
            // Queries constrain the kinematic pose before committing it; release restores dynamic simulation.
            float progress = pickupDuration <= 0f ? 1f : Mathf.SmoothStep(0f, 1f, (Time.time - started) / pickupDuration);
            carryTools?.PresentAdditionalWeapon(transform, Time.deltaTime);
            Pose carry = CarryPose;
            Pose pose = new Pose(Vector3.Lerp(startPosition, carry.position, progress), Quaternion.Slerp(startRotation, carry.rotation, progress));
            ScoopRun movement = scoop;
            if (movement != null)
                pose = movement.Target(carry, out Pose requested) ? requested : new Pose(body.position, body.rotation);
            bool usesRackPose = progress >= 1f && movement == null && weapon != null && weapon.UsesRackClearance;
            if (settings.WorldCollisions && !usesRackPose)
                pose = motion.Resolve(pose, settings, Time.deltaTime, firstFollow && pickupDuration <= 0f,
                    followAnchor: progress >= 1f && carryTools != null && weapon != null && weapon.IsEquipped);
            body.position = pose.position;
            body.rotation = pose.rotation;
            // Rigidbody setters update the physics pose first; commit the visible Transform in this same render frame.
            transform.SetPositionAndRotation(pose.position, pose.rotation);
            movement?.Reached(pose);
            firstFollow = false;
            if (!pickupCompleted && progress >= 1f)
            {
                pickupCompleted = true;
                sourceCollisions.Restore(false);
                pickupSource = null;
                Signal(InteractionMoment.Completed);
            }
            if (settings.WorldCollisions && !usesRackPose && degradation != null && motion.ImpactImpulse > 0f)
                degradation.RegisterCollision(motion.ImpactImpulse, motion.ImpactCollider, motion.ImpactImpulse / body.mass);
        }

        /// <summary>Finishes only after the solver reaches the carry anchor, cancelling an obstructed pickup on deadline.</summary>
        private void FollowPhysical()
        {
            if (!IsHeld || body == null || carryFrame == null || !carryFrame.gameObject.activeInHierarchy)
            {
                Cancel();
                return;
            }
            collisions.Maintain();
            sourceCollisions.Maintain();
            float elapsed = Time.time - started;
            Pose target = CarryPose;
            // Do not complete based on the animation clock while a wall still blocks the actual body.
            if (elapsed >= pickupDuration && (body.position - target.position).sqrMagnitude <= 0.0004f
                && Quaternion.Angle(body.rotation, target.rotation) <= 2f)
            {
                physical.Stop();
                original.Restore(body, false);
                body.collisionDetectionMode = CollisionDetectionMode.Discrete;
                body.isKinematic = true;
                body.useGravity = false;
                body.detectCollisions = settings.WorldCollisions;
                body.constraints = RigidbodyConstraints.None;
                body.interpolation = RigidbodyInterpolation.None;
                motion.Bind(body, colliders, carryPlayer);
                Follow();
                return;
            }
            if (elapsed >= pickupDuration + settings.PickupTimeMargin)
            {
                Cancel();
                return;
            }
            float progress = Mathf.SmoothStep(0f, 1f, (elapsed + Time.fixedDeltaTime) / pickupDuration);
            physical.Move(new Pose(Vector3.Lerp(startPosition, target.position, progress),
                Quaternion.Slerp(startRotation, target.rotation, progress)), Time.fixedDeltaTime);
        }

        /// <summary>Restores authored carry overrides when context or component ownership disappears.</summary>
        internal void Cancel()
        {
            // Cancellation preserves the pre-grab kinematic policy rather than inventing a release profile.
            if (!IsHeld)
                return;
            scoop?.Cancel();
            IsHeld = false;
            ReleaseWeapon();
            physical.Stop();
            // Early release inside the dispenser restores contact only after safe separation.
            sourceCollisions.Restore(false);
            pickupSource = null;
            carryFrame = null;
            carryPlayer = null;
            if (body != null)
                original.Restore(body, false);
            SetHoverSuppression(false);
            if (TryGetComponent(out SliceCarryGroup group))
                group.ReleaseMembers(null);
        }

        /// <summary>Releases in place, discarding carry velocity before optional launch velocity is added.</summary>
        /// <param name="profile">Validated Drop or Throw body settings.</param>
        /// <param name="surface">Cached contact material, or null to restore authored materials.</param>
        internal void Release(ReleaseSettings profile, PhysicsMaterial surface)
        {
            // Drop starts from rest; Throw adds its deliberate launch after this common transition.
            if (!IsHeld || body == null)
                return;
            scoop?.Cancel();
            RequiresAssemblyPlacement = false;
            RequiresAssemblyRelease = false;
            ReleaseRevision++;
            Item.LastPlayerReleaseTime = Time.timeAsDouble;
            LastThrowTime = double.NegativeInfinity;
            IsHeld = false;
            ReleaseWeapon();
            physical.Stop();
            // Early release inside the dispenser restores contact only after safe separation.
            sourceCollisions.Restore(false);
            pickupSource = null;
            carryFrame = null;
            carryPlayer = null;
            original.Restore(body, true);
            profile.Apply(body);
            for (int index = 0; index < colliders.Length; index++)
                if (colliders[index] != null && !colliders[index].isTrigger)
                    colliders[index].sharedMaterial = surface != null ? surface : surfaces[index];
            SetHoverSuppression(false);
            body.WakeUp();
        }

        /// <summary>Records a player launch after the shared release has finished.</summary>
        internal void RecordThrow()
        {
            // A new pickup or ordinary release invalidates this throw immediately.
            LastThrowTime = Time.timeAsDouble;
        }

        /// <summary>Restores material references before a runtime surface is destroyed.</summary>
        /// <param name="surface">Owned material to remove, or null to restore all captured materials.</param>
        internal void RestoreSurface(PhysicsMaterial surface)
        {
            // Teardown may reach a component that never completed activation.
            if (colliders == null)
                return;
            for (int index = 0; index < colliders.Length; index++)
                if (colliders[index] != null && (surface == null || colliders[index].sharedMaterial == surface))
                    colliders[index].sharedMaterial = surfaces[index];
        }

        /// <summary>Changes only carry-owned visibility, preserving each hover component's enabled state.</summary>
        /// <param name="suppressed">Whether held labels must remain hidden.</param>
        private void SetHoverSuppression(bool suppressed)
        {
            // Each label reevaluates immediately when carry suppression ends.
            if (hovers == null)
                return;
            foreach (ObjectHover hover in hovers)
                if (hover != null)
                    hover.SetCarrySuppressed(suppressed);
        }

        #endregion

        #endregion
    }
}
