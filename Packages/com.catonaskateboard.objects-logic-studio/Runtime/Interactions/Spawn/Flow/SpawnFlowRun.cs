using System;
using CatOnASkateboard.AudioStudio;
using CatOnASkateboard.MenuStudio;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Runs the day plan and advances each visitor from arrival to departure.</summary>
    internal sealed class SpawnFlowRun
    {
        #region State

        /// <summary>Day or visit stage currently running.</summary>
        private enum Phase { Delay, Arrival, Waiting, Departure, Transition, Stopped, Entering, AwaitingStart, Resetting }
        private static SpawnFlowRun active;
        private readonly ObjectSpawnManager owner;
        private readonly SpawnFlowPlan plan;
        private readonly Transform staging;
        private readonly MenuSceneTransition transition;
        private readonly System.Random random;
        private GameObject instance;
        private readonly SpawnFlowCompletion completion = new SpawnFlowCompletion();
        private ObjectDialogue arrivalDialogue;
        private SpawnFlowStep step;
        private SpawnFlowMotion motion;
        private SpawnFlowAnimatorRun characterAnimation;
        private SuspendedItemState suspended;
        private Phase phase = Phase.Stopped;
        private int day;
        private int completed;
        private int total;
        private float remaining;
        private float dayRemaining;
        private bool signaled;
        private ObjectInteraction startInteraction;
        private SpawnFlowSceneState sceneState;

        #endregion

        #region Properties

        /// <summary>Current day, counting from one. Zero when the run is stopped.</summary>
        internal int Day => phase == Phase.Stopped ? 0 : day + 1;
        /// <summary>Visits that have ended this day.</summary>
        internal int Completed => completed;
        /// <summary>Number of visits planned for the day, or zero in Timer mode.</summary>
        internal int Total => phase == Phase.Stopped ? 0 : total;

        #endregion

        #region Methods
        #region Lifecycle

        /// <summary>Clears the active run reference at the start of Play Mode.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            active = null;
        }

        /// <summary>Prepares the plan and its random generator for one run.</summary>
        /// <param name="owner">Spawn manager that stays alive across scenes.</param>
        /// <param name="staging">Inactive parent used to prepare a visitor before it appears.</param>
        /// <param name="transition">Controller that fades for scene changes or local resets.</param>
        internal SpawnFlowRun(ObjectSpawnManager owner, Transform staging, MenuSceneTransition transition)
        {
            this.owner = owner;
            this.staging = staging;
            this.transition = transition;
            plan = owner.Settings.Flow;
            random = plan.FixedSeed ? new System.Random(plan.Seed) : new System.Random();
        }

        /// <summary>Starts the first day and keeps its manager alive across scene loads.</summary>
        /// <returns>True if no other Day Flow already owns the run.</returns>
        internal bool Begin()
        {
            // Later scenes can load their own manager. Only the current run stays in charge.
            if (active != null && active != this)
                return false;
            active = this;
            Object.DontDestroyOnLoad(owner.gameObject);
            ObjectInteraction.Signaled += Observe;
            SceneManager.activeSceneChanged += SceneChanged;
            phase = Phase.Entering;
            EnterFirstDay();
            return true;
        }

        /// <summary>Starts the first day once the menu fade has finished.</summary>
        private void EnterFirstDay()
        {
            // Starting Play in the first day's scene can skip the load.
            if (MenuSceneTransition.IsBusy)
                return;
            if (SceneManager.GetActiveScene().path == plan.Days[0].Scene)
                StartDay();
            else
                Load(plan.Days[0].Scene, StartDay);
        }

        /// <summary>Stops listening for game events, releases any resets and removes the visitor.</summary>
        internal void Stop()
        {
            phase = Phase.Stopped;
            ObjectInteraction.Signaled -= Observe;
            startInteraction = null;
            sceneState?.Dispose();
            sceneState = null;
            SceneManager.activeSceneChanged -= SceneChanged;
            RemoveInstance();
            // Only the active run can turn off the fade controller.
            if (active != this)
                return;
            if (transition != null)
                transition.enabled = false;
            active = null;
        }

        /// <summary>Restarts the day after an external reload or stops when another scene takes over.</summary>
        /// <param name="previous">Scene that just lost focus.</param>
        /// <param name="next">Scene that became active.</param>
        private void SceneChanged(Scene previous, Scene next)
        {
            // The fade callback handles scene changes started by this run.
            if (phase is Phase.Transition or Phase.Stopped or Phase.Entering)
                return;
            RemoveInstance();
            sceneState?.Dispose();
            sceneState = null;
            if (next.path == plan.Days[day].Scene)
                StartDay();
            else
            {
                Stop();
                Object.Destroy(owner.gameObject);
            }
        }

        #endregion
        #region Sequence

        /// <summary>Resets the day, starts its music and prepares the first visitor or start condition.</summary>
        private void StartDay()
        {
            // Let the scene animations run again once the fade is over.
            sceneState?.Dispose();
            sceneState = null;
            // Restart the music even if the new day uses the same scene.
            StudioAudio.RestartMusic();
            // Pick the day's visitor count once, including either bound of a random count.
            SpawnFlowDay settings = plan.Days[day];
            completed = 0;
            total = settings.LengthMode == DayLengthMode.Timer ? 0 : settings.RandomCount ? random.Next(settings.Minimum, settings.Maximum + 1) : settings.Count;
            dayRemaining = settings.DayDuration;
            MenuSceneOverlay.Ensure(plan.PauseScene);
            if (!SpawnFlowSceneState.Bind(settings, out startInteraction))
            {
                Fail("Day Flow could not resolve its first-spawn scene interaction. Select it again in the day plan.");
                return;
            }
            if (settings.WaitBeforeFirstSpawn)
            {
                phase = Phase.AwaitingStart;
                signaled = false;
            }
            else
                PrepareStep();
            owner.Signal(InteractionMoment.Started);
        }

        /// <summary>Picks the next visitor and starts its wait before spawning.</summary>
        private void PrepareStep()
        {
            // Sequence wraps if the day has more visits than templates.
            SpawnFlowDay settings = plan.Days[day];
            int index = completed % settings.Steps.Length;
            switch (settings.Selection)
            {
                case SpawnSelection.UniformRandom:
                    index = random.Next(settings.Steps.Length);
                    break;
                case SpawnSelection.WeightedRandom:
                    double weight = 0d;
                    foreach (SpawnFlowStep candidate in settings.Steps)
                        weight += candidate.Weight;
                    double draw = random.NextDouble() * weight;
                    for (int candidate = 0; candidate < settings.Steps.Length; candidate++)
                    {
                        draw -= settings.Steps[candidate].Weight;
                        if (draw < 0d)
                        {
                            index = candidate;
                            break;
                        }
                    }
                    break;
            }
            step = settings.Steps[index];
            remaining = step.Delay;
            signaled = false;
            phase = Phase.Delay;
        }

        /// <summary>Advances the day timer and current visit stage using the recorded signals.</summary>
        internal void Tick()
        {
            // Take off the previous track pose before updating motion or holding it during pause.
            characterAnimation?.RestoreTransforms();
            if (phase == Phase.Entering)
            {
                EnterFirstDay();
                return;
            }
            if (phase is Phase.Transition or Phase.Stopped || Time.timeScale <= 0f)
                return;
            if (phase == Phase.Resetting)
            {
                if (sceneState.Tick(Time.deltaTime))
                    CompleteDay();
                return;
            }
            // Count time after the start condition. On expiry, skip any visitor still waiting to spawn.
            if (plan.Days[day].LengthMode == DayLengthMode.Timer && phase != Phase.AwaitingStart)
            {
                dayRemaining -= Time.deltaTime;
                if (dayRemaining <= 0f && phase == Phase.Delay)
                {
                    FinishDay();
                    return;
                }
            }
            if (!owner.Available(InteractionChannels.Spawn))
                return;
            if (phase is Phase.Arrival or Phase.Waiting or Phase.Departure && (instance == null || !instance.activeSelf))
            {
                FinishStep();
                return;
            }
            characterAnimation?.Tick(Time.deltaTime);
            switch (phase)
            {
                case Phase.AwaitingStart:
                    if (signaled)
                    {
                        startInteraction = null;
                        PrepareStep();
                    }
                    break;
                case Phase.Delay:
                    remaining -= Time.deltaTime;
                    if (remaining <= 0f)
                        Spawn();
                    break;
                case Phase.Arrival:
                    if (AdvanceMotion())
                    {
                        // Enable interactions before the arrival cue can open dialogue.
                        phase = Phase.Waiting;
                        suspended.Restore();
                        characterAnimation?.Move(false);
                        AnnounceArrival();
                    }
                    break;
                case Phase.Waiting:
                    // Payment or temporary Self Eject can keep a completed visitor here.
                    if (!signaled || characterAnimation is { Busy: true }
                        || instance.TryGetComponent(out ObjectEject eject) && eject.AwaitingDespawn)
                        return;
                    if (characterAnimation is { Dying: true })
                    {
                        FinishStep();
                        return;
                    }
                    suspended = new SuspendedItemState(instance, true);
                    suspended.Suspend();
                    motion.Begin(step.WalkOut);
                    suspended.Reveal();
                    characterAnimation?.Move(false);
                    phase = Phase.Departure;
                    break;
                case Phase.Departure:
                    if (AdvanceMotion())
                        FinishStep();
                    break;
            }
        }

        /// <summary>Adds the character's local motion after the path and Animator update.</summary>
        internal void LateTick()
        {
            // Reapply the same sample during pause so the visitor holds its pose.
            characterAnimation?.ApplyTransforms();
        }

        /// <summary>Creates the visitor, links its cards and starts Walk In if enabled.</summary>
        private void Spawn()
        {
            // Find the matching cards while the visitor is inactive and its hierarchy is unchanged.
            instance = ObjectSpawnHistory.Create(step.Prefab, staging, false);
            instance.SetActive(false);
            instance.transform.SetParent(null, false);
            SceneManager.MoveGameObjectToScene(instance, SceneManager.GetActiveScene());
            instance.transform.SetPositionAndRotation(owner.transform.TransformPoint(step.Position), owner.transform.rotation * Quaternion.Euler(step.Rotation));
            ObjectInteraction[] original = step.Prefab.GetComponentsInChildren<ObjectInteraction>(true);
            ObjectInteraction[] generated = instance.GetComponentsInChildren<ObjectInteraction>(true);
            if (!completion.Bind(step, original, generated))
            {
                Fail("The selected completion interaction no longer belongs to the spawned prefab. Select it again in the day plan.");
                return;
            }
            // The arrival dialogue can be different from the one that completes the visit.
            if (step.ArrivalDialogueEnabled)
            {
                int index = Array.IndexOf(original, step.ArrivalDialogue);
                arrivalDialogue = index >= 0 && index < generated.Length ? generated[index] as ObjectDialogue : null;
                arrivalDialogue?.ConfigureArrival();
            }
            motion = new SpawnFlowMotion(instance.transform);
            if (step.CharacterAnimation is { Enabled: true })
                characterAnimation = new SpawnFlowAnimatorRun(step.CharacterAnimation, step.Prefab, instance);
            if (step.WalkIn.Enabled)
            {
                suspended = new SuspendedItemState(instance, true);
                suspended.Suspend();
                motion.Begin(step.WalkIn);
                phase = Phase.Arrival;
            }
            else
                phase = Phase.Waiting;
            if (suspended != null)
                suspended.Reveal();
            else
                instance.SetActive(true);
            characterAnimation?.Move(false);
            if (!step.WalkIn.Enabled)
                AnnounceArrival();
        }

        /// <summary>Advances the current path and passes its speed to the character animation.</summary>
        /// <returns>True if the arrival or departure path is done.</returns>
        private bool AdvanceMotion()
        {
            bool completedMotion = motion.Tick(Time.deltaTime);
            characterAnimation?.Travel(motion.Speed);
            return completedMotion;
        }

        /// <summary>Runs the optional sound and dialogue once the visitor is ready.</summary>
        private void AnnounceArrival()
        {
            if (instance == null || !instance.activeSelf)
                return;
            if (step.NewCustomerSound)
                DialogueAudioRun.AnnounceArrival(instance.transform);
            arrivalDialogue?.RequestArrival();
        }

        /// <summary>Records the day's start condition, visitor completion or Self Eject animation cue.</summary>
        /// <param name="source">Card that published the event.</param>
        /// <param name="moment">Signal type reported by that card.</param>
        private void Observe(ObjectInteraction source, InteractionMoment moment)
        {
            // Start Death on Self Eject before checking whether the same event ends the visit.
            characterAnimation?.Observe(source, moment);
            // Only the selected scene card can start the first visitor's wait.
            if (phase == Phase.AwaitingStart && source == startInteraction && moment == InteractionMoment.Completed)
                signaled = true;
            // Check the current visitor's listed conditions and close its order timer when they pass.
            if (phase == Phase.Waiting && completion.Observe(source, moment))
            {
                signaled = true;
                OrderTimerSession.Complete(instance);
            }
        }

        /// <summary>Clears the visitor and checks whether the day can admit another one.</summary>
        private void FinishStep()
        {
            RemoveInstance();
            completed++;
            if (plan.Days[day].LengthMode == DayLengthMode.Timer ? dayRemaining > 0f : completed < total)
            {
                PrepareStep();
                return;
            }
            FinishDay();
        }

        /// <summary>Starts the day-end resets once no more visitors can spawn.</summary>
        private void FinishDay()
        {
            phase = Phase.Resetting;
            sceneState = SpawnFlowSceneState.Reset(plan.Days[day], owner);
            if (sceneState.Tick(0f))
                CompleteDay();
        }

        /// <summary>Reports day completion and starts the next day or menu fade.</summary>
        private void CompleteDay()
        {
            phase = Phase.Transition;
            owner.Signal(InteractionMoment.Completed);
            if (owner == null || !owner.isActiveAndEnabled)
                return;
            day++;
            if (day < plan.Days.Length || plan.Loop)
            {
                day %= plan.Days.Length;
                // Keep the same scene when requested and return the player while the screen is black.
                if (plan.PreserveScene && SceneManager.GetActiveScene().path == plan.Days[day].Scene)
                {
                    if (!transition.BeginLocal(plan.FadeOut, plan.BlackDelay, plan.FadeIn, PlayerSceneReturn.ReturnActive, StartDay))
                        Fail("Cannot start the day transition. Check the black panel on the scene Canvas.");
                }
                else
                    Load(plan.Days[day].Scene, StartDay);
            }
            else
                Load(plan.MainMenu, FinishRun);
        }

        /// <summary>Removes the Day Flow manager after the menu fade ends.</summary>
        private void FinishRun()
        {
            Stop();
            Object.Destroy(owner.gameObject);
        }

        /// <summary>Loads the next scene through the fade controller and stops if it cannot start.</summary>
        /// <param name="scene">Destination scene path.</param>
        /// <param name="callback">Work to run after the fade-in finishes.</param>
        private void Load(string scene, Action callback)
        {
            phase = Phase.Transition;
            if (!transition.Begin(scene, plan.FadeOut, plan.BlackDelay, plan.FadeIn, callback))
                Fail("Cannot load this day. Check the black panel on the scene Canvas and enable the destination in Build Settings: " + scene);
        }

        /// <summary>Warns about a missing dependency and stops the run.</summary>
        /// <param name="warning">Message that explains what to check.</param>
        private void Fail(string warning)
        {
            Debug.LogWarning(warning, owner);
            Stop();
        }

        /// <summary>Clears visitor state, settles its prices and removes its object.</summary>
        private void RemoveInstance()
        {
            characterAnimation?.Dispose();
            characterAnimation = null;
            // Drop this visit's references before settlement or OnDisable can call back into cleanup.
            GameObject departing = instance;
            instance = null;
            completion.Clear();
            arrivalDialogue = null;
            suspended = null;
            motion = null;
            if (departing == null)
                return;
            ObjectContactModifier.EndPrices(departing);
            departing.SetActive(false);
            Object.Destroy(departing);
        }

        #endregion
        #endregion
    }
}
