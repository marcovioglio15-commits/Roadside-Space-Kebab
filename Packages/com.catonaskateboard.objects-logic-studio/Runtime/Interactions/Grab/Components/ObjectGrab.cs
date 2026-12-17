using CatOnASkateboard.AudioStudio;
using CatOnASkateboard.PlayerStudio;
using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Moves a Rigidbody into the player's carry pose and restores its physics on release.</summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(100)]
    [RequireComponent(typeof(Rigidbody))]
    [AddComponentMenu("Objects Logic Studio/Object Grab")]
    public sealed class ObjectGrab : ObjectSingleInteraction, IPlayerToolShotOwner
    {
        #region Serialized Fields

        [Header("Grab")]
        [Tooltip("Choose how the player targets, picks up and carries this object.")]
        [SerializeField]
        private GrabSettings settings = new GrabSettings();
        [Header("Debug")]
        [Tooltip("Show the aim point and grab range in the Scene view when selected.")]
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

        /// <summary>Pickup duration used by the start effect.</summary>
        internal override float VfxDuration => IsHeld ? pickupDuration : settings.Instant ? 0f : settings.TransitionDuration;
        /// <summary>Keeps the start effect playing until pickup ends or is cancelled.</summary>
        internal override bool VfxRunning => IsHeld && !pickupCompleted;

        /// <summary>Settings used for targeting and carrying.</summary>
        public GrabSettings Settings => settings;
        /// <summary>How many recipe units this object supplies.</summary>
        public int Units => settings.Units;
        /// <summary>Identifies the Grab card in the interaction stack.</summary>
        public override SingleInteractionKind Kind => SingleInteractionKind.Grab;
        /// <summary>True from the start of pickup until release or cancellation.</summary>
        public bool IsHeld { get; private set; }
        /// <summary>Lets weapon filters skip an object held by Grab.</summary>
        bool IPlayerToolShotOwner.IsCarried => IsHeld;
        /// <summary>Changes on Drop or Throw so magnets can detect a deliberate release.</summary>
        internal uint ReleaseRevision { get; private set; }
        /// <summary>Changes on pickup so a rejected contact can show its dialogue again.</summary>
        internal uint PickupRevision { get; private set; }
        /// <summary>Requires Drop, Throw or station placement before a suspended ingredient can auto-assemble.</summary>
        internal bool RequiresAssemblyPlacement { get; set; }
        /// <summary>Prevents dismantled ingredients from reassembling until a Drop or Throw.</summary>
        internal bool RequiresAssemblyRelease { get; set; }
        /// <summary>Owned rigidbody used by release actions.</summary>
        public Rigidbody Body => body;
        /// <summary>Whether selected-object debug geometry is enabled.</summary>
        public bool DrawGizmos => drawGizmos;
        /// <summary>Requested carry point before obstacle checks, used by the gizmo.</summary>
        public Vector3 CarryTarget => carryFrame != null ? CarryPose.position : transform.position;
        /// <summary>World point tested against grab distance and camera targeting.</summary>
        public Vector3 WorldTarget => transform.TransformPoint(settings.TargetOffset);
        /// <summary>Cached solid and trigger colliders owned by this body.</summary>
        internal Collider[] Colliders => colliders;
        /// <summary>Root of the player currently holding the object.</summary>
        internal Transform Carrier => carryPlayer;
        /// <summary>Temporary magnet slot while more than one recipe still matches.</summary>
        internal AssemblyIngredientDock Dock { get; set; }
        /// <summary>Containers on this object that can receive a held scoop.</summary>
        internal ObjectContainer[] CarryContainers { get; private set; }
        /// <summary>Dispenser display that can take back this floating portion.</summary>
        internal ScoopDisplay ScoopSupply { get; set; }
        /// <summary>Last release number recorded by the portion's supply magnet.</summary>
        internal uint ScoopReleaseRevision { get; set; }
        /// <summary>Time of the latest player throw, used to identify a recent launch.</summary>
        internal double LastThrowTime { get; private set; } = double.NegativeInfinity;
        /// <summary>True once the object is held and pickup no longer drives its pose.</summary>
        internal bool CanScoop => IsHeld && pickupCompleted && !physical.Active;
        /// <summary>Requested carry pose from the weapon arm or the saved camera or player offsets.</summary>
        internal Pose CarryPose => carryTools != null && carryTools.TryGetAdditionalWeaponPose(transform, out Pose pose)
            ? weapon != null && !weapon.UsesRackClearance ? weapon.PointOutlet(pose) : pose
            : new Pose(carryFrame.position + carryFrame.rotation * settings.Offset,
                carryFrame.rotation * Quaternion.Euler(settings.Rotation));

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Clears pickup and release history for a new Play session.</summary>
        internal void ResetSessionState()
        {
            // Reset the first-grab flag here so storing the object during play can keep it.
            RequiresAssemblyPlacement = false;
            RequiresAssemblyRelease = false;
            ReleaseRevision = 0;
            LastThrowTime = double.NegativeInfinity;
            PickupRevision = 0;
            grabbedOnce = false;
            nextImpact = 0f;
        }

        /// <summary>Lets a slice output play impact audio after release from its carrier.</summary>
        internal void RecordCarryTransfer()
        {
            grabbedOnce = true;
        }

        /// <summary>Handles pickup contact, supply return and impact sounds after release.</summary>
        /// <param name="collision">New physical contact with another collider.</param>
        private void OnCollisionEnter(Collision collision)
        {
            physical.Contact(collision);
            ScoopSupply?.Return(this, collision.collider, true);
            // Impact audio starts after the first grab. Check availability, speed and cooldown.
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

        /// <summary>Keeps pushing loose objects during physical pickup and checks for a supply return.</summary>
        /// <param name="collision">Contact that continued into this physics step.</param>
        private void OnCollisionStay(Collision collision)
        {
            physical.Contact(collision);
            ScoopSupply?.Return(this, collision.collider);
        }


        /// <summary>Asks the original dispenser to take back a portion entering its supply trigger.</summary>
        /// <param name="other">Trigger on the dispenser the portion touched.</param>
        private void OnTriggerEnter(Collider other)
        {
            ScoopSupply?.Return(this, other, true);
        }

        /// <summary>Checks returns when the portion was already inside its supply trigger on release.</summary>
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
            // Cache components used by carry, release, scoops and collision feedback.
            body = GetComponent<Rigidbody>();
            CarryContainers = GetComponents<ObjectContainer>();
            drop = GetComponent<ObjectDrop>();
            throwing = GetComponent<ObjectThrow>();
            degradation = GetComponent<ObjectDegradation>();
            CacheGeometry();
            hovers = GetComponentsInChildren<ObjectHover>(true);
            base.OnEnable();
        }

        /// <summary>Updates the owned collider and material lists when the body or its appearance changes.</summary>
        private void CacheGeometry()
        {
            // Remove the release material before recording the original material again.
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

        /// <summary>Ends carry and restores physics and materials before disable or reuse.</summary>
        protected override void OnDisable()
        {
            if (InteractionRuntimeState.IsStaging)
                return;
            LastThrowTime = double.NegativeInfinity;
            Cancel();
            Dock?.Release();
            collisions.Restore(true);
            sourceCollisions.Restore(true);
            scoopCollisions.Restore(true);
            RestoreSurface(null);
            base.OnDisable();
        }

        /// <summary>Moves an active physical pickup or restores ignored collider pairs after release.</summary>
        private void FixedUpdate()
        {
            if (physical.Active)
                FollowPhysical();
            // Keep the remaining ignores while held. LateUpdate handles normal carry.
            if (IsHeld)
                return;
            if (collisions.Pending)
                collisions.Restore(false);
            if (sourceCollisions.Pending)
                sourceCollisions.Restore(false);
            if (scoopCollisions.Pending)
                scoopCollisions.Restore(false);
        }

        /// <summary>Updates magnet placement and follows the camera after it has moved for the frame.</summary>
        private void LateUpdate()
        {
            Dock?.Tick();
            // Leave resting objects alone after the magnet update.
            if (!IsHeld || Time.deltaTime <= 0f)
                return;
            if (body == null || carryFrame == null || !carryFrame.gameObject.activeInHierarchy)
            {
                Cancel();
                return;
            }
            // Keep ignores while a source is in use, then restore them as the object moves clear.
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

        /// <summary>Checks the saved carry settings and colliders before Apply or input registration.</summary>
        /// <param name="warning">First invalid setting or missing component.</param>
        /// <returns>True if Grab can use this body.</returns>
        protected override bool TryValidateSettings(out string warning)
        {
            warning = "Grab settings are missing.";
            return settings != null && settings.TryValidate(out warning) && ValidateBody(gameObject, out warning);
        }

        /// <summary>Checks that one movable body owns supported solid colliders.</summary>
        /// <param name="target">Object that needs to be picked up or launched.</param>
        /// <param name="warning">First unsupported body or collider setup.</param>
        /// <param name="allowMissing">True if Eject Apply will add the Rigidbody later.</param>
        /// <returns>True if the root has suitable physics for the requested interaction.</returns>
        public static bool ValidateBody(GameObject target, out string warning, bool allowMissing = false)
        {
            // Reject other physical owners above or below the root.
            warning = string.Empty;
            Rigidbody rigidbody = target.GetComponent<Rigidbody>();
            if (target.isStatic || rigidbody == null && !allowMissing || HasNestedBody(target, rigidbody)
                || target.transform.parent != null && target.transform.parent.GetComponentInParent<Rigidbody>() != null)
                warning = "Grab needs a non-static root with one Rigidbody and no nested grabbed bodies.";
            else
            {
                // Require a solid shape that the carry checks support.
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

        /// <summary>Checks for child Rigidbody owners that conflict with Grab.</summary>
        /// <param name="target">Root of the pickup.</param>
        /// <param name="owner">Root Rigidbody allowed to move during carry.</param>
        /// <returns>True if a nested body is active or has no recognised owner while suspended.</returns>
        internal static bool HasNestedBody(GameObject target, Rigidbody owner)
        {
            // Assemblies, containers and held slices may keep their suspended child bodies.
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

        /// <summary>Checks how far this object can extend on the weapon wheel.</summary>
        /// <param name="start">Slot pose with the wheel pulled back.</param>
        /// <param name="forward">Unit direction of extension.</param>
        /// <param name="distance">Travel already allowed by the other slots.</param>
        /// <returns>Allowed metres of travel, or a negative value if the starting pose overlaps.</returns>
        internal float RackTravel(Pose start, Vector3 forward, float distance)
        {
            return settings.WorldCollisions ? motion.RackTravel(start, forward, distance, settings.CollisionPadding) : distance;
        }

        /// <summary>Starts pickup after the observer selects this object or a dispenser hands it over.</summary>
        /// <param name="observer">Observer that supplies the player and camera.</param>
        /// <param name="source">Dispenser to ignore during pickup, when there is one.</param>
        /// <param name="duration">Dispenser pickup time in seconds. Other pickups use the Grab settings.</param>
        /// <returns>True if pickup started and the player still holds the object.</returns>
        internal bool Begin(HoverObserver observer, Transform source = null, float duration = 0f)
        {
            // A second object can enter only if the active weapon wheel accepts it.
            if (!Available(InteractionChannels.Grab) || IsHeld || observer == null || observer.Player == null || observer.View == null)
                return false;
            ObjectGrab occupied = observer.HeldObject;
            if (occupied != null && !occupied.CanRack(this))
                return false;
            if (!ValidateBody(gameObject, out string warning))
            {
                Debug.LogWarning(warning, this);
                return false;
            }
            if (source != null && !InteractionValues.Positive(duration))
                return false;
            // Release anything moving or holding the object before capturing its carry state.
            ContactMagnetRun.Release(Item);
            BlackHoleRun.ReleaseForGrab(body);
            Dock?.Release();
            ScoopDisplay pickupSupply = Item.IsFloatingSupply ? ScoopSupply : null;
            pickupSupply?.Withdraw(Item);
            // Leaving the table restores the scale before we cache the collider shapes.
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
            ApplyCarryPhysics();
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
            // Start listeners can release the object while the weapon equips or Grab signals.
            if (!IsHeld)
                return false;
            if (occupied != null && carryTools == null)
            {
                Cancel();
                return false;
            }
            Signal(InteractionMoment.Started);
            if (IsHeld && pickupDuration <= 0f && (weapon == null || !weapon.UsesRackClearance))
                Follow();
            return IsHeld;
        }

        /// <summary>Asks the active weapon wheel whether it can carry a second object.</summary>
        /// <param name="candidate">Active pickup that wants another weapon slot.</param>
        /// <returns>True if its weapon is available and the player can add it.</returns>
        internal bool CanRack(ObjectGrab candidate) => carryTools != null && candidate.TryGetComponent(out ObjectTemporaryWeapon next)
            && HasWeaponSlot(next) && next.Available(InteractionChannels.Continuous, next.Settings.Tool);

        /// <summary>Checks the active wheel against a weapon from live, prefab or stored supply.</summary>
        /// <param name="candidate">Weapon whose tool defines its wheel.</param>
        /// <returns>True when the same wheel has space for this tool.</returns>
        internal bool HasWeaponSlot(ObjectTemporaryWeapon candidate) => carryTools != null && candidate != null
            && candidate.Settings?.Tool != null && carryTools.CanAddAdditionalWeapon(candidate.Settings.Tool);

        /// <summary>Connects a Temporary Weapon card to the current player's Tools component.</summary>
        /// <param name="observer">Observer that supplied the player for this pickup.</param>
        private void EquipWeapon(HoverObserver observer)
        {
            // Keep the normal carry pose if there is no usable weapon slot.
            if (!TryGetComponent(out weapon))
                return;
            PlayerTools tools = observer.Player.GetComponentInChildren<PlayerTools>();
            if (weapon.Equip(this, tools))
                carryTools = tools;
        }

        /// <summary>Stops fire and closes the weapon slot before restoring the body.</summary>
        private void ReleaseWeapon()
        {
            weapon?.Release();
            weapon = null;
            carryTools = null;
        }

        /// <summary>Follows a scoop path while ignoring the dispenser and its supply colliders.</summary>
        /// <param name="operation">Scoop that holds the dispenser reservation.</param>
        /// <param name="source">Dispenser that supplies the portion.</param>
        internal void BeginScoop(ScoopRun operation, ObjectDispenser source)
        {
            scoop = operation;
            scoopCollisions.Restore(true);
            scoopCollisions.Ignore(colliders, source.transform);
            source.IgnoreScoopSupply(scoopCollisions, colliders);
        }

        /// <summary>Returns to the carry pose and restores scoop collisions as shapes separate.</summary>
        internal void EndScoop()
        {
            scoop = null;
            scoopCollisions.Restore(false);
        }

        /// <summary>Refreshes held or resting objects after assembly or a collider change.</summary>
        internal void RefreshCarryGeometry()
        {
            drop = GetComponent<ObjectDrop>();
            throwing = GetComponent<ObjectThrow>();
            degradation = GetComponent<ObjectDegradation>();
            CarryContainers = GetComponents<ObjectContainer>();
            hovers = GetComponentsInChildren<ObjectHover>(true);
            // Rebuild after the new geometry is in place so carry checks the current colliders.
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

        /// <summary>Moves the held object to its pickup, scoop or carry pose for the current camera frame.</summary>
        private void Follow()
        {
            // Resolve the moving carry target first so pickup and scooping agree on where to end.
            float progress = pickupDuration <= 0f ? 1f : Mathf.SmoothStep(0f, 1f, (Time.time - started) / pickupDuration);
            carryTools?.PresentAdditionalWeapon(transform, Time.deltaTime);
            Pose carry = CarryPose;
            Pose pose = new Pose(Vector3.Lerp(startPosition, carry.position, progress), Quaternion.Slerp(startRotation, carry.rotation, progress));
            ScoopRun movement = scoop;
            if (movement != null)
                pose = movement.Target(carry, out Pose requested) ? requested : new Pose(body.position, body.rotation);
            bool usesRackPose = progress >= 1f && movement == null && weapon != null && weapon.UsesRackClearance;
            // The weapon wheel already checked its own clearance.
            if (settings.WorldCollisions && !usesRackPose)
                pose = motion.Resolve(pose, settings, Time.deltaTime, firstFollow && pickupDuration <= 0f,
                    followAnchor: progress >= 1f && carryTools != null && weapon != null && weapon.IsEquipped);
            body.position = pose.position;
            body.rotation = pose.rotation;
            // Match the visible transform to the physics pose before this frame is drawn.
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
            if (IsHeld && settings.WorldCollisions && !usesRackPose && degradation != null && motion.ImpactImpulse > 0f)
                degradation.RegisterCollision(motion.ImpactImpulse, motion.ImpactCollider, motion.ImpactImpulse / body.mass);
        }

        /// <summary>Moves toward the carry pose with physics and cancels if the object cannot reach it in time.</summary>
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
            // Check the real body pose. A wall can keep it short of the target after time runs out.
            if (elapsed >= pickupDuration && (body.position - target.position).sqrMagnitude <= 0.0004f
                && Quaternion.Angle(body.rotation, target.rotation) <= 2f)
            {
                physical.Stop();
                original.Restore(body, false);
                ApplyCarryPhysics();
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

        /// <summary>Sets the body up for direct carry after taking control or finishing physical pickup.</summary>
        private void ApplyCarryPhysics()
        {
            // Select a collision mode valid for kinematic bodies before changing the motion type.
            body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            body.isKinematic = true;
            body.detectCollisions = settings.WorldCollisions;
            body.useGravity = false;
            body.constraints = RigidbodyConstraints.None;
            body.interpolation = RigidbodyInterpolation.None;
        }

        /// <summary>Ends an interrupted carry and restores the original body settings.</summary>
        internal void Cancel()
        {
            if (!IsHeld)
                return;
            scoop?.Cancel();
            IsHeld = false;
            ReleaseWeapon();
            physical.Stop();
            // Keep any dispenser ignores until the object moves clear.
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

        /// <summary>Releases at the current pose and applies the Drop or Throw physics settings.</summary>
        /// <param name="profile">Body settings for this release action.</param>
        /// <param name="surface">Contact material to apply, or null to restore the saved materials.</param>
        internal void Release(ReleaseSettings profile, PhysicsMaterial surface)
        {
            if (!IsHeld || body == null)
                return;
            // Record the deliberate release so magnets and assembly can accept the item again.
            scoop?.Cancel();
            RequiresAssemblyPlacement = false;
            RequiresAssemblyRelease = false;
            ReleaseRevision++;
            Item.LastPlayerReleaseTime = Time.timeAsDouble;
            LastThrowTime = double.NegativeInfinity;
            IsHeld = false;
            ReleaseWeapon();
            physical.Stop();
            // Keep any dispenser ignores until the object moves clear.
            sourceCollisions.Restore(false);
            pickupSource = null;
            carryFrame = null;
            carryPlayer = null;
            original.Restore(body, true);
            profile.Apply(body);
            // Use the release material on solid colliders only.
            for (int index = 0; index < colliders.Length; index++)
                if (colliders[index] != null && !colliders[index].isTrigger)
                    colliders[index].sharedMaterial = surface != null ? surface : surfaces[index];
            SetHoverSuppression(false);
            body.WakeUp();
        }

        /// <summary>Marks this release as a player throw for Knockback checks.</summary>
        internal void RecordThrow()
        {
            LastThrowTime = Time.timeAsDouble;
        }

        /// <summary>Restores saved materials before a release material or the object goes away.</summary>
        /// <param name="surface">Release material to match, or null to restore all saved materials.</param>
        internal void RestoreSurface(PhysicsMaterial surface)
        {
            // The collider cache may not exist during teardown.
            if (colliders == null)
                return;
            for (int index = 0; index < colliders.Length; index++)
                if (colliders[index] != null && (surface == null || colliders[index].sharedMaterial == surface))
                    colliders[index].sharedMaterial = surfaces[index];
        }

        /// <summary>Hides hover labels for carry and lets them resume their own rules on release.</summary>
        /// <param name="suppressed">True to hide labels while held.</param>
        private void SetHoverSuppression(bool suppressed)
        {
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
