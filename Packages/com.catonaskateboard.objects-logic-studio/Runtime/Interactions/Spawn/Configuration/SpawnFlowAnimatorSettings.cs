using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Sets the animations a visitor can play during a visit.</summary>
    [Serializable]
    public sealed class SpawnFlowAnimatorSettings
    {
        #region Fields

        [Header("Character Animation")]
        [Tooltip("Animator on the visitor prefab. Select it to choose states from its controller.")]
        public Animator Target;
        [Tooltip("Loop while the visitor moves along Walk In or Walk Out.")]
        public SpawnFlowAnimatorState Walk = new SpawnFlowAnimatorState();
        [Tooltip("Loop while the visitor waits, including pauses along a path.")]
        public SpawnFlowAnimatorState Idle = new SpawnFlowAnimatorState();
        [Tooltip("Loop while dialogue is speaking. Characters follows text reveal and voice. Interval follows the visible text box.")]
        public SpawnFlowAnimatorState Talk = new SpawnFlowAnimatorState { Mode = SpawnFlowAnimationMode.None };
        [Tooltip("Play once when Collect Prices sends a positive payment. Departure waits for it to finish.")]
        public SpawnFlowAnimatorState Pay = new SpawnFlowAnimatorState();
        [Tooltip("Play once when Self Eject launches the visitor. Takes priority over the other animations.")]
        public SpawnFlowAnimatorState Death = new SpawnFlowAnimatorState();
        [Header("Playback")]
        [Tooltip("Seconds to blend between Animator states. Zero switches at once. Death always starts at once.")]
        [Range(0f, 0.5f)]
        public float BlendDuration;
        [Tooltip("Match the Walk state's speed multiplier to the visitor's movement.")]
        public bool SynchronizeWalk;
        [Tooltip("Walk speed in metres per second at the prefab's original size. Lower values make the feet move faster.")]
        [Range(0.1f, 5f)]
        public float WalkReferenceSpeed = 1.3f;

        #endregion

        #region Properties

        /// <summary>True when at least one role uses a selected animation.</summary>
        internal bool Enabled => Walk is { Selected: true } || Idle is { Selected: true }
            || Talk is { Selected: true } || Pay is { Selected: true } || Death is { Selected: true };

        /// <summary>True when at least one role uses an Animator state.</summary>
        internal bool UsesAnimator => Walk is { ControllerSelected: true } || Idle is { ControllerSelected: true }
            || Talk is { ControllerSelected: true } || Pay is { ControllerSelected: true } || Death is { ControllerSelected: true };

        /// <summary>True when at least one role has transform tracks to bind.</summary>
        internal bool UsesTransforms => Walk is { Mode: SpawnFlowAnimationMode.TransformKeyframes }
            || Idle is { Mode: SpawnFlowAnimationMode.TransformKeyframes } || Pay is { Mode: SpawnFlowAnimationMode.TransformKeyframes }
            || Death is { Mode: SpawnFlowAnimationMode.TransformKeyframes } || Talk is { Mode: SpawnFlowAnimationMode.TransformKeyframes };

        #endregion

        #region Methods
        #region Validation

        /// <summary>Checks the active animation modes and the cards needed to trigger them.</summary>
        /// <param name="prefab">Visitor prefab that supplies the Animator, transforms and cards.</param>
        /// <param name="warning">First missing dependency or invalid animation.</param>
        /// <returns>True if each used role can run.</returns>
        public bool TryValidate(GameObject prefab, out string warning)
        {
            // Check tracks for their own mode before validating the shared Animator.
            if (!ValidRole(Walk, prefab, true, out warning) || !ValidRole(Idle, prefab, true, out warning)
                || !ValidRole(Talk, prefab, true, out warning)
                || !ValidRole(Pay, prefab, false, out warning) || !ValidRole(Death, prefab, false, out warning))
                return false;
            if (!Enabled)
                return true;
            warning = "Set Blend Duration from 0 to 0.5 seconds and Walk Reference Speed from 0.1 to 5 metres per second.";
            if (UsesAnimator && (!float.IsFinite(BlendDuration) || BlendDuration < 0f || BlendDuration > 0.5f)
                || Walk is { ControllerSelected: true } && SynchronizeWalk
                && (!float.IsFinite(WalkReferenceSpeed) || WalkReferenceSpeed < 0.1f || WalkReferenceSpeed > 5f))
                return false;
            warning = "Match Walk Speed needs a Walk state with a float Speed Multiplier. Pick the state again if the controller changes.";
            if (Walk is { ControllerSelected: true } && SynchronizeWalk
                && (Walk.Clip == null || string.IsNullOrWhiteSpace(Walk.SpeedParameter)))
                return false;
            if (UsesAnimator && !ValidAnimator(prefab, out warning))
                return false;
            // Talk, payment and departure effects each need a matching card on the visitor.
            warning = "Talk needs an enabled Dialogue on the visitor prefab.";
            if (Talk is { Selected: true } && !SupportsTalk(prefab))
                return false;
            warning = "Pay requires Modify By Contact with consumption and Collect Prices on this prefab.";
            if (Pay is { Selected: true } && !SupportsPay(prefab))
                return false;
            warning = "Death requires an enabled Self Eject interaction on this prefab.";
            if (Death is { Selected: true } && !SupportsDeath(prefab))
                return false;
            warning = string.Empty;
            return true;
        }

        /// <summary>Checks that the Animator belongs to the visitor and its selected clips fit their roles.</summary>
        /// <param name="prefab">Visitor prefab that owns the Animator.</param>
        /// <param name="warning">First invalid state, clip or Animator reference.</param>
        /// <returns>True if the Animator has the required clips and loop modes.</returns>
        private bool ValidAnimator(GameObject prefab, out string warning)
        {
            warning = "Select an enabled Animator with a controller on this prefab.";
            if (Target == null || prefab == null || !Target.enabled || !Target.transform.IsChildOf(prefab.transform)
                || Target.runtimeAnimatorController == null)
                return false;
            for (Transform branch = Target.transform; branch != null; branch = branch.parent)
                if (!branch.gameObject.activeSelf)
                    return false;
            warning = "Select controller states with clips for the configured animation roles.";
            // Read the controller's effective clips once, including any overrides.
            AnimationClip[] clips = Target.runtimeAnimatorController.animationClips;
            if (!Valid(Walk, clips) || !Valid(Idle, clips) || !Valid(Talk, clips) || !Valid(Pay, clips) || !Valid(Death, clips))
                return false;
            warning = "Walk, Idle and Talk need looping clips. Pay and Death need non-looping clips.";
            if (Walk is { ControllerSelected: true } && !Walk.Clip.isLooping || Idle is { ControllerSelected: true } && !Idle.Clip.isLooping
                || Talk is { ControllerSelected: true } && !Talk.Clip.isLooping
                || Pay is { ControllerSelected: true } && Pay.Clip.isLooping || Death is { ControllerSelected: true } && Death.Clip.isLooping)
                return false;
            warning = string.Empty;
            return true;
        }

        /// <summary>Checks the track list if this role uses Transform Keyframes.</summary>
        /// <param name="state">Optional animation role.</param>
        /// <param name="prefab">Hierarchy supplying transform targets.</param>
        /// <param name="looping">True if the role repeats.</param>
        /// <param name="warning">First invalid mode or track.</param>
        /// <returns>True if the role is unused or its selected mode has usable settings.</returns>
        private static bool ValidRole(SpawnFlowAnimatorState state, GameObject prefab, bool looping, out string warning)
        {
            warning = string.Empty;
            if (state == null)
                return true;
            switch (state.Mode)
            {
                case SpawnFlowAnimationMode.Animator:
                case SpawnFlowAnimationMode.None:
                    return true;
                case SpawnFlowAnimationMode.TransformKeyframes:
                    return SpawnFlowTransformTrack.TryValidate(state.Tracks, prefab, looping, out warning);
                default:
                    warning = "Choose a supported character animation mode.";
                    return false;
            }
        }

        /// <summary>Checks a chosen state against the clips from the current controller.</summary>
        /// <param name="state">Optional role selection.</param>
        /// <param name="clips">Clips available to the Animator.</param>
        /// <returns>True if no state is selected or the state has a usable clip in the controller.</returns>
        private static bool Valid(SpawnFlowAnimatorState state, AnimationClip[] clips)
        {
            return state is not { ControllerSelected: true } || state.Clip != null && state.Clip.length > 0f
                && !string.IsNullOrWhiteSpace(state.Path) && state.Layer >= 0
                && Array.IndexOf(clips, state.Clip) >= 0;
        }

        /// <summary>Checks whether the visitor can start the Talk role.</summary>
        /// <param name="prefab">Visitor prefab to check.</param>
        /// <returns>True if the prefab has an enabled Dialogue card.</returns>
        public static bool SupportsTalk(GameObject prefab)
        {
            if (prefab != null)
                foreach (ObjectDialogue dialogue in prefab.GetComponentsInChildren<ObjectDialogue>(true))
                    if (dialogue.enabled)
                        return true;
            return false;
        }

        /// <summary>Checks whether the visitor can trigger the Pay role.</summary>
        /// <param name="prefab">Visitor prefab to check.</param>
        /// <returns>True if an enabled Contact Modification can consume items and collect their price.</returns>
        public static bool SupportsPay(GameObject prefab)
        {
            if (prefab != null)
                foreach (ObjectContactModifier contact in prefab.GetComponentsInChildren<ObjectContactModifier>(true))
                    if (contact.enabled && contact.Settings is { ConsumesAny: true, Price: { CollectPrice: true } })
                        return true;
            return false;
        }

        /// <summary>Checks whether a Self Eject card can trigger the Death role.</summary>
        /// <param name="prefab">Visitor prefab to check.</param>
        /// <returns>True if the prefab has an enabled Self Eject card in Impulse mode.</returns>
        public static bool SupportsDeath(GameObject prefab)
        {
            if (prefab != null)
                foreach (ObjectEject eject in prefab.GetComponentsInChildren<ObjectEject>(true))
                    if (eject.enabled && eject.Settings is { SelfEject: true, Behavior: EjectBehavior.Impulse })
                        return true;
            return false;
        }

        #endregion
        #endregion
    }

    /// <summary>Stores the selected Animator state or transform tracks for one role.</summary>
    [Serializable]
    public sealed class SpawnFlowAnimatorState
    {
        #region Fields

        [Header("Playback Mode")]
        [Tooltip("Play an Animator state, move the root or children with keyframes, or leave this role off.")]
        public SpawnFlowAnimationMode Mode;
        [Tooltip("Move several parts together. Idle, Walk and Talk loop. End at their starting pose for a smooth repeat.")]
        public SpawnFlowTransformTrack[] Tracks = Array.Empty<SpawnFlowTransformTrack>();
        [Header("Controller State")]
        [Tooltip("Full path to the selected Animator state, including its layer.")]
        public string Path = string.Empty;
        [Tooltip("Clip the selected state will play, including any controller override.")]
        public AnimationClip Clip;
        [Tooltip("Index of the Animator layer that contains this state.")]
        [Range(0, 31)]
        public int Layer;
        [Tooltip("Float speed parameter used by Match Walk Speed.")]
        public string SpeedParameter = string.Empty;

        #endregion

        #region Properties

        /// <summary>True when the role uses tracks or has an Animator state to check.</summary>
        internal bool Selected => Mode == SpawnFlowAnimationMode.TransformKeyframes || ControllerSelected;

        /// <summary>True when Animator mode has a state path or clip saved.</summary>
        internal bool ControllerSelected => Mode == SpawnFlowAnimationMode.Animator && (Clip != null || !string.IsNullOrWhiteSpace(Path));

        #endregion
    }
}
