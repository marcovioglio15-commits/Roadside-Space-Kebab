using System;
using CatOnASkateboard.MenuStudio;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Sets the day order, scenes and fades for one Day Flow.</summary>
    [CreateAssetMenu(menuName = "Objects Logic Studio/Day Flow Plan", fileName = "DayFlowPlan")]
    public sealed class SpawnFlowPlan : MenuTransitionProfile
    {
        #region Fields

        [Header("Days")]
        [Tooltip("Days in play order. Each day has a scene and a visit list.")]
        public SpawnFlowDay[] Days = Array.Empty<SpawnFlowDay>();
        [Tooltip("After the last day, start the first day again. Turn off to load Main Menu.")]
        public bool Loop = true;
        [Tooltip("Keep the scene loaded if the next day uses it. Reset the player's position while the screen is black.")]
        public bool PreserveScene = true;
        [Tooltip("Scene opened after the last day when Loop is off.")]
        public string MainMenu = string.Empty;
        [Tooltip("Pause menu scene to load alongside each day's gameplay scene.")]
        public string PauseScene = string.Empty;
        [Header("Black Fade")]
        [Tooltip("Seconds to fade to black, even while the game is paused.")]
        [Range(0f, 5f)]
        public float FadeOut = 0.5f;
        [Tooltip("Minimum seconds the screen stays black after the next scene is ready.")]
        [Range(0f, 10f)]
        public float BlackDelay = 0.2f;
        [Tooltip("Seconds to fade in from black, even while the game is paused.")]
        [Range(0f, 5f)]
        public float FadeIn = 0.5f;
        [Header("Randomness")]
        [Tooltip("Start from the same random seed each time you play.")]
        public bool FixedSeed;
        [Tooltip("Seed for repeatable visitor counts and visit order.")]
        public int Seed = 1;

        #endregion

        #region Properties

        /// <summary>Fade-to-black time also used by the main menu's Play command.</summary>
        public override float FadeOutSeconds => FadeOut;
        /// <summary>Black screen hold also used by the main menu's Play command.</summary>
        public override float BlackSeconds => BlackDelay;
        /// <summary>Fade-in time also used by the main menu's Play command.</summary>
        public override float FadeInSeconds => FadeIn;

        #endregion

        #region Methods
        #region Validation

        /// <summary>Checks the fade times and every day before starting the schedule.</summary>
        /// <param name="warning">First missing or invalid day or scene setting.</param>
        /// <returns>True if the plan settings pass. The manager checks build scenes separately.</returns>
        public bool TryValidate(out string warning)
        {
            warning = "Add at least one day and assign Main Menu when Loop is disabled.";
            if (Days == null || Days.Length == 0 || !Loop && string.IsNullOrWhiteSpace(MainMenu))
                return false;
            warning = "Set the fade times and Black Delay to finite values of 0 or more.";
            if (!Duration(FadeOut) || !Duration(FadeIn) || !Duration(BlackDelay))
                return false;
            // Report the missing entry even if the previous day passed.
            foreach (SpawnFlowDay day in Days)
            {
                warning = "Configure every day in the plan.";
                if (day == null || !day.TryValidate(out warning))
                    return false;
            }
            warning = string.Empty;
            return true;
        }

        /// <summary>Checks a delay or duration that can be zero for an immediate step.</summary>
        /// <param name="value">Configured number of seconds.</param>
        /// <returns>True if the value is finite and at least zero.</returns>
        internal static bool Duration(float value)
        {
            return float.IsFinite(value) && value >= 0f;
        }

        #endregion
        #endregion
    }

    /// <summary>Sets one day's scene, visit limit and visitor choices.</summary>
    [Serializable]
    public sealed class SpawnFlowDay
    {
        #region Fields

        [Header("Day")]
        [Tooltip("Name shown for the day in the editor and Scene view.")]
        public string Name = "Day";
        [Tooltip("Gameplay scene where this day's visits take place.")]
        public string Scene = string.Empty;
        [Tooltip("Wait for the start card to complete before counting the first visitor's delay.")]
        public bool WaitBeforeFirstSpawn;
        [Tooltip("Scene card that must complete before the first visitor.")]
        public SceneInteractionReference StartInteraction = new SceneInteractionReference();
        [Tooltip("Choose which Trigger Animations return to their starting pose before the day changes.")]
        public DayAnimationReset ResetAnimations;
        [Tooltip("Scene animations to return when Reset Animations is Selected.")]
        public SceneInteractionReference[] AnimationsToReset = Array.Empty<SceneInteractionReference>();
        [Tooltip("Pick the visit count when the day starts, including either limit.")]
        public bool RandomCount;
        [Tooltip("Finish after a visit count or stop admitting visitors when time runs out.")]
        public DayLengthMode LengthMode;
        [Tooltip("Seconds to admit visitors after the day can start. Pause stops the timer. The current visitor can finish.")]
        [Range(1f, 3600f)]
        public float DayDuration = 300f;
        [Tooltip("Number of visits to finish before the day ends.")]
        public int Count = 1;
        [Tooltip("Smallest count Random Count can choose.")]
        public int Minimum = 1;
        [Tooltip("Largest count Random Count can choose.")]
        public int Maximum = 3;
        [Tooltip("Sequence follows the list in order. Random modes pick a step for each visitor.")]
        public SpawnSelection Selection = SpawnSelection.Sequence;
        [Tooltip("Visitor prefabs, movement and completion conditions for this day.")]
        public SpawnFlowStep[] Steps = Array.Empty<SpawnFlowStep>();

        #endregion

        #region Methods
        #region Validation

        /// <summary>Checks the day's length, scene links and every visit step.</summary>
        /// <param name="warning">First invalid day setting or visit step.</param>
        /// <returns>True if the day can choose and run its visits.</returns>
        public bool TryValidate(out string warning)
        {
            warning = "Each day needs a scene, positive spawn counts and at least one step.";
            if (string.IsNullOrWhiteSpace(Scene) || Steps == null || Steps.Length == 0
                || LengthMode == DayLengthMode.SpawnCount && (RandomCount ? Minimum <= 0 || Maximum < Minimum || Maximum == int.MaxValue : Count <= 0))
                return false;
            warning = "Choose a supported day length mode and a positive finite Day Duration for Timer mode.";
            if (LengthMode is not (DayLengthMode.SpawnCount or DayLengthMode.Timer)
                || LengthMode == DayLengthMode.Timer && !InteractionValues.Positive(DayDuration))
                return false;
            warning = "Choose a supported spawn selection mode.";
            if (Selection is not (SpawnSelection.Sequence or SpawnSelection.UniformRandom or SpawnSelection.WeightedRandom))
                return false;
            warning = "Select a valid first-spawn interaction and supported animation reset policy.";
            if (WaitBeforeFirstSpawn && StartInteraction is not { IsValid: true }
                || ResetAnimations is not (DayAnimationReset.None or DayAnimationReset.All or DayAnimationReset.Selected))
                return false;
            if (ResetAnimations == DayAnimationReset.Selected)
            {
                warning = "Select at least one scene Trigger Animation to reset.";
                if (AnimationsToReset == null || AnimationsToReset.Length == 0)
                    return false;
                foreach (SceneInteractionReference animation in AnimationsToReset)
                    if (animation is not { IsValid: true } || animation.Interaction.Kind != InteractionTemplateKind.TriggerAnimation)
                        return false;
            }
            bool weighted = false;
            foreach (SpawnFlowStep step in Steps)
            {
                warning = "Configure every visit step for this day.";
                if (step == null || !step.TryValidate(out warning))
                    return false;
                weighted |= step.Weight > 0f;
            }
            warning = Selection == SpawnSelection.WeightedRandom && !weighted ? "At least one step needs a positive weight." : string.Empty;
            return warning.Length == 0;
        }

        #endregion
        #endregion
    }

    /// <summary>Chooses which scene animations return to their starting pose at day end.</summary>
    public enum DayAnimationReset { None, All, Selected }

    /// <summary>Chooses whether a day admits visitors by count or by time.</summary>
    public enum DayLengthMode { SpawnCount, Timer }
}
