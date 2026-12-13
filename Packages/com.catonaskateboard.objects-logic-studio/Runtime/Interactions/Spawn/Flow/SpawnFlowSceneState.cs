using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Finds the day's start condition and handles its end-of-day animation resets.</summary>
    internal sealed class SpawnFlowSceneState : IDisposable
    {
        #region State

        private readonly List<TriggerAnimationReset> resets = new List<TriggerAnimationReset>();

        #endregion

        #region Methods
        #region Boundaries

        /// <summary>Finds the card that must complete before the first visitor can spawn.</summary>
        /// <param name="day">Day about to start its first spawn.</param>
        /// <param name="interaction">Scene card to watch, or null if there is no wait condition.</param>
        /// <returns>True if the card was found or the day can start immediately.</returns>
        internal static bool Bind(SpawnFlowDay day, out ObjectInteraction interaction)
        {
            interaction = day.WaitBeforeFirstSpawn ? day.StartInteraction.Resolve(SceneManager.GetActiveScene()) : null;
            return !day.WaitBeforeFirstSpawn || interaction != null;
        }

        /// <summary>Starts the selected animation resets before the day changes.</summary>
        /// <param name="day">Day that is ending.</param>
        /// <param name="owner">Manager to select from a warning if a scene link is missing.</param>
        /// <returns>Reset batch that keeps the animations paused until the next day starts.</returns>
        internal static SpawnFlowSceneState Reset(SpawnFlowDay day, ObjectSpawnManager owner)
        {
            SpawnFlowSceneState state = new SpawnFlowSceneState();
            Scene scene = SceneManager.GetActiveScene();
            switch (day.ResetAnimations)
            {
                case DayAnimationReset.All:
                    // Include animations that another card currently has disabled.
                    foreach (GameObject root in scene.GetRootGameObjects())
                        foreach (ObjectTriggerAnimation animation in root.GetComponentsInChildren<ObjectTriggerAnimation>(true))
                            state.Add(animation);
                    break;
                case DayAnimationReset.Selected:
                    foreach (SceneInteractionReference reference in day.AnimationsToReset)
                        if (reference.Resolve(scene) is ObjectTriggerAnimation animation)
                            state.Add(animation);
                        else
                            Debug.LogWarning("Day Flow could not resolve a selected animation to reset: " + reference.Path, owner);
                    break;
            }
            return state;
        }

        /// <summary>Starts a return to the initial pose and tracks it once.</summary>
        /// <param name="animation">Scene animation selected for reset.</param>
        private void Add(ObjectTriggerAnimation animation)
        {
            TriggerAnimationReset reset = animation.ResetToInitial();
            if (reset != null && !resets.Contains(reset))
                resets.Add(reset);
        }

        /// <summary>Advances the resets together while the day waits for all of them.</summary>
        /// <param name="deltaTime">Seconds of game time since the last update.</param>
        /// <returns>True if every animation has finished or gone away.</returns>
        internal bool Tick(float deltaTime)
        {
            bool complete = true;
            // Tick every reset even if an earlier one is still running.
            foreach (TriggerAnimationReset reset in resets)
                complete &= reset.Tick(deltaTime);
            return complete;
        }

        /// <summary>Lets the scene animations run on their own again after the reset batch ends.</summary>
        public void Dispose()
        {
            foreach (TriggerAnimationReset reset in resets)
                reset.Dispose();
            resets.Clear();
        }

        #endregion
        #endregion
    }
}
