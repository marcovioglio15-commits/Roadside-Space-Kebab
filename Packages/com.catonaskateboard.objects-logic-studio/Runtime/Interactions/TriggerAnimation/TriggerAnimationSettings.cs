using System;
using CatOnASkateboard.PlayerStudio;
using CatOnASkateboard.TweeningStudio;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Chooses what starts the animation.</summary>
    public enum TriggerAnimationActivation { Action, CenterCollider, Proximity, Interaction, RequestOnly }

    /// <summary>Chooses what to do when the player leaves proximity range.</summary>
    public enum TriggerAnimationExit { Pause, Reset, Finish, ReturnToStart }

    /// <summary>Sets the animation trigger, two local poses and their return behavior.</summary>
    [Serializable]
    public sealed class TriggerAnimationSettings
    {
        #region Fields

        [Header("Targeting")]
        [Tooltip("Choose what starts the animation. Request Only waits for an explicit request, such as from Eject.")]
        public TriggerAnimationActivation Activation;
        [Tooltip("Range, aim and obstruction checks for input activation.")]
        public TransferTargetSettings Target = new TransferTargetSettings();
        [Header("Interaction Trigger")]
        [Tooltip("Interaction on this object that starts the animation.")]
        public LocalInteractionReference Source = new LocalInteractionReference();
        [Tooltip("Start on the chosen interaction's Started or Completed signal.")]
        public InteractionMoment Moment;
        [Header("Proximity")]
        [Tooltip("Distance from the player to the object pivot that starts the animation, in metres.")]
        [Range(0.1f, 20f)]
        public float ProximityDistance = 3f;
        [Tooltip("Distance in metres that ends activation. Use at least the start distance.")]
        [Range(0.1f, 25f)]
        public float ExitDistance = 3.2f;
        [Tooltip("Keep alternating between the two poses while the player stays nearby.")]
        public bool Loop;
        [Tooltip("Pause in place, reset immediately, finish the current cycle, or animate back to the initial endpoint on exit.")]
        public TriggerAnimationExit OnExit;
        [Tooltip("Continue the paused move when the player comes back. Turn off to restart at the initial pose.")]
        public bool ResumeOnReentry;
        [Header("Animation")]
        [Tooltip("Child to animate. Leave empty to animate the interaction root.")]
        public string Path = string.Empty;
        [Tooltip("Optional tween with absolute Root tracks. The first and last samples become State A and State B.")]
        public TweenPreset Tween;
        [Tooltip("First local pose.")]
        public PlayerToolPose StateA = PlayerToolPose.Identity;
        [Tooltip("Second local pose.")]
        public PlayerToolPose StateB = new PlayerToolPose { Rotation = new Vector3(0f, 90f, 0f), Scale = Vector3.one };
        [Tooltip("Use State B as the starting pose.")]
        public bool StartAtB;
        [Tooltip("Seconds to reach the next pose. Zero moves there immediately.")]
        [Range(0f, 10f)]
        public float Duration = 0.35f;
        [Tooltip("Rotation direction toward State B. Clockwise uses negative angles on each changed local axis.")]
        public TransformRotationDirection ForwardRotation = TransformRotationDirection.Shortest;
        [Tooltip("Rotation direction toward State A during a normal toggle.")]
        public TransformRotationDirection ReturnRotation = TransformRotationDirection.Shortest;
        [Header("Automatic Return")]
        [Tooltip("Return to the starting pose after reaching the other pose.")]
        public bool AutoReturn;
        [Tooltip("Seconds to wait at the other pose before returning. Locks pause the timer.")]
        [Range(0f, 30f)]
        public float ReturnDelay = 1f;
        [Tooltip("Seconds for automatic, proximity-exit and day returns. Zero returns immediately.")]
        [Range(0f, 10f)]
        public float AutoReturnDuration = 0.35f;
        [Tooltip("Rotation direction for automatic, proximity-exit and day returns.")]
        public TransformRotationDirection AutoReturnRotation = TransformRotationDirection.Shortest;

        #endregion

        #region Properties

        /// <summary>Whether this activation mode participates in player input selection.</summary>
        public bool UsesInput => Activation is TriggerAnimationActivation.Action or TriggerAnimationActivation.CenterCollider;
        /// <summary>Time used for a complete toggle between the endpoints.</summary>
        public float ToggleDuration => Tween != null ? Tween.Duration : Duration;

        #endregion

        #region Methods

        #region Validation

        /// <summary>Checks the active trigger, endpoint poses and any return settings used.</summary>
        /// <param name="warning">Receives invalid timing, targeting or pose values.</param>
        /// <returns>True when the preset's active settings pass.</returns>
        public bool TryValidate(out string warning)
        {
            // Each activation type checks only the settings it uses.
            warning = "Configure animation targeting.";
            if (Activation == TriggerAnimationActivation.Action && (Target == null || !Target.TryValidate(out warning)))
                return false;
            warning = "Choose a supported trigger and a positive reach where required. Proximity exit distance must be at least its start distance.";
            if (Activation is not (TriggerAnimationActivation.Action or TriggerAnimationActivation.CenterCollider or TriggerAnimationActivation.Proximity
                    or TriggerAnimationActivation.Interaction or TriggerAnimationActivation.RequestOnly)
                || Activation == TriggerAnimationActivation.CenterCollider && (Target == null || !float.IsFinite(Target.Distance) || Target.Distance <= 0f)
                || Activation == TriggerAnimationActivation.Proximity && (!float.IsFinite(ProximityDistance) || ProximityDistance <= 0f
                    || !float.IsFinite(ExitDistance) || ExitDistance < ProximityDistance
                    || OnExit is not (TriggerAnimationExit.Pause or TriggerAnimationExit.Reset or TriggerAnimationExit.Finish or TriggerAnimationExit.ReturnToStart)))
                return false;
            warning = "Select another local interaction and its Started or Completed event.";
            if (Activation == TriggerAnimationActivation.Interaction && (Source == null || !Source.IsValid
                || Source.Kind == InteractionTemplateKind.TriggerAnimation || Moment is not (InteractionMoment.Started or InteractionMoment.Completed)))
                return false;
            warning = "Check both endpoint poses and rotation directions. Use positive scales and a duration of zero or more.";
            if (Path == null || Tween == null && (!StateA.IsValid() || !StateB.IsValid() || !float.IsFinite(Duration) || Duration < 0f
                || !TransformRotation.IsValid(ForwardRotation) || !TransformRotation.IsValid(ReturnRotation)))
                return false;
            if (Tween != null)
            {
                if (!Tween.TryValidate(out warning))
                    return false;
                foreach (TweenTrack track in Tween.Tracks)
                    if (track.Slot != TweenPreset.Root || !track.PoseOnly && (track.Relative || track.Space == TweenSpace.Anchored))
                    {
                        warning = "Trigger Animation requires absolute Root tracks in local or world space.";
                        return false;
                    }
            }
            warning = "Use an automatic return delay and duration of zero or more and a valid rotation direction.";
            if (AutoReturn && (!float.IsFinite(ReturnDelay) || ReturnDelay < 0f)
                || (AutoReturn || Activation == TriggerAnimationActivation.Proximity && OnExit == TriggerAnimationExit.ReturnToStart)
                && (!float.IsFinite(AutoReturnDuration) || AutoReturnDuration < 0f || Tween == null && !TransformRotation.IsValid(AutoReturnRotation)))
                return false;
            warning = string.Empty;
            return true;
        }

        #endregion

        #endregion
    }
}
