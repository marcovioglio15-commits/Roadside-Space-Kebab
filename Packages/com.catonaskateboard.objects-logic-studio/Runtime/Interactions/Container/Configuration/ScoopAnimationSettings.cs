using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Chooses whether scoop poses use their own reference or follow the previous pose.</summary>
    public enum ScoopAnimationMode { ReferencePoses, RelativeChain }
    /// <summary>Reference used by an independent scoop keyframe.</summary>
    public enum ScoopPoseSpace { Dispenser, Initial, Carry }
    /// <summary>Interpolation applied during one scoop segment.</summary>
    public enum ScoopEasing { Linear, Smooth }

    /// <summary>Sets one scoop pose and the time it takes to reach it.</summary>
    [Serializable]
    public sealed class ScoopKeyframe
    {
        #region Fields

        [Header("Keyframe")]
        [Tooltip("Key used to keep the fill step linked when you reorder the sequence.")]
        [HideInInspector]
        public string Id = string.Empty;
        [Tooltip("Name shown in the sequence and fill step menu.")]
        public string Name = "Scoop";
        [Tooltip("Reference used in Reference Poses mode.")]
        public ScoopPoseSpace Space;
        [Tooltip("Offset from the chosen reference. In a chain, it follows the previous pose.")]
        public Vector3 Position;
        [Tooltip("Turn toward the new rotation. Leave off to keep the previous rotation.")]
        public bool Rotate;
        [Tooltip("Rotation in degrees relative to the reference or previous pose.")]
        public Vector3 Rotation;
        [Tooltip("Seconds to reach this pose. Pausing stops the movement.")]
        [Range(0.01f, 10f)]
        public float Duration = 0.3f;
        [Tooltip("Move at a steady rate or ease in and out.")]
        public ScoopEasing Easing = ScoopEasing.Smooth;
        [Tooltip("Change the scale of the selected visual child during this move.")]
        public bool Resize;
        [Tooltip("Target local scale for the optional visual branch.")]
        public Vector3 Scale = Vector3.one;

        #endregion

        #region Methods

        #region Validation

        /// <summary>Checks the pose and timing used by this movement segment.</summary>
        /// <param name="referencePose">Whether the segment uses an independent pose reference.</param>
        /// <returns>True when the enabled settings are valid.</returns>
        internal bool IsValid(bool referencePose)
        {
            // Check rotation and scale only when this keyframe uses them.
            return !string.IsNullOrEmpty(Id) && !string.IsNullOrWhiteSpace(Name) && InteractionValues.Positive(Duration)
                && InteractionValues.Finite(Position) && (!Rotate || InteractionValues.Finite(Rotation))
                && (!Resize || InteractionValues.Finite(Scale) && Scale.x > 0f && Scale.y > 0f && Scale.z > 0f)
                && Easing is ScoopEasing.Linear or ScoopEasing.Smooth
                && (!referencePose || Space is ScoopPoseSpace.Dispenser or ScoopPoseSpace.Initial or ScoopPoseSpace.Carry);
        }

        #endregion

        #endregion
    }

    /// <summary>Sets the scoop sequence and the point where it adds portions to the container.</summary>
    [Serializable]
    public sealed class ScoopAnimationSettings
    {
        #region Fields

        [Header("Scoop Animation")]
        [Tooltip("Move the held container through the scoop poses before resuming Grab.")]
        public bool Enabled;
        [Tooltip("Pick a reference for each pose or start at the dispenser and chain the remaining offsets.")]
        public ScoopAnimationMode Mode;
        [Tooltip("First pose in Relative Chain. Contact Magnet starts from the selected portion.")]
        public ScoopKeyframe Approach = new ScoopKeyframe { Id = "dispenser-approach", Name = "Dispenser Approach" };
        [Tooltip("Poses to reach in order. Each duration starts at the previous pose.")]
        public ScoopKeyframe[] Keyframes = Array.Empty<ScoopKeyframe>();
        [Tooltip("Add the portions after this keyframe. Leave empty to use the last keyframe before the return.")]
        [HideInInspector]
        public string FillAfter = string.Empty;
        [Tooltip("Ease back to the player's current carry pose. Turn off to resume Grab as soon as the sequence ends.")]
        public bool ReturnToStart = true;
        [Tooltip("Seconds to move back to the carry pose.")]
        [Range(0.01f, 10f)]
        public float ReturnDuration = 0.3f;
        [Tooltip("Extra seconds to reach a blocked pose. Cancel the remaining movement if the time runs out.")]
        [Range(0.05f, 10f)]
        public float ObstacleMargin = 1f;
        [Tooltip("Visual child that keyframes can resize. Choose a branch without colliders or rigidbodies.")]
        [HideInInspector]
        public string VisualPath = string.Empty;

        #endregion

        #region Methods

        #region Validation

        /// <summary>Checks the enabled sequence and the keyframe chosen for filling.</summary>
        /// <param name="warning">Receives a problem with the sequence or fill step.</param>
        /// <returns>True when the animation is off or its settings pass.</returns>
        public bool TryValidate(out string warning)
        {
            warning = string.Empty;
            if (!Enabled)
                return true;
            // A chain needs its approach. Reference Poses needs at least one keyframe.
            warning = "Choose a scoop mode and add its required poses with valid settings and positive durations.";
            if (Keyframes == null || Mode is not (ScoopAnimationMode.ReferencePoses or ScoopAnimationMode.RelativeChain)
                || Mode == ScoopAnimationMode.ReferencePoses && Keyframes.Length == 0
                || Mode == ScoopAnimationMode.RelativeChain && (Approach == null || !Approach.IsValid(false))
                || !InteractionValues.Positive(ObstacleMargin) || ReturnToStart && !InteractionValues.Positive(ReturnDuration))
                return false;
            // Require unique IDs so the chosen fill step resolves to one pose.
            bool found = string.IsNullOrEmpty(FillAfter) || Mode == ScoopAnimationMode.RelativeChain && FillAfter == Approach.Id;
            for (int index = 0; index < Keyframes.Length; index++)
            {
                ScoopKeyframe frame = Keyframes[index];
                if (frame == null || !frame.IsValid(Mode == ScoopAnimationMode.ReferencePoses)
                    || Mode == ScoopAnimationMode.RelativeChain && frame.Id == Approach.Id)
                    return false;
                found |= frame.Id == FillAfter;
                for (int previous = 0; previous < index; previous++)
                    if (Keyframes[previous].Id == frame.Id)
                        return false;
            }
            warning = found ? string.Empty : "Select an existing Apply Fill After keyframe.";
            return found;
        }

        #endregion

        #endregion
    }
}
