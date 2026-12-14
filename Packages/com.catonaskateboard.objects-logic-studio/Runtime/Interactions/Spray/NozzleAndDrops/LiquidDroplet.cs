using System;
using CatOnASkateboard.PlayerStudio;
using CatOnASkateboard.StudioIdentity;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Moves one drop, checks its hits, and links it to the jet.</summary>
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
        private Vector3 launchPoint;
        private float rangeSquared;
        private bool leavesTrail;
        private int layers;
        private int depositLayers;
        private Transform receiverTransform;
        private Vector3 receiverPoint;
        private ObjectFlag[] ingredientFlags = Array.Empty<ObjectFlag>();
        private ObjectItem sourceItem;
        private SprayEmission emission;
        #endregion
        #region Properties
        /// <summary>Rigidbody used for flight and gravity fields.</summary>
        internal Rigidbody Body { get; private set; }
        /// <summary>Bottle that fired this drop.</summary>
        internal ObjectSpraySauce Source { get; private set; }
        /// <summary>Launch number used to tell a reused slot from the previous drop.</summary>
        internal uint Generation { get; private set; }
        /// <summary>Game time when the drop returns to the pool.</summary>
        internal float Expires { get; private set; }
        /// <summary>World-space liquid column radius.</summary>
        internal float Radius { get; private set; }
        /// <summary>Color of the drop and its part of the jet.</summary>
        internal Color Tint { get; private set; }
        /// <summary>Strength of the highlight on the jet.</summary>
        internal float Gloss { get; private set; }
        /// <summary>Whether the drop has stopped on a surface.</summary>
        internal bool Impacted { get; private set; }
        /// <summary>Whether a gravity field can catch this drop.</summary>
        internal bool AllowGravitySuspension { get; private set; }
        /// <summary>Draw position in flight or at the point attached to a hit surface.</summary>
        internal Vector3 Position => Impacted && receiverTransform != null ? receiverTransform.TransformPoint(receiverPoint) : transform.position;
        /// <summary>Fades the drop as it reaches the end of its flight lifetime.</summary>
        internal float Opacity => Mathf.Clamp01((born + lifetime - Time.time) / Mathf.Min(0.25f, lifetime));
        /// <summary>Older drop still connected to this part of the jet.</summary>
        internal LiquidDroplet Previous => previous != null && previous.Generation == previousGeneration
            && previous.gameObject.activeSelf && CanConnect(previous) ? previous : null;
        /// <summary>Newer drop used to draw the next bend.</summary>
        internal LiquidDroplet Next => next != null && next.Generation == nextGeneration && next.gameObject.activeSelf
            && next.Previous == this ? next : null;
        /// <summary>Whether the newest sample may still connect to the moving outlet.</summary>
        internal bool JoinsOutlet => Source != null && Source.IsEmitting && Source.Latest == this
            && breakup > 0f && Time.time - born <= Mathf.Min(breakup, Mathf.Max(spacing, Time.fixedDeltaTime) * 2f)
            && Vector3.Dot(Position - Source.Outlet, Source.OutletDirection) >= -2f * Radius;
        /// <summary>Keeps the impact velocity to bend the last part of the jet toward the mark.</summary>
        private Vector3 FlowVelocity => Impacted ? impactVelocity : Body.linearVelocity;
        #endregion
        #region Methods
        #region Pooling
        /// <summary>Adds the sphere and Rigidbody that every use of this pool slot will share.</summary>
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

        /// <summary>Sets up a drop and connects it to the previous drop in the burst.</summary>
        /// <param name="source">Bottle that fired the drop.</param>
        /// <param name="position">Nozzle position in world space.</param>
        /// <param name="velocity">Launch velocity in world space.</param>
        /// <param name="colors">Colors for the jet and its mark.</param>
        /// <param name="radius">Drop radius in metres.</param>
        /// <param name="age">Seconds of flight to simulate before the next physics step.</param>
        /// <param name="aimed">Whether the launch aims at the cursor point.</param>
        /// <param name="older">Previous drop in the jet, if any.</param>
        internal void Launch(ObjectSpraySauce source, Vector3 position, Vector3 velocity, in SprayColorBlend colors,
            float radius, float age, bool aimed, LiquidDroplet older)
        {
            Source = source;
            shot = source.CaptureWeaponShot(position);
            sourceItem = source.Item;
            ingredientFlags = source.IngredientFlags;
            emission = source.Emission;
            SpraySauceSettings settings = source.Settings;
            Generation++;
            previous = older;
            previousGeneration = older != null ? older.Generation : 0;
            // Link both ways so neighboring sections follow the same bend.
            if (older != null)
            {
                older.next = this;
                older.nextGeneration = Generation;
            }
            born = Time.time - age;
            lifetime = settings.Lifetime;
            launchPoint = position;
            rangeSquared = settings.MaximumRange * settings.MaximumRange;
            breakup = settings.Cohesion > 0f ? settings.BreakupTime * settings.Cohesion : 0f;
            spacing = 1f / settings.Rate;
            launchSpeed = velocity.magnitude;
            impactVelocity = Vector3.zero;
            stretch = settings.StretchLimit;
            Radius = radius;

            // Draw the drop with the bottle's mixed color. Keep the two source colors for the mark.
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

            // The old drop may have stopped on a surface and left its Rigidbody kinematic.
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

            // Remove collision exclusions left by the previous launch.
            ClearCollisionExclusions();
            ignored = source.SourceColliders;
            ignoredPlayer = source.PlayerColliders;
            SetCollisionExclusions(true);
            Body.linearVelocity = velocity;
            Body.angularVelocity = Vector3.zero;
            ObjectGravityGenerator.IncludeSpawn(gameObject);
            Advance(age, true);
        }

        /// <summary>Returns the drop to the pool.</summary>
        /// <param name="clearCollisionExclusions">Restore collision pairs before deactivation. Skip during shutdown.</param>
        internal void Recycle(bool clearCollisionExclusions = true)
        {
            if (!gameObject.activeSelf)
                return;
            if (clearCollisionExclusions)
                ClearCollisionExclusions();
            gameObject.SetActive(false);
        }

        /// <summary>Releases the drop from the jet and any gravity field when disabled.</summary>
        private void OnDisable()
        {
            if (Body != null)
                ObjectGravityGenerator.Forget(Body);
            if (shape != null && gameObject.activeInHierarchy)
                shape.enabled = false;

            // Clear references before this slot is used by another bottle.
            Source = null;
            shot = default;
            sourceItem = null;
            emission = null;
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
        /// <summary>Checks if two neighboring drops should still draw as one jet.</summary>
        /// <param name="older">Previous drop in the jet.</param>
        /// <returns>True while the column can remain connected.</returns>
        private bool CanConnect(LiquidDroplet older)
        {
            if (Impacted || breakup <= 0f || Time.time - born > breakup)
                return false;
            // Break the jet if a faster drop has passed its older neighbor.
            Vector3 current = FlowVelocity;
            Vector3 preceding = older.FlowVelocity;
            Vector3 gap = older.Position - Position;
            Vector3 forward = (current + preceding).normalized;
            if (Vector3.Dot(gap, forward) < -2f * Mathf.Max(Radius, older.Radius))
                return false;

            // The slower drop sets the allowed gap.
            float speed = Mathf.Min(Mathf.Max(launchSpeed, current.magnitude), Mathf.Max(older.launchSpeed, preceding.magnitude));
            float distance = Mathf.Max(Radius * 4f, speed * Mathf.Max(spacing, born - older.born) * stretch);
            return gap.sqrMagnitude <= distance * distance;
        }

        /// <summary>Stops the drop if it will cross a surface in the next physics step.</summary>
        private void FixedUpdate()
        {
            if (!Impacted)
                Advance(Time.fixedDeltaTime, false);
        }

        /// <summary>Checks the next part of the flight for a hit or the range limit.</summary>
        /// <param name="duration">Seconds to check ahead.</param>
        /// <param name="move">Move the drop for the partial step at launch.</param>
        private void Advance(float duration, bool move)
        {
            if (duration <= 0f)
                return;
            Vector3 position = Body.position;
            if ((position - launchPoint).sqrMagnitude >= rangeSquared)
            {
                Recycle();
                return;
            }
            Vector3 gravity = Body.useGravity ? Physics.gravity : Vector3.zero;
            Vector3 displacement = Body.linearVelocity * duration + gravity * (duration * duration * 0.5f);
            float distance = displacement.magnitude;
            if (distance < 0.000001f)
                return;
            // Extend the ray by one radius at each end of the move.
            Vector3 direction = displacement / distance;
            Ray ray = new Ray(position - direction * Radius, direction);
            float reach = distance + Radius * 2f;
            if (SprayFlightRange.Clip(launchPoint, rangeSquared, ref ray, ref reach)
                && SpraySurfaceReceiver.Cast(ray, reach, layers, emitter, carrier, out SpraySurfaceHit contact))
            {
                Vector3 velocity = Body.linearVelocity;
                PlayerAdditionalShot captured = shot;
                Hit(contact, velocity);
                if (captured.IsValid)
                    Publish(captured, contact, direction, velocity);
            }
            else if ((position + displacement - launchPoint).sqrMagnitude >= rangeSquared)
                Recycle();
            else if (move)
            {
                Body.position += displacement;
                Body.linearVelocity += gravity * duration;
                transform.position = Body.position;
            }
        }

        /// <summary>Reports a weapon hit if the triangle has a matching gameplay collider.</summary>
        /// <param name="captured">Original weapon and input.</param>
        /// <param name="contact">Triangle hit in world space.</param>
        /// <param name="direction">Incoming unit direction.</param>
        /// <param name="velocity">Velocity at contact.</param>
        private void Publish(PlayerAdditionalShot captured, in SpraySurfaceHit contact, Vector3 direction, Vector3 velocity)
        {
            Collider solid = contact.Surface.Renderer.GetComponentInParent<Collider>();
            if (solid == null)
                return;
            if (!solid.enabled && solid.GetComponentInParent<ObjectAssemblyPart>() is ObjectAssemblyPart part)
                solid = part.Proxy(solid);
            if (solid == null || !solid.enabled)
                return;
            // Use the gameplay collider as the target and the drawn surface for the hit position.
            float extent = solid.bounds.size.magnitude + Radius;
            if (solid.Raycast(new Ray(contact.Point - direction * extent, direction), out RaycastHit physical, extent * 2f))
            {
                physical.point = contact.Point;
                physical.normal = contact.Normal;
                captured.Publish(physical, velocity);
            }
        }

        /// <summary>Restores collisions with the bottle and player from the previous launch.</summary>
        private void ClearCollisionExclusions()
        {
            SetCollisionExclusions(false);
            ignored = ignoredPlayer = null;
        }

        /// <summary>Updates collision pairs if the drop is in a loaded scene.</summary>
        /// <param name="ignore">Ignore the pairs or restore them.</param>
        private void SetCollisionExclusions(bool ignore)
        {
            if (shape == null || ignored == null && ignoredPlayer == null)
                return;
            Scene scene = gameObject.scene;
            if (!scene.IsValid() || !scene.isLoaded)
                return;
            PhysicsScene physicsScene = scene.GetPhysicsScene();
            SetCollisionExclusions(ignored, physicsScene, ignore);
            SetCollisionExclusions(ignoredPlayer, physicsScene, ignore);
        }

        /// <summary>Updates pairs for colliders in the drop's physics scene.</summary>
        /// <param name="colliders">Bottle or player colliders.</param>
        /// <param name="physicsScene">Physics scene that contains the drop.</param>
        /// <param name="ignore">Whether collisions should be excluded.</param>
        private void SetCollisionExclusions(Collider[] colliders, PhysicsScene physicsScene, bool ignore)
        {
            if (colliders == null)
                return;
            foreach (Collider collider in colliders)
            {
                // Clear old exclusions even if the other collider is now inactive.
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
        /// <summary>Keeps the hit position briefly so the jet touches the mark before it breaks up.</summary>
        /// <param name="contact">Exact triangle, position and normal reached by this droplet.</param>
        /// <param name="velocity">Incoming liquid velocity.</param>
        private void Hit(in SpraySurfaceHit contact, Vector3 velocity)
        {
            if (Impacted)
                return;
            impactVelocity = velocity;
            Impacted = true;
            Renderer renderer = contact.Surface.Renderer;
            receiverTransform = renderer.transform;
            Vector3 endpoint = contact.Point + contact.Normal * Radius * 0.25f;
            receiverPoint = receiverTransform.InverseTransformPoint(endpoint);
            // Use the flags and colors saved at launch. The bottle may be gone.
            ObjectItem item = SprayExposure.ApplyFlags(renderer, sourceItem, ingredientFlags, emission);
            if (Source != null)
                Source.Hit(contact, velocity, item, in colorBlend);
            else if (leavesTrail && trail != null && (depositLayers & 1 << renderer.gameObject.layer) != 0)
                SurfaceMarkPool.DepositSpray(contact, velocity, trail, new SurfaceMarkTiming(trail), colorBlend);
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
