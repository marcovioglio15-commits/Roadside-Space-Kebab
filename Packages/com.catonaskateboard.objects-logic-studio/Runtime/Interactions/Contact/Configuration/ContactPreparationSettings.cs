using System;
using CatOnASkateboard.PlayerStudio;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Chooses whether a preparation pose uses the owner's pivot or world space.</summary>
    public enum ContactPoseSpace { Owner, World }

    /// <summary>Sets how the contact lines up, waits for input and moves before its effects run.</summary>
    [Serializable]
    public sealed class ContactPreparationSettings
    {
        #region Fields

        [Header("Snap")]
        [Tooltip("Move the contacted item into the snap pose before applying the rule. Its body is kinematic during the move.")]
        public bool Snap;
        [Tooltip("Owner uses the modifying object's pivot. World uses scene coordinates.")]
        public ContactPoseSpace SnapSpace;
        [Tooltip("Destination position in the selected snap space.")]
        public Vector3 Position;
        [Tooltip("Target rotation in degrees in the selected space.")]
        public Vector3 Rotation;
        [Tooltip("Move directly into the snap pose.")]
        public bool Instant = true;
        [Tooltip("Seconds to interpolate the contacted item into its snap pose.")]
        [Range(0.01f, 5f)]
        public float Duration = 0.35f;
        [Tooltip("Wait for the assigned button after alignment before running the rule.")]
        public bool RequireInput;
        [Header("Preparation Animation")]
        [Tooltip("Move an existing transform from State A to State B before applying the modification.")]
        public bool Animate;
        [Tooltip("Move the contacted item. Its physics and Grab are paused until the movement and return finish.")]
        public bool AnimateOther;
        [Tooltip("Child to move. Leave empty for the selected object's root. A dynamic owner needs a visual child.")]
        public string Path = string.Empty;
        [Tooltip("Owner uses the starting pivot of the modifying object. World uses scene coordinates.")]
        public ContactPoseSpace AnimationSpace;
        [Tooltip("Start pose in the selected space. Scale is local to the animated transform.")]
        public PlayerToolPose StateA = PlayerToolPose.Identity;
        [Tooltip("End pose in the selected space. Scale is local to the animated transform.")]
        public PlayerToolPose StateB = PlayerToolPose.Identity;
        [Tooltip("Seconds spent moving from State A to State B.")]
        [Range(0f, 5f)]
        public float AnimationDuration = 0.35f;
        [Tooltip("Direction used to turn each axis on the way to State B.")]
        public TransformRotationDirection ForwardRotation;
        [Tooltip("After the effects finish, return to State A before releasing blocked interactions.")]
        public bool Return;
        [Tooltip("Seconds spent returning to State A after the modification.")]
        [Range(0f, 5f)]
        public float ReturnDuration = 0.35f;
        [Tooltip("Direction used to turn each axis on the way back to State A.")]
        public TransformRotationDirection ReturnRotation;

        #endregion
        #region Properties

        /// <summary>Whether the rule needs control of the contacted item's motion.</summary>
        internal bool HoldsOther => Snap || Animate && AnimateOther;

        #endregion
        #region Methods
        #region Validation

        /// <summary>Checks pose values and timing for the enabled preparation stages.</summary>
        /// <param name="warning">Receives an invalid snap or animation setting.</param>
        /// <returns>True when each enabled stage can run.</returns>
        public bool TryValidate(out string warning)
        {
            // Only a gradual snap needs a duration.
            warning = "Check the snap pose and use a positive duration for gradual movement.";
            if (Snap && (SnapSpace is not (ContactPoseSpace.Owner or ContactPoseSpace.World)
                || !InteractionValues.Finite(Position) || !InteractionValues.Finite(Rotation) || !Instant && !InteractionValues.Positive(Duration)))
                return false;
            warning = "Check the animation poses and rotation directions. Use durations of zero or more.";
            if (Animate && (AnimationSpace is not (ContactPoseSpace.Owner or ContactPoseSpace.World)
                || Path == null || !StateA.IsValid() || !StateB.IsValid() || !float.IsFinite(AnimationDuration) || AnimationDuration < 0f
                || !TransformRotation.IsValid(ForwardRotation) || Return && (!float.IsFinite(ReturnDuration) || ReturnDuration < 0f || !TransformRotation.IsValid(ReturnRotation))))
                return false;
            warning = string.Empty;
            return true;
        }

        /// <summary>Checks that the rule can move the selected Transform.</summary>
        /// <param name="item">Object whose transform or child will move.</param>
        /// <param name="warning">Receives a missing or incompatible transform warning.</param>
        /// <returns>True when animation is disabled or its target can be controlled safely.</returns>
        internal bool ValidateTarget(ObjectItem item, out string warning)
        {
            warning = string.Empty;
            if (!Animate)
                return true;
            // Only the contacted root can temporarily suspend a dynamic body for this motion.
            Transform target = item != null ? PlayerHierarchy.Resolve(item.transform, Path) : null;
            if (target == null || !item.Owns(target) || target.TryGetComponent(out Rigidbody body)
                && !body.isKinematic && (!AnimateOther || target != item.transform))
                warning = "Choose a transform owned by the animated object. Use a visual child for dynamic owner or nested bodies.";
            return warning.Length == 0;
        }

        #endregion
        #endregion
    }
}
