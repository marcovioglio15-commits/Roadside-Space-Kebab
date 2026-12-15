using System;
using CatOnASkateboard.PlayerStudio;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Chooses poses relative to the visitor's spawn point or in world space.</summary>
    public enum SpawnFlowSpace { Relative, World }

    /// <summary>Chooses how the visitor moves between and through keyframes.</summary>
    public enum SpawnFlowInterpolation { EaseInOut, Linear, Continuous }

    /// <summary>Sets the visitor prefab, movement and conditions for one visit.</summary>
    [Serializable]
    public sealed class SpawnFlowStep
    {
        #region Fields

        [Header("Spawn Step")]
        [Tooltip("Name shown for this visit step in the editor.")]
        public string Name = "Spawn";
        [Tooltip("Active visitor prefab to spawn.")]
        public GameObject Prefab;
        [Tooltip("Cards that can finish the visit. One dialogue can supply several step conditions.")]
        public ObjectInteraction[] Completions = Array.Empty<ObjectInteraction>();
        [Tooltip("Optional step to watch for each dialogue. Leave it empty to wait for the whole card.")]
        [HideInInspector]
        public DialogueStepReference[] CompletionSteps = Array.Empty<DialogueStepReference>();
        [Tooltip("Wait for every condition. Turn off to depart after the first match.")]
        public bool RequireAll = true;
        [Tooltip("Start a dialogue on arrival without waiting for input, reach or sight.")]
        public bool ArrivalDialogueEnabled;
        [Tooltip("Dialogue to start once after walk-in. The player still uses its advance button for pages.")]
        public ObjectDialogue ArrivalDialogue;
        [Tooltip("Play the arrival sound after Walk In, or at spawn when Walk In is off.")]
        public bool NewCustomerSound = true;
        [Tooltip("Higher weights make this visit more likely in Weighted Random. Zero skips it.")]
        [Range(0f, 10f)]
        public float Weight = 1f;
        [Tooltip("Game seconds to wait before spawning this visitor.")]
        [Range(0f, 120f)]
        public float Delay;
        [Tooltip("Spawn point relative to the Day Flow manager.")]
        public Vector3 Position;
        [Tooltip("Spawn angles in degrees relative to the Day Flow manager.")]
        public Vector3 Rotation;
        [Tooltip("Arrival path played before the visitor's interactions become available.")]
        public SpawnFlowAnimation WalkIn = new SpawnFlowAnimation();
        [Tooltip("Departure path after the visit is complete and before the visitor despawns.")]
        public SpawnFlowAnimation WalkOut = new SpawnFlowAnimation();
        [Tooltip("Animator states or transform tracks for walking, waiting, payment and Self Eject.")]
        public SpawnFlowAnimatorSettings CharacterAnimation = new SpawnFlowAnimatorSettings();

        #endregion

        #region Methods
        #region Validation

        /// <summary>Gets the dialogue step saved for one completion card.</summary>
        /// <param name="index">Position of the card in the completion list.</param>
        /// <returns>Saved step, or null to wait for the whole card.</returns>
        internal DialogueStepReference CompletionAt(int index)
        {
            return CompletionSteps != null && index >= 0 && index < CompletionSteps.Length ? CompletionSteps[index] : null;
        }

        /// <summary>Checks the visitor prefab, its completion conditions and paths.</summary>
        /// <param name="warning">First missing card or invalid visit setting.</param>
        /// <returns>True if the step can run and finish on its own visitor.</returns>
        public bool TryValidate(out string warning)
        {
            warning = "Select an active prefab with positive scale and an enabled completion interaction belonging to it.";
            if (!SpawnManagementSettings.Prefab(Prefab) || !Prefab.activeSelf || !PlayerToolPose.Read(Prefab.transform).IsValid()
                || Completions == null || Completions.Length == 0)
                return false;
            for (int index = 0; index < Completions.Length; index++)
            {
                warning = "Choose an enabled completion card on the visitor prefab.";
                ObjectInteraction completion = Completions[index];
                if (completion == null || !completion.enabled || !completion.transform.IsChildOf(Prefab.transform)
                    || completion is ObjectSpawnManager)
                    return false;
                // Allow several different checkpoints on the same dialogue, once each.
                DialogueStepReference checkpoint = CompletionAt(index);
                for (int previous = 0; previous < index; previous++)
                {
                    if (Completions[previous] != completion)
                        continue;
                    DialogueStepReference earlier = CompletionAt(previous);
                    if ((earlier?.Block ?? string.Empty) == (checkpoint?.Block ?? string.Empty)
                        && (earlier?.Entry ?? string.Empty) == (checkpoint?.Entry ?? string.Empty))
                    {
                        warning = "Choose distinct interaction or Dialogue checkpoint requirements.";
                        return false;
                    }
                }
                if (checkpoint != null && !checkpoint.TryValidate(completion, out warning))
                    return false;
                for (Transform branch = completion.transform; branch != null; branch = branch.parent)
                    if (!branch.gameObject.activeSelf)
                    {
                        warning = "Choose a completion card on an active branch of the visitor prefab.";
                        return false;
                    }
            }
            // The visitor must own the dialogue it starts on arrival.
            if (ArrivalDialogueEnabled && (ArrivalDialogue == null || !ArrivalDialogue.enabled
                || !ArrivalDialogue.transform.IsChildOf(Prefab.transform)))
            {
                warning = "Choose an enabled arrival dialogue on the selected prefab.";
                return false;
            }
            warning = "Use a finite spawn pose, with delay and weight of 0 or more.";
            if (!InteractionValues.Finite(Position) || !InteractionValues.Finite(Rotation)
                || !SpawnFlowPlan.Duration(Delay) || !SpawnFlowPlan.Duration(Weight))
                return false;
            warning = "Both animation settings must be present.";
            return WalkIn != null && WalkOut != null && WalkIn.TryValidate(out warning) && WalkOut.TryValidate(out warning)
                && (CharacterAnimation == null || CharacterAnimation.TryValidate(Prefab, out warning));
        }

        #endregion
        #endregion
    }

    /// <summary>Stores the ordered poses for a visitor's path or character track.</summary>
    [Serializable]
    public sealed class SpawnFlowAnimation
    {
        #region Fields

        [Header("Walk Path")]
        [Tooltip("Play this list of keyframes when the path or track starts.")]
        public bool Enabled;
        [Tooltip("World uses scene coordinates. Relative uses positions and angles offset from the spawn pose, with scale multipliers.")]
        public SpawnFlowSpace Space;
        [Tooltip("Ease In Out slows at each pose. Linear moves at a steady speed for each segment. Continuous joins moves and still stops for waits and turns in place.")]
        public SpawnFlowInterpolation Interpolation;
        [Tooltip("Poses in play order. A first pose with zero duration sets the starting point immediately after its delay.")]
        public SpawnFlowKeyframe[] Keyframes = Array.Empty<SpawnFlowKeyframe>();

        #endregion

        #region Methods
        #region Validation

        /// <summary>Checks the path mode and the pose and timing of each keyframe.</summary>
        /// <param name="warning">Message shown when an enabled path is invalid.</param>
        /// <returns>True if the path is disabled or every keyframe can play.</returns>
        public bool TryValidate(out string warning)
        {
            warning = string.Empty;
            if (!Enabled)
                return true;
            warning = "Add keyframes with finite poses, positive scale and times of 0 or more.";
            if (Keyframes == null || Keyframes.Length == 0 || Space is not (SpawnFlowSpace.Relative or SpawnFlowSpace.World)
                || Interpolation is not (SpawnFlowInterpolation.EaseInOut or SpawnFlowInterpolation.Linear or SpawnFlowInterpolation.Continuous))
                return false;
            foreach (SpawnFlowKeyframe frame in Keyframes)
                if (frame == null || !frame.Pose.IsValid() || !SpawnFlowPlan.Duration(frame.Duration)
                    || !SpawnFlowPlan.Duration(frame.Delay) || !TransformRotation.IsValid(frame.Direction))
                    return false;
            warning = string.Empty;
            return true;
        }

        #endregion
        #endregion
    }

    /// <summary>Sets one destination, the wait before moving and the time to reach it.</summary>
    [Serializable]
    public sealed class SpawnFlowKeyframe
    {
        #region Fields

        [Header("Keyframe")]
        [Tooltip("Target pose in the path's space. World scale is absolute. Relative multiplies the starting scale.")]
        public PlayerToolPose Pose = PlayerToolPose.Identity;
        [Tooltip("Game seconds to wait at the previous pose before moving.")]
        [Range(0f, 120f)]
        public float Delay;
        [Tooltip("Game seconds to reach this pose. Zero moves there at once.")]
        [Range(0f, 120f)]
        public float Duration = 1f;
        [Tooltip("Choose the shortest turn, a rotation direction or extra turns set by the angles.")]
        public TransformRotationDirection Direction = TransformRotationDirection.Shortest;

        #endregion
    }
}
