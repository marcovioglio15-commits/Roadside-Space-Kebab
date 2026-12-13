using System.Collections.Generic;
using CatOnASkateboard.PlayerStudio;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Runs a timed Black Hole pull, launches arrivals and restores collision rules at the end.</summary>
    internal sealed class BlackHoleRun
    {
        #region State

        /// <summary>Orders bodies by their saved distance for this update.</summary>
        private sealed class DistanceComparer : IComparer<BlackHoleBody>
        {
            #region Methods

            /// <summary>Sorts nearer bodies first and breaks ties by Unity ID.</summary>
            /// <param name="first">First participant.</param>
            /// <param name="second">Second participant.</param>
            /// <returns>Ascending remaining distance, then body identity.</returns>
            public int Compare(BlackHoleBody first, BlackHoleBody second)
            {
                int distance = first.Distance.CompareTo(second.Distance);
                return distance != 0 ? distance : first.Identity.CompareTo(second.Identity);
            }

            #endregion
        }

        private static readonly Dictionary<Rigidbody, BlackHoleRun> ownership = new Dictionary<Rigidbody, BlackHoleRun>();
        private readonly List<BlackHoleBody> bodies = new List<BlackHoleBody>();
        private readonly BlackHoleAir air = new BlackHoleAir();
        private readonly BlackHoleTraffic traffic = new BlackHoleTraffic();
        private readonly BlackHoleCandidates candidates = new BlackHoleCandidates();
        private readonly DistanceComparer priority = new DistanceComparer();
        private readonly Dictionary<Rigidbody, BlackHoleBody> participants = new Dictionary<Rigidbody, BlackHoleBody>();
        private readonly List<ObjectInteraction> interactions = new List<ObjectInteraction>();
        private bool scanned;
        private ObjectEject owner;
        private Collider destination;
        private PhysicsMaterial surface;
        private float remaining;
        private float nextQuery;
        /// <summary>Whether the timed attraction interval is still open.</summary>
        internal bool Active { get; private set; }
        /// <summary>Whether attraction or restoring collisions still needs physics updates.</summary>
        internal bool Pending => Active || bodies.Count > 0 || traffic.Pending;
        /// <summary>Fraction of the timed pull that has elapsed.</summary>
        internal float Progress => owner != null && owner.Settings.BlackHole.Duration > 0f
            ? Mathf.Clamp01(1f - remaining / owner.Settings.BlackHole.Duration) : 1f;

        #endregion
        #region Methods
        #region Lifecycle

        /// <summary>Starts the pull and feedback, allowing bodies to enter while the timer runs.</summary>
        /// <param name="source">Validated black hole interaction.</param>
        internal void Begin(ObjectEject source)
        {
            Cancel();
            owner = source;
            destination = source.Settings.BlackHole.Resolve(source.transform);
            remaining = source.Settings.BlackHole.Duration;
            nextQuery = 0f;
            scanned = false;
            Active = true;
            // Share one temporary low-friction material across the bodies in this pull.
            if (source.Settings.BlackHole.Obstacles.Enabled)
                surface = new PhysicsMaterial("Black Hole Sliding Surface")
                {
                    hideFlags = HideFlags.HideAndDontSave,
                    dynamicFriction = source.Settings.BlackHole.Obstacles.Friction,
                    staticFriction = source.Settings.BlackHole.Obstacles.Friction,
                    frictionCombine = PhysicsMaterialCombine.Minimum,
                    bounciness = 0f,
                    bounceCombine = PhysicsMaterialCombine.Minimum
                };
            Vector3 point = source.Settings.BlackHole.Destination(destination);
            PlayerCameraRumble.Begin(source, point, source.Settings.BlackHole.Rumble, remaining);
            air.Begin(source.transform, source.Settings.BlackHole);
        }

        /// <summary>Stops the pull and restores all bodies, collision pairs and feedback.</summary>
        internal void Cancel()
        {
            // Return unlaunched bodies to their original physics and clear any remaining collector pairs.
            foreach (BlackHoleBody body in bodies)
            {
                if (!body.Launched)
                    body.Release(false);
                body.RestoreCollisions(true);
                ownership.Remove(body.Body);
            }
            bodies.Clear();
            traffic.Restore();
            participants.Clear();
            candidates.Clear();
            interactions.Clear();
            if (surface != null)
                UnityEngine.Object.Destroy(surface);
            surface = null;
            air.Stop();
            if (owner != null)
                PlayerCameraRumble.Cancel(owner);
            owner = null;
            destination = null;
            Active = false;
        }

        /// <summary>Clears the shared attraction owner lookup at Play Mode entry.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            // Source components restore their bodies at the following scene initialization boundary.
            ownership.Clear();
        }

        /// <summary>Checks whether a Black Hole is already steering this body.</summary>
        /// <param name="body">Physical root being driven by a generator.</param>
        /// <returns>True while a black hole owns this body's velocity.</returns>
        internal static bool Contains(Rigidbody body)
        {
            return body != null && ownership.ContainsKey(body);
        }

        /// <summary>Restores a pulled body's physics before Grab takes over.</summary>
        /// <param name="body">Body selected for an explicit player pickup.</param>
        internal static void ReleaseForGrab(Rigidbody body)
        {
            // Keep the body in the run's participant history so this pull cannot take it again.
            if (body == null || !ownership.TryGetValue(body, out BlackHoleRun run))
                return;
            for (int index = run.bodies.Count - 1; index >= 0; index--)
                if (run.bodies[index].Body == body && !run.bodies[index].Launched)
                {
                    run.bodies[index].Release(false);
                    run.bodies.RemoveAt(index);
                    break;
                }
            ownership.Remove(body);
        }

        #endregion
        #region Simulation

        /// <summary>Updates admission, attraction and collision restoration for one physics step.</summary>
        /// <param name="deltaTime">Duration of the physics step in game time.</param>
        /// <returns>True when the pull reaches the end of its timer this step.</returns>
        internal bool Tick(float deltaTime)
        {
            if (owner == null || Active && (destination == null || !destination.enabled || !destination.gameObject.activeInHierarchy))
            {
                Cancel();
                return false;
            }
            BlackHoleSettings settings = owner.Settings.BlackHole;
            bool completed = Active && remaining <= deltaTime;
            if (Active)
            {
                remaining -= deltaTime;
                nextQuery -= deltaTime;
                // Finish the current candidate queue before scanning again.
                if (!completed && participants.Count < settings.Performance.MaximumParticipants)
                {
                    if (!candidates.Pending && nextQuery <= 0f && (!scanned || !settings.Area.Enabled || settings.Area.TrackEntries))
                    {
                        candidates.Scan(owner, settings.Destination(destination), this);
                        nextQuery = settings.Area.Enabled ? settings.Area.QueryInterval : settings.QueryInterval;
                        scanned = true;
                    }
                    Admit();
                }
            }
            Vector3 point = Active ? owner.Settings.BlackHole.Destination(destination) : Vector3.zero;
            Vector3 axis = Active ? destination.transform.TransformDirection(owner.Settings.BlackHole.SpiralAxis).normalized : Vector3.up;
            int searches = settings.Performance.RouteSearchesPerStep;
            if (Active)
                Prioritize(point, settings.GuideEntrance
                    ? point + destination.transform.TransformVector(settings.EntranceOffset) : point, settings.GuideEntrance);
            // Give nearer bodies first use of the shared searches.
            for (int index = 0; index < bodies.Count; index++)
            {
                BlackHoleBody entry = bodies[index];
                if (entry.Launched)
                {
                    if (entry.RestoreCollisions(false))
                        bodies.RemoveAt(index--);
                    continue;
                }
                // Release bodies that leave the pull or get claimed by another interaction.
                if (entry.Body == null || !entry.Body.gameObject.activeInHierarchy || entry.Body.isKinematic
                    || entry.Item != null && (entry.Item.IsReserved || entry.Item.IsCarried || entry.Item.IsConsumed) || completed
                    || settings.Area.Enabled && settings.Area.RestoreOutside && !settings.Area.Contains(owner.transform, entry.Body.worldCenterOfMass))
                {
                    entry.Release(false);
                    ownership.Remove(entry.Body);
                    bodies.RemoveAt(index--);
                    continue;
                }
                if (!entry.Advance(point, axis, owner.Settings.BlackHole, deltaTime, ref searches))
                    continue;
                ownership.Remove(entry.Body);
                entry.Launch();
            }
            if (Active)
                air.Tick(point, owner.Settings.BlackHole.AirSpeed);
            if (completed)
            {
                Active = false;
                air.Stop();
            }
            traffic.Tick(deltaTime, Active);
            return completed;
        }

        /// <summary>Takes as many queued bodies as the candidate and admission budgets allow.</summary>
        private void Admit()
        {
            BlackHolePerformanceSettings budget = owner.Settings.BlackHole.Performance;
            int admitted = 0;
            // Launched bodies still count toward the cap for this pull.
            for (int checkedCount = 0; candidates.Pending && checkedCount < budget.CandidatesPerStep
                && admitted < budget.AdmissionsPerStep && participants.Count < budget.MaximumParticipants; checkedCount++)
                if (Include(candidates.Take()))
                    admitted++;
            if (participants.Count >= budget.MaximumParticipants)
                candidates.Clear();
        }

        /// <summary>Sorts bodies by the distance left to the collector.</summary>
        /// <param name="point">Collector position for this step.</param>
        /// <param name="approach">Entrance position, or the collector without guidance.</param>
        /// <param name="guided">Whether participants first approach the duct mouth.</param>
        private void Prioritize(Vector3 point, Vector3 approach, bool guided)
        {
            // Sort entries awaiting cleanup after bodies still moving.
            foreach (BlackHoleBody body in bodies)
            {
                body.Distance = float.PositiveInfinity;
                if (body.Attracting && body.Body != null && body.Body.gameObject.activeInHierarchy && !body.Body.isKinematic)
                    body.Refresh(point, approach, guided);
            }
            bodies.Sort(priority);
        }

        /// <summary>Checks whether the overlap scan should queue this body.</summary>
        /// <param name="body">Potential physical root.</param>
        /// <returns>True when detailed admission checks may still accept this root.</returns>
        internal bool CanConsider(Rigidbody body)
        {
            return body != null && !ownership.ContainsKey(body) && !participants.ContainsKey(body)
                && !body.gameObject.isStatic && body.gameObject.activeInHierarchy;
        }

        /// <summary>Checks whether route sweeps may ignore this stream participant.</summary>
        /// <param name="body">Potential obstacle body.</param>
        /// <returns>True for an active or launched participant of this same stream.</returns>
        internal bool IsStreamBody(Rigidbody body)
        {
            return owner.Settings.BlackHole.IgnoreParticipantCollisions && body != null
                && participants.TryGetValue(body, out BlackHoleBody entry) && entry.InStream;
        }

        /// <summary>Checks the body and takes control if it fits the pull's filters and ownership rules.</summary>
        /// <param name="body">Rigidbody discovered in the attraction area.</param>
        /// <returns>True when this step acquired the body.</returns>
        private bool Include(Rigidbody body)
        {
            BlackHoleSettings settings = owner.Settings.BlackHole;
            if (!CanConsider(body) || body.transform.IsChildOf(owner.transform) || owner.transform.IsChildOf(body.transform)
                || !settings.ReleaseKinematic && body.isKinematic || !settings.Area.Contains(owner.transform, body.worldCenterOfMass)
                || !settings.Filter.Matches(body, owner.transform, interactions))
                return false;
            ObjectItem item = body.GetComponentInParent<ObjectItem>();
            if (item != null && (!item.isActiveAndEnabled || item.IsReserved || item.IsConsumed || item.IsBlocked(InteractionChannels.Eject)))
                return false;
            // Release pickup, magnet and supply state before the pull takes over the physics.
            if (body.TryGetComponent(out ObjectGrab grab))
            {
                if (grab.IsHeld && !settings.ReleaseKinematic)
                    return false;
                grab.Cancel();
                grab.Dock?.Release();
                grab.ScoopSupply?.Withdraw(grab.Item);
                grab.RequiresAssemblyPlacement = true;
            }
            if (body.TryGetComponent(out ObjectAssemblyProduct product))
                product.ReleaseForEjection();
            ownership.Add(body, this);
            BlackHoleBody entry = new BlackHoleBody(body, item, owner, destination, surface, this);
            participants[body] = entry;
            if (settings.IgnoreParticipantCollisions)
                traffic.Add(entry);
            bodies.Add(entry);
            return true;
        }

        #endregion
        #endregion
    }
}
