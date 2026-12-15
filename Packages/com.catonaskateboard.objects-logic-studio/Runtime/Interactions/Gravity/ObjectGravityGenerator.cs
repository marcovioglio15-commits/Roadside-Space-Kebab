using System.Collections.Generic;
using CatOnASkateboard.PlayerStudio;
using CatOnASkateboard.StudioIdentity;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Runs gravity pulses or continuous floating for eligible bodies and players.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Objects Logic Studio/Gravity Generator")]
    public sealed class ObjectGravityGenerator : ObjectRequestedInteraction, IPlayerSuspensionSource
    {
        #region Fields

        [Header("Gravity Generator")]
        [Tooltip("Field mode, affected bodies, motion, and when gravity returns.")]
        [SerializeField]
        private GravitySettings settings = new GravitySettings();

        /// <summary>Keeps one body's sampled force and motion state while this field affects it.</summary>
        private sealed class AffectedBody
        {
            #region Fields

            internal readonly Rigidbody Body;
            internal readonly Vector3 Force;
            internal readonly float Duration;
            internal readonly ObjectItem Item;
            internal bool Started;
            internal float ForceUntil;
            internal GravityFloatMotion Motion;
            internal bool Floating;

            #endregion
            #region Methods

            /// <summary>Saves the force a body will use when it is free to move.</summary>
            /// <param name="body">Selected active body.</param>
            /// <param name="force">Sampled world-space impulse or acceleration.</param>
            /// <param name="duration">Duration of acceleration, or zero for one impulse.</param>
            /// <param name="item">Object item, if present, used to check carry and reservation state.</param>
            internal AffectedBody(Rigidbody body, Vector3 force, float duration, ObjectItem item)
            {
                Body = body;
                Force = force;
                Duration = duration;
                Item = item;
            }

            #endregion
        }

        private readonly List<AffectedBody> affected = new List<AffectedBody>();
        private readonly List<PlayerCharacterControllerMotor> players = new List<PlayerCharacterControllerMotor>();
        private static readonly HashSet<ObjectGravityGenerator> active = new HashSet<ObjectGravityGenerator>();
        private float nextPulse;
        private float elapsed;
        private bool ready;
        private readonly List<ObjectInteraction> filterBuffer = new List<ObjectInteraction>();
        private readonly GravityAreaQuery areaQuery = new GravityAreaQuery();
        private float nextAreaQuery;

        #endregion
        #region Properties

        /// <summary>Applied gravity and motion settings for this generator.</summary>
        public GravitySettings Settings => settings;
        /// <summary>Whether this generator is running a pulse or continuous field.</summary>
        public bool IsSuspending { get; private set; }
        /// <summary>Whether the player can end a pulse with input.</summary>
        public override bool UsesInput => settings.UsesRestoreInput;
        /// <summary>Aim and reach settings for ending a pulse by input.</summary>
        public override TransferTargetSettings Target => settings.Target;
        /// <summary>Interaction type used to match presets and filters.</summary>
        public override ExtendedInteractionKind Kind => ExtendedInteractionKind.GravityGenerator;

        #endregion
        #region Methods
        #region Lifecycle

        /// <summary>Clears active generators and their identity listener on Play entry.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetActive()
        {
            ObjectIdentity.Changed -= IdentityChanged;
            active.Clear();
        }

        /// <summary>Checks the settings when enabled and prepares the generator to start.</summary>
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
            base.OnEnable();
            Schedule();
        }

        /// <summary>Releases affected bodies and players when this generator turns off.</summary>
        protected override void OnDisable()
        {
            if (InteractionRuntimeState.IsStaging)
                return;
            Restore(false);
            ready = false;
            base.OnDisable();
        }

        /// <summary>Restarts enabled scene generators when Play begins.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Rebuild()
        {
            foreach (ObjectGravityGenerator generator in FindObjectsByType<ObjectGravityGenerator>())
                if (generator.isActiveAndEnabled)
                {
                    generator.OnDisable();
                    generator.OnEnable();
                }
        }

        /// <summary>Starts a continuous field or waits for the next pulse to become due.</summary>
        private void Update()
        {
            if (ready && !IsSuspending && Time.timeScale > 0f && (settings.Continuous || Time.time >= nextPulse)
                && Available(InteractionChannels.Passive))
                Begin();
        }

        /// <summary>Updates affected bodies, checks for entries and exits, and ends timed pulses.</summary>
        private void FixedUpdate()
        {
            if (!IsSuspending || Time.timeScale <= 0f)
                return;
            bool continuous = settings.Continuous;
            if (continuous && !Available(InteractionChannels.Passive))
            {
                Restore(false);
                return;
            }
            bool scan = settings.Area.Enabled && (continuous || settings.Area.TrackEntries) && elapsed >= nextAreaQuery;
            // Look for new overlaps only at the area's scan interval.
            if (scan)
            {
                areaQuery.Scan(this);
                nextAreaQuery = elapsed + settings.Area.QueryInterval;
            }
            // Remove bodies that left, were disabled, or no longer match the continuous field.
            for (int index = affected.Count - 1; index >= 0; index--)
            {
                AffectedBody entry = affected[index];
                if (entry.Body == null || !entry.Body.gameObject.activeInHierarchy
                    || entry.Item != null && (!entry.Item.isActiveAndEnabled || entry.Item.IsConsumed)
                    || (continuous || settings.Area.RestoreOutside) && !settings.Area.Contains(transform, entry.Body.worldCenterOfMass)
                    || continuous && scan && !settings.Filter.Matches(entry.Body, transform, filterBuffer))
                {
                    GravitySuspension.Release(entry.Body, this);
                    affected.RemoveAt(index);
                    continue;
                }
                if (continuous)
                {
                    Float(entry);
                    continue;
                }
                Activate(entry);
                if (entry.Started && !entry.Body.isKinematic && !BlackHoleRun.Contains(entry.Body) && elapsed < entry.ForceUntil
                    && (entry.Item == null || !entry.Item.IsReserved && !entry.Item.IsCarried))
                {
                    // Apply only the part of this physics step before the force or pulse ends.
                    float remaining = settings.Restore == GravityRestoreMode.Interaction ? entry.ForceUntil - elapsed
                        : Mathf.Min(entry.ForceUntil - elapsed, settings.Duration - elapsed);
                    float fraction = Mathf.Min(Time.fixedDeltaTime, remaining) / Time.fixedDeltaTime;
                    entry.Body.AddForce(entry.Force * fraction, ForceMode.Acceleration);
                }
            }
            for (int index = players.Count - 1; index >= 0; index--)
                if (players[index] == null || !players[index].isActiveAndEnabled
                    || (continuous || settings.Area.RestoreOutside) && !settings.Area.Contains(transform, players[index].transform.position))
                {
                    if (players[index] != null)
                        players[index].RestoreGravity(this);
                    players.RemoveAt(index);
                }
            elapsed += Time.fixedDeltaTime;
            // A timer still restores gravity if the generator is locked after the pulse starts.
            if (!continuous && settings.Restore != GravityRestoreMode.Interaction && elapsed >= settings.Duration)
                Restore(true);
        }

        #endregion
        #region Pulses

        /// <summary>Chooses the next pulse time after enable or restoration.</summary>
        private void Schedule()
        {
            nextPulse = Time.time + (settings.RandomInterval ? Random.Range(settings.IntervalRange.x, settings.IntervalRange.y) : settings.Interval);
        }

        /// <summary>Starts the field and registers the bodies and players it can affect.</summary>
        private void Begin()
        {
            elapsed = 0f;
            nextAreaQuery = settings.Area.QueryInterval;
            IsSuspending = true;
            if (active.Count == 0)
                ObjectIdentity.Changed += IdentityChanged;
            active.Add(this);
            PlayerSuspendedBodyPush.Register(this, settings.Player);
            // Continuous mode starts inside its area. Pulses check the available scene bodies once.
            if (settings.Continuous)
                areaQuery.Scan(this);
            else if (settings.AffectObjects)
                foreach (Rigidbody body in FindObjectsByType<Rigidbody>())
                    Include(body);
            // Give each eligible player motor its own force and restore time.
            if (settings.AffectPlayer && !settings.Continuous)
                foreach (PlayerCharacterControllerMotor player in FindObjectsByType<PlayerCharacterControllerMotor>())
                    IncludePlayer(player);
            Signal(InteractionMoment.Started);
        }

        /// <summary>Checks whether the player can join and applies the remaining effect.</summary>
        /// <param name="player">Motor discovered at pulse start or by a local area overlap.</param>
        internal void IncludePlayer(PlayerCharacterControllerMotor player)
        {
            if (!settings.AffectPlayer || player == null || !player.isActiveAndEnabled || players.Contains(player)
                || !settings.Area.Contains(transform, player.transform.position)
                || settings.FilterPlayer && !settings.Filter.Matches(player, transform))
                return;
            Vector3 force = settings.SampleForce(transform, out float duration);
            // A player joining late shares the original timer instead of starting a new one.
            if (!settings.Continuous && settings.Restore != GravityRestoreMode.Interaction)
                duration = Mathf.Min(duration, settings.Duration - elapsed);
            if (player.SuspendGravity(this, settings.Player, force, duration))
                players.Add(player);
        }

        /// <summary>Offers bodies from a spawned or reactivated object to active fields.</summary>
        /// <param name="root">Newly spawned or restored hierarchy.</param>
        internal static void IncludeSpawn(GameObject root)
        {
            if (!Application.isPlaying || active.Count == 0 || !root.activeInHierarchy)
                return;
            foreach (Rigidbody body in root.GetComponentsInChildren<Rigidbody>())
                foreach (ObjectGravityGenerator generator in active)
                    generator.Include(body);
        }

        /// <summary>Offers an object and its liquid source again after its flags change.</summary>
        /// <param name="identity">Object whose permanent or temporary flags just changed.</param>
        private static void IdentityChanged(ObjectIdentity identity)
        {
            IncludeSpawn(identity.gameObject);
            LiquidPool.IncludeSource(identity.transform);
        }

        /// <summary>Removes a pooled body from active fields before it is reused.</summary>
        /// <param name="body">Body leaving its current physical lifetime.</param>
        internal static void Forget(Rigidbody body)
        {
            foreach (ObjectGravityGenerator generator in active)
                for (int index = generator.affected.Count - 1; index >= 0; index--)
                    if (generator.affected[index].Body == body)
                    {
                        GravitySuspension.Release(body, generator);
                        generator.affected.RemoveAt(index);
                    }
        }

        /// <summary>Checks one body, saves its sampled force, and suspends gravity.</summary>
        /// <param name="body">Dynamic body selected at a pulse or spawn boundary.</param>
        internal void Include(Rigidbody body)
        {
            if (!settings.AffectObjects || !body.gameObject.activeInHierarchy
                || GravitySuspension.Contains(body, this) || !settings.Area.Contains(transform, body.worldCenterOfMass)
                || !settings.Filter.Matches(body, transform, filterBuffer))
                return;
            // Leave docked ingredients and table products in their assembly. A carried or reserved item can wait.
            body.TryGetComponent(out ObjectItem item);
            if (item != null && (!item.isActiveAndEnabled || item.IsConsumed || item.IsFloatingSupply)
                || body.TryGetComponent(out ObjectAssemblyProduct product) && product.Table != null
                || body.TryGetComponent(out ObjectGrab grab) && grab.Dock != null
                || body.isKinematic && (item == null || !item.IsReserved && !item.IsCarried))
                return;
            Vector3 force = settings.SampleForce(transform, out float duration);
            GravitySuspension.Acquire(body, this);
            AffectedBody entry = new AffectedBody(body, force, duration, item);
            affected.Add(entry);
            if (!settings.Continuous)
                Activate(entry);
        }

        /// <summary>Starts the saved pulse force when the body is free to move.</summary>
        /// <param name="entry">Body and force saved when it joined the pulse.</param>
        private void Activate(AffectedBody entry)
        {
            // Wait while another interaction carries, reserves, or drives the body.
            if (entry.Item != null && (entry.Item.IsReserved || entry.Item.IsCarried))
                return;
            if (entry.Started || entry.Body.isKinematic || BlackHoleRun.Contains(entry.Body))
                return;
            entry.Started = true;
            entry.ForceUntil = elapsed + entry.Duration;
            if (entry.Duration <= 0f && settings.Push)
                entry.Body.AddForce(entry.Force, ForceMode.Impulse);
        }

        /// <summary>Steers a floating body when this generator has control of its path.</summary>
        /// <param name="entry">Body and path state saved by this generator.</param>
        private void Float(AffectedBody entry)
        {
            // Give up steering while another interaction controls the body.
            if (entry.Body.isKinematic || BlackHoleRun.Contains(entry.Body)
                || entry.Item != null && (entry.Item.IsReserved || entry.Item.IsCarried || entry.Item.IsFloatingSupply))
            {
                if (entry.Floating)
                    GravitySuspension.YieldMotion(entry.Body, this);
                entry.Floating = false;
                return;
            }
            if (!entry.Floating)
            {
                // Start a new path from the current pose when the body becomes free again.
                if (!GravitySuspension.OwnMotion(entry.Body, this))
                    return;
                entry.Motion = new GravityFloatMotion(entry.Body, transform, settings.Float);
                entry.Floating = true;
            }
            entry.Motion.Tick(entry.Body, transform, settings.Float);
        }

        /// <summary>Lets player push assistance check whether this field suspends the hit body.</summary>
        /// <param name="body">Rigidbody hit by the player controller.</param>
        /// <returns>True when this generator currently suspends the body.</returns>
        public bool IsBodySuspended(Rigidbody body)
        {
            return GravitySuspension.Contains(body, this);
        }

        /// <summary>Releases the field's participants and prepares the next pulse.</summary>
        /// <param name="completed">Whether a timer or player request completed the pulse.</param>
        private void Restore(bool completed)
        {
            if (!IsSuspending)
                return;
            // Release this field's share so overlapping fields can keep affecting the same body.
            PlayerSuspendedBodyPush.Release(this);
            foreach (AffectedBody entry in affected)
                GravitySuspension.Release(entry.Body, this);
            affected.Clear();
            foreach (PlayerCharacterControllerMotor player in players)
                if (player != null)
                    player.RestoreGravity(this);
            players.Clear();
            IsSuspending = false;
            active.Remove(this);
            if (active.Count == 0)
                ObjectIdentity.Changed -= IdentityChanged;
            Schedule();
            if (completed)
                Signal(InteractionMoment.Completed);
        }

        /// <summary>Checks whether input can end the current pulse.</summary>
        /// <returns>True when a player request may restore this generator's bodies.</returns>
        internal override bool CanRequest()
        {
            return ready && UsesInput && IsSuspending && Available(InteractionChannels.Passive);
        }

        /// <summary>Restores gravity after the observer validates range and aim.</summary>
        /// <returns>True when the button completed an active pulse.</returns>
        internal override bool Request()
        {
            if (!CanRequest())
                return false;
            Restore(true);
            return true;
        }

        #endregion
        #region Validation

        /// <summary>Checks the generator's saved settings and restore action before enabling it.</summary>
        /// <param name="warning">Receives missing or invalid settings.</param>
        /// <returns>True when the selected gravity mode can run.</returns>
        public override bool TryValidate(out string warning)
        {
            return TryValidate(settings, Action, out warning);
        }

        /// <summary>Checks gravity settings and the optional restore button for editor Apply.</summary>
        /// <param name="configuration">Gravity settings in the draft.</param>
        /// <param name="button">Action assigned to restore gravity by input.</param>
        /// <param name="warning">Explains invalid settings or a missing button.</param>
        /// <returns>True when the requested mode and restore settings can be used.</returns>
        public bool TryValidate(GravitySettings configuration, InputActionReference button, out string warning)
        {
            warning = "Configure gravity generator settings.";
            return configuration != null && configuration.TryValidate(out warning)
                && ValidateInput(configuration.UsesRestoreInput, button, out warning);
        }

        #endregion
        #endregion
    }
}
