using System;
using CatOnASkateboard.PlayerStudio;
using CatOnASkateboard.StudioIdentity;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Simulates one pooled sample of a liquid column while retaining safe links to adjacent samples.</summary>
    [AddComponentMenu("")]
    internal sealed class LiquidDroplet : MonoBehaviour
    {
        #region State
        private PlayerAdditionalShot shot;
        private Transform emitter;
        private Transform carrier;
        private Collider[] ignored;
        private Collider[] ignoredPlayer;
        private SphereCollider shape;
        private SurfaceTrailSettings trail;
        private SprayColorBlend colorBlend;
        private LiquidDroplet previous;
        private uint previousGeneration;
        private LiquidDroplet next;
        private uint nextGeneration;
        private float born;
        private float breakup;
        private float launchSpeed;
        private Vector3 impactVelocity;
        private float stretch;
        private float spacing;
        private float lifetime;
        private bool leavesTrail;
        private int layers;
        private int depositLayers;
        private Transform receiverTransform;
        private Vector3 receiverPoint;
        private ObjectFlag[] ingredientFlags = Array.Empty<ObjectFlag>();
        private ObjectItem sourceItem;
        #endregion
        #region Properties
        /// <summary>Native body participating in collisions and gravity-generator leases.</summary>
        internal Rigidbody Body { get; private set; }
        /// <summary>Emitter whose identity and interaction filters apply to this liquid.</summary>
        internal ObjectSpraySauce Source { get; private set; }
        /// <summary>Pool generation preventing links to a recycled sample.</summary>
        internal uint Generation { get; private set; }
        /// <summary>Simulation time when this slot becomes reusable.</summary>
        internal float Expires { get; private set; }
        /// <summary>World-space liquid column radius.</summary>
        internal float Radius { get; private set; }
        /// <summary>Sample colour shared with the connected column.</summary>
        internal Color Tint { get; private set; }
        /// <summary>Wet specular response inherited from surface appearance.</summary>
        internal float Gloss { get; private set; }
        /// <summary>Whether this sample terminates at a contacted surface.</summary>
        internal bool Impacted { get; private set; }
        /// <summary>Gravity-generator participation captured at emission, including after the source despawns.</summary>
        internal bool AllowGravitySuspension { get; private set; }
        /// <summary>Interpolated physical point, or the retained exact contact position.</summary>
        internal Vector3 Position => Impacted && receiverTransform != null ? receiverTransform.TransformPoint(receiverPoint) : transform.position;
        /// <summary>Continuous fade applied only near the original airborne lifetime limit.</summary>
        internal float Opacity => Mathf.Clamp01((born + lifetime - Time.time) / Mathf.Min(0.25f, lifetime));
        /// <summary>Surviving preceding sample within the column's breakup and stretch limits.</summary>
        internal LiquidDroplet Previous => previous != null && previous.Generation == previousGeneration
            && previous.gameObject.activeSelf && CanConnect(previous) ? previous : null;
        /// <summary>Younger connected sample used to calculate the tangent at this point.</summary>
        internal LiquidDroplet Next => next != null && next.Generation == nextGeneration && next.gameObject.activeSelf
            && next.Previous == this ? next : null;
        /// <summary>Whether the newest sample may still connect to the moving outlet.</summary>
        internal bool JoinsOutlet => Source != null && Source.IsEmitting && Source.Latest == this
            && breakup > 0f && Time.time - born <= Mathf.Min(breakup, Mathf.Max(spacing, Time.fixedDeltaTime) * 2f)
            && Vector3.Dot(Position - Source.Outlet, Source.OutletDirection) >= -2f * Radius;
        /// <summary>Retains the landing direction so the final section can reach its physical endpoint.</summary>
        private Vector3 FlowVelocity => Impacted ? impactVelocity : Body.linearVelocity;
        #endregion
        #region Methods
        #region Pooling
        /// <summary>Creates native components once when the shared pool initializes.</summary>
        internal void Initialize()
        {
            gameObject.layer = 2;
            shape = gameObject.AddComponent<SphereCollider>();
            shape.radius = 1f;
            shape.isTrigger = true;
            Body = gameObject.AddComponent<Rigidbody>();
            Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            Body.interpolation = RigidbodyInterpolation.Interpolate;
        }

        /// <summary>Initializes a physical sample before joining active gravity pulses and linking its predecessor.</summary>
        /// <param name="source">Emitter providing collision filters and appearance.</param>
        /// <param name="position">World outlet position.</param>
        /// <param name="velocity">Initial world velocity.</param>
        /// <param name="colors">Render-space blend for the jet and its later deposit.</param>
        /// <param name="radius">Resolved world radius.</param>
        /// <param name="age">Substep delay integrated with a collision sweep.</param>
        /// <param name="aimed">Whether flight uses the solved cursor trajectory.</param>
        /// <param name="older">Preceding sample in this burst, or null after an interruption.</param>
        internal void Launch(ObjectSpraySauce source, Vector3 position, Vector3 velocity, in SprayColorBlend colors,
            float radius, float age, bool aimed, LiquidDroplet older)
        {
            Source = source;
            shot = source.CaptureWeaponShot(position);
            sourceItem = source.Item;
            ingredientFlags = source.IngredientFlags;
            SpraySauceSettings settings = source.Settings;
            Generation++;
            previous = older;
            previousGeneration = older != null ? older.Generation : 0;
            // A reverse link lets both neighbouring tubes use the same bend at their shared ring.
            if (older != null)
            {
                older.next = this;
                older.nextGeneration = Generation;
            }
            born = Time.time - age;
            lifetime = settings.Lifetime;
            breakup = settings.Cohesion > 0f ? settings.BreakupTime * settings.Cohesion : 0f;
            spacing = 1f / settings.Rate;
            launchSpeed = velocity.magnitude;
            impactVelocity = Vector3.zero;
            stretch = settings.StretchLimit;
            Radius = radius;

            // Use the precomputed mix for the mesh and keep the palette for impacts.
            colorBlend = colors;
            Color mixed = colors.Mixed;
            mixed.a *= settings.Trail.Opacity;
            Tint = mixed;
            Gloss = settings.Trail.Gloss * settings.Trail.Liquidity;
            Impacted = false;
            receiverTransform = null;
            AllowGravitySuspension = !aimed && settings.AllowGravitySuspension;
            trail = settings.Trail;
            leavesTrail = settings.LeaveTrail;
            layers = source.ImpactLayers;
            depositLayers = settings.DepositLayers.value;
            emitter = source.transform;
            carrier = source.Item.IsCarried ? HoverObserver.ActivePlayer : null;
            Expires = born + lifetime;

            // Restore physical ownership before reuse, including samples previously frozen at an impact.
            transform.SetPositionAndRotation(position, Quaternion.identity);
            transform.localScale = Vector3.one * radius;
            Body.isKinematic = false;
            Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            Body.position = position;
            Body.rotation = Quaternion.identity;
            Body.mass = settings.Mass;
            Body.linearDamping = aimed ? 0f : settings.Damping;
            Body.angularDamping = settings.Damping;
            Body.useGravity = !aimed || settings.WeaponFire.Arc;
            Body.excludeLayers = ~settings.Layers.value | 1 << 2;
            shape.enabled = true;
            gameObject.SetActive(true);

            // External deactivation can leave native pairs on this pooled collider.
            ClearCollisionExclusions();
            ignored = source.SourceColliders;
            ignoredPlayer = source.PlayerColliders;
            SetCollisionExclusions(true);
            Body.linearVelocity = velocity;
            Body.angularVelocity = Vector3.zero;
            ObjectGravityGenerator.IncludeSpawn(gameObject);
            Advance(age, true);
        }

        /// <summary>Returns the sample to the pool at expiry or during pool shutdown.</summary>
        /// <param name="clearCollisionExclusions">Clear native pairs while the pool is still running.</param>
        internal void Recycle(bool clearCollisionExclusions = true)
        {
            // Clear normal retirements before the collider leaves the simulation.
            if (!gameObject.activeSelf)
                return;
            if (clearCollisionExclusions)
                ClearCollisionExclusions();
            gameObject.SetActive(false);
        }

        /// <summary>Disconnects the sample when a deathbox, the pool or scene teardown disables it.</summary>
        private void OnDisable()
        {
            // Scene teardown can detach the collider before this callback. Reuse clears any retained pairs.
            if (Body != null)
                ObjectGravityGenerator.Forget(Body);
            if (shape != null && gameObject.activeInHierarchy)
                shape.enabled = false;

            // Drop emission and contact ownership regardless of how the sample stopped.
            Source = null;
            shot = default;
            sourceItem = null;
            ingredientFlags = Array.Empty<ObjectFlag>();
            previous = next = null;
            trail = null;
            receiverTransform = null;
            if (Body != null && !Body.isKinematic)
            {
                Body.linearVelocity = Vector3.zero;
                Body.angularVelocity = Vector3.zero;
            }
        }
        #endregion
        #region Motion
        /// <summary>Allows natural gravitational spacing while rejecting stretched, stale or unrelated fragments.</summary>
        /// <param name="older">Surviving preceding sample in this emission.</param>
        /// <returns>True while the column can remain connected.</returns>
        private bool CanConnect(LiquidDroplet older)
        {
            if (Impacted || breakup <= 0f || Time.time - born > breakup)
                return false;
            // A faster shot can pass an older one when aim moves from a close surface into open space.
            Vector3 current = FlowVelocity;
            Vector3 preceding = older.FlowVelocity;
            Vector3 gap = older.Position - Position;
            Vector3 forward = (current + preceding).normalized;
            if (Vector3.Dot(gap, forward) < -2f * Mathf.Max(Radius, older.Radius))
                return false;

            // The slower sample determines how much stretch the pair can support.
            float speed = Mathf.Min(Mathf.Max(launchSpeed, current.magnitude), Mathf.Max(older.launchSpeed, preceding.magnitude));
            float distance = Mathf.Max(Radius * 4f, speed * Mathf.Max(spacing, born - older.born) * stretch);
            return gap.sqrMagnitude <= distance * distance;
        }

        /// <summary>Absorbs a sample before the physics step crosses a surface, without solver bounce or depenetration impulses.</summary>
        private void FixedUpdate()
        {
            if (!Impacted)
                Advance(Time.fixedDeltaTime, false);
        }

        /// <summary>Sweeps the next motion segment; only substep emission advances a clear sample manually.</summary>
        /// <param name="duration">Elapsed part of this sample's emission step.</param>
        /// <param name="move">Whether to integrate a newly emitted substep rather than leave motion to physics.</param>
        private void Advance(float duration, bool move)
        {
            if (duration <= 0f)
                return;
            Vector3 gravity = Body.useGravity ? Physics.gravity : Vector3.zero;
            Vector3 displacement = Body.linearVelocity * duration + gravity * (duration * duration * 0.5f);
            float distance = displacement.magnitude;
            if (distance < 0.000001f)
                return;
            // Extend the front of the sample to touch the visible triangle at the liquid radius.
            Vector3 direction = displacement / distance;
            if (SpraySurfaceReceiver.Cast(new Ray(Body.position - direction * Radius, direction), distance + Radius * 2f,
                layers, emitter, carrier, out RaycastHit contact, out Renderer renderer))
            {
                Vector3 velocity = Body.linearVelocity;
                PlayerAdditionalShot captured = shot;
                Hit(contact, renderer, velocity);
                if (captured.IsValid)
                    Publish(captured, renderer, contact, direction, velocity);
            }
            else if (move)
            {
                Body.position += displacement;
                Body.linearVelocity += gravity * duration;
                transform.position = Body.position;
            }
        }

        /// <summary>Routes projectile effects to the gameplay shape represented by the struck renderer.</summary>
        /// <param name="captured">Original weapon and input.</param>
        /// <param name="renderer">Visible target.</param>
        /// <param name="contact">Triangle hit in world space.</param>
        /// <param name="direction">Incoming unit direction.</param>
        /// <param name="velocity">Velocity at contact.</param>
        private void Publish(PlayerAdditionalShot captured, Renderer renderer, RaycastHit contact, Vector3 direction, Vector3 velocity)
        {
            Collider solid = renderer.GetComponentInParent<Collider>();
            if (solid == null)
                return;
            if (!solid.enabled && solid.GetComponentInParent<ObjectAssemblyPart>() is ObjectAssemblyPart part)
                solid = part.Proxy(solid);
            if (solid == null || !solid.enabled)
                return;
            // Keep the gameplay collider identity and report the visible impact coordinates.
            float extent = solid.bounds.size.magnitude + Radius;
            if (solid.Raycast(new Ray(contact.point - direction * extent, direction), out RaycastHit physical, extent * 2f))
            {
                physical.point = contact.point;
                physical.normal = contact.normal;
                captured.Publish(physical, velocity);
            }
        }

        /// <summary>Releases the previous launch's native pairs and cached collider sets.</summary>
        private void ClearCollisionExclusions()
        {
            SetCollisionExclusions(false);
            ignored = ignoredPlayer = null;
        }

        /// <summary>Updates the source and player pairs from the droplet's loaded physics scene.</summary>
        /// <param name="ignore">Whether to apply exclusions for the current launch.</param>
        private void SetCollisionExclusions(bool ignore)
        {
            // Validate the droplet's scene once before passing either collider set to Unity.
            if (shape == null || ignored == null && ignoredPlayer == null)
                return;
            Scene scene = gameObject.scene;
            if (!scene.IsValid() || !scene.isLoaded)
                return;
            PhysicsScene physicsScene = scene.GetPhysicsScene();
            SetCollisionExclusions(ignored, physicsScene, ignore);
            SetCollisionExclusions(ignoredPlayer, physicsScene, ignore);
        }

        /// <summary>Updates native pairs whose colliders belong to the same physics scene.</summary>
        /// <param name="colliders">Cached source or player geometry.</param>
        /// <param name="physicsScene">Loaded 3D physics scene of the droplet.</param>
        /// <param name="ignore">Whether collisions should be excluded.</param>
        private void SetCollisionExclusions(Collider[] colliders, PhysicsScene physicsScene, bool ignore)
        {
            if (colliders == null)
                return;
            foreach (Collider collider in colliders)
            {
                // Unity retains existing pairs through deactivation. Clear those pairs even for inactive peers.
                if (collider == null || collider == shape || ignore && !collider.enabled)
                    continue;
                GameObject owner = collider.gameObject;
                Scene scene = owner.scene;
                if ((!ignore || owner.activeInHierarchy) && scene.IsValid() && scene.isLoaded && scene.GetPhysicsScene() == physicsScene)
                    Physics.IgnoreCollision(shape, collider, ignore);
            }
        }
        #endregion
        #region Contact
        /// <summary>Retains a short-lived surface endpoint so the column meets the deposit without a visible gap.</summary>
        /// <param name="contact">Exact triangle, position and normal reached by this droplet.</param>
        /// <param name="renderer">Active mesh receiving the contact.</param>
        /// <param name="velocity">Incoming liquid velocity.</param>
        private void Hit(in RaycastHit contact, Renderer renderer, Vector3 velocity)
        {
            if (Impacted)
                return;
            impactVelocity = velocity;
            Impacted = true;
            receiverTransform = renderer.transform;
            Vector3 endpoint = contact.point + contact.normal * Radius * 0.25f;
            receiverPoint = receiverTransform.InverseTransformPoint(endpoint);
            // Keep the sample's identity and palette through changes to the bottle or its removal.
            ObjectItem item = SprayExposure.ApplyFlags(renderer, sourceItem, ingredientFlags);
            if (Source != null)
                Source.Hit(contact, renderer, velocity, item, in colorBlend);
            else if (leavesTrail && trail != null && (depositLayers & 1 << renderer.gameObject.layer) != 0)
                SurfaceMarkPool.Deposit(contact.collider, contact.point, contact.normal, velocity, trail, null,
                    new SurfaceMarkTiming(trail), colorBlend, renderer, contact);
            ObjectGravityGenerator.Forget(Body);
            Body.linearVelocity = Vector3.zero;
            Body.angularVelocity = Vector3.zero;
            Body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            Body.isKinematic = true;
            shape.enabled = false;
            Body.position = endpoint;
            transform.position = endpoint;
            Expires = Mathf.Min(Expires, Time.time + spacing * 2.5f);
        }

        #endregion
        #endregion
    }
}
