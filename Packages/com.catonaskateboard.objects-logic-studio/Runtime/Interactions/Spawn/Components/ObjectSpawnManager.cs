using System;
using System.Collections.Generic;
using CatOnASkateboard.MenuStudio;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Runs the day schedule or spawns prefabs when other interactions complete.</summary>
    [AddComponentMenu("Objects Logic Studio/Spawn Management")]
    public sealed class ObjectSpawnManager : ObjectExtendedInteraction
    {
        #region Serialized Fields

        [Header("Spawn Management")]
        [Tooltip("Choose a day schedule or the conditions and prefabs for a spawn rule.")]
        [SerializeField]
        private SpawnManagementSettings settings = new SpawnManagementSettings();

        [Tooltip("Inactive child created by Apply. Used to prepare spawns before they become active.")]
        [SerializeField]
        [HideInInspector]
        private Transform staging;

        [Tooltip("Controller for scene fades. It uses the black panel on each scene's Canvas.")]
        [SerializeField]
        [HideInInspector]
        private MenuSceneTransition transition;

        #endregion

        #region State

        private readonly Dictionary<Transform, SpawnProgress> progress = new Dictionary<Transform, SpawnProgress>();
        private readonly List<SpawnProgress> pending = new List<SpawnProgress>();
        private readonly List<Transform> expired = new List<Transform>();
        private readonly List<GameObject> spawned = new List<GameObject>();
        private System.Random random;
        private bool[] used;
        private bool ready;
        private int animating;
        private int observedSession = -1;
        private static int session;
        private SpawnFlowRun flow;

        #endregion

        #region Properties

        /// <summary>Length of the arrival animation used by the start effect.</summary>
        internal override float VfxDuration => settings is { Mode: SpawnManagementMode.CompletionRules, Animation: { Enabled: true } arrival }
            ? arrival.Duration : 0f;
        /// <summary>Keeps the effect active while any batch is still arriving.</summary>
        internal override bool VfxRunning => animating > 0;

        /// <summary>Saved settings used by the editor and spawn manager.</summary>
        public SpawnManagementSettings Settings => settings;
        /// <summary>Identifies the Spawn Management card in the interaction stack.</summary>
        public override ExtendedInteractionKind Kind => ExtendedInteractionKind.SpawnManagement;
        /// <summary>Number of source instances waiting for a delayed or blocked spawn.</summary>
        public int PendingCount => pending.Count;
        /// <summary>Current one-based day, or zero when no day flow is running.</summary>
        public int CurrentDay => flow?.Day ?? 0;
        /// <summary>Visitors completed during the current day.</summary>
        public int CompletedSpawns => flow?.Completed ?? 0;
        /// <summary>Planned visitor count, or zero when the day admits visitors by time.</summary>
        public int PlannedSpawns => flow?.Total ?? 0;

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Starts a new set of spawn counts when Play Mode starts.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession()
        {
            // Re-enabling a pooled manager during the same session keeps its counts.
            session++;
        }

        /// <summary>Starts managers at Play Mode entry even when scene reload is off.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Rebuild()
        {
            foreach (ObjectSpawnManager manager in FindObjectsByType<ObjectSpawnManager>())
                if (manager.isActiveAndEnabled)
                    manager.OnEnable();
        }

        /// <summary>Checks the settings and starts Day Flow or listens for completion events.</summary>
        private void OnEnable()
        {
            if (InteractionRuntimeState.IsStaging)
                return;
            // Remove an old subscription before checking the mode and session again.
            Signaled -= Observe;
            if (flow != null && observedSession == session)
                return;
            if (observedSession != session)
            {
                flow?.Stop();
                flow = null;
                observedSession = session;
                progress.Clear();
                pending.Clear();
                spawned.Clear();
                animating = 0;
                random = null;
            }
            ready = TryValidate(out string warning);
            if (!ready)
            {
                Debug.LogWarning(warning, this);
                return;
            }
            if (settings.Mode == SpawnManagementMode.DayFlow)
            {
                if (Application.isPlaying)
                {
                    flow = new SpawnFlowRun(this, staging, transition);
                    ready = flow.Begin();
                }
                return;
            }
            // Keep the existing random stream when a completion rule re-enables during play.
            random ??= settings.FixedSeed ? new System.Random(settings.Seed) : new System.Random();
            used = new bool[settings.Choices.Length];
            Signaled += Observe;
        }

        /// <summary>Unsubscribes completion rules or stops the Day Flow when disabled.</summary>
        private void OnDisable()
        {
            if (InteractionRuntimeState.IsStaging)
                return;
            Signaled -= Observe;
            flow?.Stop();
            flow = null;
        }

        #endregion

        #region Conditions

        /// <summary>Checks the plan or rule and the dependencies that Apply sets up.</summary>
        /// <param name="warning">First missing setting, scene or source binding.</param>
        /// <returns>True if the manager can run in its selected mode.</returns>
        public override bool TryValidate(out string warning)
        {
            warning = "Spawn Management settings are missing.";
            if (settings == null || !settings.TryValidate(out warning))
                return false;
            if (settings.Mode == SpawnManagementMode.DayFlow)
            {
                warning = "Day Flow needs a dedicated, unparented manager root. Apply it in Objects Logic Studio to prepare staging and the black overlay.";
                if (transform.parent != null || staging == null || staging == transform || !staging.IsChildOf(transform)
                    || staging.gameObject.activeSelf || transition == null)
                    return false;
                if (Application.isPlaying)
                {
                    // Day Flow must be able to load every day scene and the final menu.
                    foreach (SpawnFlowDay day in settings.Flow.Days)
                        if (!Application.CanStreamedLevelBeLoaded(day.Scene))
                        {
                            warning = "Enable the day scene in Build Settings: " + day.Scene;
                            return false;
                        }
                    if (!settings.Flow.Loop && !Application.CanStreamedLevelBeLoaded(settings.Flow.MainMenu))
                    {
                        warning = "Enable the final Main Menu scene in Build Settings.";
                        return false;
                    }
                }
                warning = string.Empty;
                return true;
            }
            if (settings.Animation.Enabled && (staging == null || staging == transform || !staging.IsChildOf(transform) || staging.gameObject.activeSelf))
            {
                warning = "Apply this spawn rule in Objects Logic Studio to prepare its inactive animation staging child.";
                return false;
            }
            // Apply writes the source links. In Play Mode each condition must resolve its instance root.
            if (Application.isPlaying)
                foreach (SpawnCondition condition in settings.Conditions)
                    if (string.IsNullOrEmpty(condition.SourceId) || !condition.Source.TryResolveCompletionRoot(condition.SourceId, out _))
                    {
                        warning = "Reapply Spawn Management in Objects Logic Studio to prepare its source prefab bindings.";
                        return false;
                    }
            return true;
        }

        /// <summary>Counts a matching completion or dialogue step for its source instance.</summary>
        /// <param name="source">Card that published the event.</param>
        /// <param name="moment">Type of signal published by the card.</param>
        private void Observe(ObjectInteraction source, InteractionMoment moment)
        {
            // Ignore events while this spawn rule is locked or unavailable.
            if (!ready || !Available(InteractionChannels.Spawn)
                || source == null)
                return;
            for (int index = 0; index < settings.Conditions.Length; index++)
            {
                if (!settings.Conditions[index].Step.Matches(source, moment)
                    || !source.TryResolveCompletionRoot(settings.Conditions[index].SourceId, out Transform sourceRoot))
                    continue;
                Prune();
                if (!progress.TryGetValue(sourceRoot, out SpawnProgress state))
                {
                    state = new SpawnProgress(sourceRoot, settings.Conditions.Length);
                    progress.Add(sourceRoot, state);
                }
                if (!state.Pending && state.Counts[index] < settings.Conditions[index].Count)
                    state.Counts[index]++;
                if (!state.Ready(settings))
                    return;
                // Count the cycle and reset its conditions before rolling for a batch.
                state.Cycles++;
                Array.Clear(state.Counts, 0, state.Counts.Length);
                if (random.NextDouble() >= settings.Chance)
                    return;
                state.Pending = true;
                state.Due = Time.time + Mathf.Lerp(settings.MinimumDelay, settings.MaximumDelay, (float)random.NextDouble());
                pending.Add(state);
                return;
            }
        }

        /// <summary>Removes destroyed sources once their queued batch has run.</summary>
        private void Prune()
        {
            // Clean up on a matching signal so idle rules can skip source checks.
            expired.Clear();
            foreach (KeyValuePair<Transform, SpawnProgress> pair in progress)
                if (pair.Key == null && !pair.Value.Pending)
                    expired.Add(pair.Key);
            foreach (Transform source in expired)
                progress.Remove(source);
        }

        #endregion

        #region Output

        /// <summary>Advances Day Flow or runs one queued batch with room to spawn.</summary>
        private void Update()
        {
            if (flow != null)
            {
                flow.Tick();
                return;
            }
            // Run draws outside the source signal so spawned objects cannot re-enter the same draw.
            if (!ready || pending.Count == 0 || Time.timeScale <= 0f || !Available(InteractionChannels.Spawn))
                return;
            // Count surviving outputs only when the rule has a limit.
            if (settings.LimitAlive)
                for (int index = spawned.Count - 1; index >= 0; index--)
                    if (spawned[index] == null)
                        spawned.RemoveAt(index);
            for (int index = pending.Count - 1; index >= 0; index--)
            {
                SpawnProgress state = pending[index];
                if (Time.time < state.Due || settings.LimitAlive && spawned.Count + settings.Draws > settings.MaximumAlive)
                    continue;
                pending.RemoveAt(index);
                Spawn(state);
                state.Pending = false;
                // Let at most one batch start per frame.
                break;
            }
        }

        /// <summary>Applies Day Flow pose changes after Unity evaluates the Animator.</summary>
        private void LateUpdate()
        {
            flow?.LateTick();
        }

        /// <summary>Draws the batch's prefabs and spawns them at the configured output.</summary>
        /// <param name="state">Source whose ready cycle triggered the batch.</param>
        private void Spawn(SpawnProgress state)
        {
            // Clear previous picks and keep the source's sequence position.
            Array.Clear(used, 0, used.Length);
            int count = settings.Draws;
            SpawnBatch batch = null;
            if (settings.Animation.Enabled)
            {
                animating++;
                batch = new SpawnBatch(this, count);
            }
            Signal(InteractionMoment.Started);
            for (int draw = 0; draw < count; draw++)
            {
                int selected = SpawnDraw.Select(settings, random, state, used);
                if (selected < 0)
                {
                    // Report missing outputs so a partial batch cannot leave its arrival effect running.
                    batch?.Finish(false, count - draw);
                    return;
                }
                used[selected] = settings.WithoutReplacement;
                // Use the square root to spread points evenly across the disk.
                float angle = (float)random.NextDouble() * Mathf.PI * 2f;
                float radius = Mathf.Sqrt((float)random.NextDouble()) * settings.Radius;
                Vector3 position = transform.TransformPoint(settings.Position)
                    + transform.rotation * new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                Quaternion rotation = transform.rotation * Quaternion.Euler(settings.Rotation)
                    * Quaternion.Euler(0f, settings.RandomYaw ? (float)random.NextDouble() * 360f : 0f, 0f);
                GameObject created;
                if (batch != null)
                {
                    created = ObjectSpawnHistory.Create(settings.Choices[selected].Prefab, staging, false);
                    created.SetActive(false);
                    created.transform.SetParent(null, false);
                    SceneManager.MoveGameObjectToScene(created, gameObject.scene);
                    SpawnArrival.Begin(created, position, rotation, settings.Animation, batch);
                }
                else
                {
                    created = ObjectSpawnHistory.Create(settings.Choices[selected].Prefab, position, rotation);
                    SceneManager.MoveGameObjectToScene(created, gameObject.scene);
                }
                if (settings.LimitAlive)
                    spawned.Add(created);
            }
            if (batch == null)
                Signal(InteractionMoment.Completed);
        }

        /// <summary>Stops tracking one batch and signals completion if every object arrived.</summary>
        /// <param name="completed">True if every object reached its final pose.</param>
        internal void CompleteAnimation(bool completed)
        {
            animating--;
            if (completed)
                Signal(InteractionMoment.Completed);
        }

        #endregion

        #endregion
    }
}
