using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Sets how a dialogue starts, interrupts, replays and displays its pages.</summary>
    [Serializable]
    public class DialoguePolicy
    {
        #region Fields
        [Header("Range")]
        [Tooltip("Choose limited distances or permit dialogue at any distance. A trigger can still set its own distances.")]
        public DialogueRangeMode RangeMode;
        [Tooltip("Farthest distance in metres for starting or resuming a page.")]
        [Range(0.1f, 20f)]
        public float Distance = 3f;
        [Tooltip("Distance in metres beyond which the page closes. Use at least the start distance.")]
        [Range(0.1f, 25f)]
        public float ExitDistance = 4f;
        [Tooltip("Higher values go first when several dialogues can use the HUD.")]
        [Range(-100, 100)]
        public int Priority;
        [Tooltip("Let the selected actions use a shared button before Dialogue.")]
        public bool PreferSingleActions = true;
        [Tooltip("Actions that get first use of the shared button.")]
        public DialogueActionPriority PreferredActions = DialogueActionPriority.Throw;
        [Header("Cursor")]
        [Tooltip("Aim at this object with a clear line of sight to start or resume.")]
        public bool RequireSightToStart;
        [Tooltip("Aim at this object with a clear line of sight to advance or close the page.")]
        public bool RequireSightToContinue;
        [Tooltip("Hide the page when the cursor leaves this object or an obstacle blocks it.")]
        public bool HideWhenSightLost;
        [Tooltip("Layers that can block sight. Ignores the player, this object and trigger colliders.")]
        public LayerMask ObstacleMask = ~0;
        [Header("Replay")]
        [Tooltip("When range, sight or availability closes the page, resume it, restart its entry or return to Start.")]
        public DialogueInterruption Interruption;
        [Tooltip("Allow a completed tree to restart after leaving Exit Distance and returning.")]
        public bool ReplayOnReturn = true;
        [Tooltip("Press the start button to replay a completed tree while still in range.")]
        public bool ReplayOnInput;
        [Header("Interruption Block")]
        [Tooltip("Let an interruption connected to itself replace its current entry when another trigger matches.")]
        public bool AllowSelfInterruption;
        [Tooltip("Seconds after this interruption starts before the same block can trigger again.")]
        [Range(0f, 60f)]
        public float InterruptionCooldown;
        [Header("Audio")]
        [Tooltip("Voice and final sound for this dialogue.")]
        public DialogueAudioSettings Audio = new DialogueAudioSettings();
        [Header("Dialogue Box")]
        [Tooltip("Fade times and speaker position for the dialogue box.")]
        public DialogueBoxSettings Box = new DialogueBoxSettings();

        #endregion

        #region Methods

        #region Composition

        /// <summary>Copies the policy so a block can replace its chosen settings.</summary>
        /// <returns>Copy that shares the audio and box settings until a block overrides them.</returns>
        internal DialoguePolicy Copy()
        {
            return (DialoguePolicy)MemberwiseClone();
        }

        #endregion

        #region Range

        /// <summary>Gets the squared distance at which a trigger can open the dialogue.</summary>
        /// <param name="trigger">The trigger that may override this policy's range.</param>
        /// <returns>Squared entry distance, or infinity for an unlimited policy.</returns>
        internal float StartDistanceSquared(DialogueTriggerPreset trigger)
        {
            if (trigger is { OverrideRange: true })
                return trigger.Distance * trigger.Distance;
            return RangeMode == DialogueRangeMode.Unlimited ? float.PositiveInfinity : Distance * Distance;
        }

        /// <summary>Gets the squared distance at which the dialogue closes or rearms.</summary>
        /// <param name="trigger">The trigger that may override this policy's range.</param>
        /// <returns>Squared exit distance, or infinity for an unlimited policy.</returns>
        internal float ExitDistanceSquared(DialogueTriggerPreset trigger = null)
        {
            if (trigger is { OverrideRange: true })
                return trigger.ExitDistance * trigger.ExitDistance;
            return RangeMode == DialogueRangeMode.Unlimited ? float.PositiveInfinity : ExitDistance * ExitDistance;
        }

        #endregion

        #region Validation

        /// <summary>Checks the dialogue settings used by the card or overridden by a block.</summary>
        /// <param name="warning">First setting to fix, or an empty string when valid.</param>
        /// <param name="sections">Settings to check. A block checks only the groups it overrides.</param>
        /// <returns>True if the selected settings can be used.</returns>
        public bool TryValidatePolicy(out string warning, DialoguePolicySection sections = DialoguePolicySection.All)
        {
            warning = "Choose supported dialogue override sections.";
            if ((sections & ~DialoguePolicySection.All) != 0)
                return false;
            // Input priority is part of the range group.
            warning = "Choose a supported Dialogue Range mode.";
            if ((sections & DialoguePolicySection.Range) != 0 && RangeMode is not (DialogueRangeMode.Limited or DialogueRangeMode.Unlimited))
                return false;
            warning = "Dialogue needs positive range and Exit Distance at least as large as Distance.";
            if ((sections & DialoguePolicySection.Range) != 0 && RangeMode == DialogueRangeMode.Limited
                && (!InteractionValues.Positive(Distance) || !InteractionValues.Positive(ExitDistance) || ExitDistance < Distance))
                return false;
            if ((sections & DialoguePolicySection.Range) != 0 && PreferSingleActions
                && (int)PreferredActions != -1 && (PreferredActions & ~DialogueActionPriority.All) != 0)
            {
                warning = "Choose supported single action priorities.";
                return false;
            }
            // Check each section a block actually uses.
            warning = "Choose a supported dialogue interruption policy.";
            if ((sections & DialoguePolicySection.Replay) != 0
                && Interruption is not (DialogueInterruption.Resume or DialogueInterruption.Restart or DialogueInterruption.RestartTree))
                return false;
            warning = "Interruption Cooldown must be a finite, non-negative number of seconds.";
            if ((sections & DialoguePolicySection.InterruptionBlock) != 0
                && (!float.IsFinite(InterruptionCooldown) || InterruptionCooldown < 0f))
                return false;
            warning = "Configure valid dialogue audio.";
            if ((sections & DialoguePolicySection.Audio) != 0 && (Audio == null || !Audio.IsValid()))
                return false;
            warning = "Configure the dialogue box.";
            if ((sections & DialoguePolicySection.Box) != 0 && (Box == null || !Box.TryValidate(out warning)))
                return false;
            warning = string.Empty;
            return true;
        }

        #endregion

        #endregion
    }
}
