using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Moves a tool visual between slots along a straight or circular path.</summary>
    internal readonly struct PlayerToolSlotTransition
    {
        #region State

        private readonly PlayerToolPose from;
        private readonly PlayerToolPose to;
        private readonly Quaternion startRotation;
        private readonly Quaternion endRotation;
        private readonly Quaternion correction;
        private readonly Vector3 pivot;
        private readonly Vector3 axis;
        private readonly Vector3 radial;
        private readonly float angle;
        private readonly float radius;
        private readonly float startRadius;
        private readonly float startHeight;
        private readonly float endHeight;
        private readonly bool circular;
        private readonly TransformRotationDirection direction;
        private readonly Vector3 rotationDelta;

        #endregion

        #region Methods

        #region Transition

        /// <summary>Saves the poses and calculates the wheel path for one switch.</summary>
        /// <param name="initial">Current child pose.</param>
        /// <param name="destination">Target slot pose.</param>
        /// <param name="settings">Slot layout and movement settings.</param>
        internal PlayerToolSlotTransition(PlayerToolPose initial, PlayerToolPose destination, PlayerToolsPreset settings)
        {
            from = initial;
            to = destination;
            startRotation = Quaternion.Euler(initial.Rotation);
            endRotation = Quaternion.Euler(destination.Rotation);
            direction = settings.SlotRotation;
            rotationDelta = TransformRotation.Delta(initial.Rotation, destination.Rotation, direction);
            circular = settings.Layout == PlayerToolLayout.Cyclic && settings.SlotMotion == PlayerToolSlotMotion.AroundPivot;
            pivot = settings.Pivot;
            axis = settings.Axis.normalized;
            Vector3 startRadial = Vector3.ProjectOnPlane(initial.Position - pivot, axis);
            startRadius = startRadial.magnitude;
            radial = startRadius > 0f ? startRadial / startRadius : Vector3.zero;
            Vector3 targetRadial = Vector3.ProjectOnPlane(destination.Position - pivot, axis);
            radius = targetRadial.magnitude;
            startHeight = Vector3.Dot(initial.Position - pivot, axis);
            endHeight = Vector3.Dot(destination.Position - pivot, axis);
            // Choose the arc in the configured direction before sampling the turn.
            angle = Vector3.SignedAngle(radial, targetRadial, axis);
            if (settings.Clockwise && angle > 0.001f)
                angle -= 360f;
            else if (!settings.Clockwise && angle < -0.001f)
                angle += 360f;
            correction = Quaternion.Inverse(Quaternion.AngleAxis(angle, axis) * startRotation) * endRotation;
        }

        /// <summary>Applies the visual's pose at the current point in the switch.</summary>
        /// <param name="target">Bound visual child.</param>
        /// <param name="amount">Switch progress after easing, from zero to one.</param>
        internal void Apply(Transform target, float amount)
        {
            // Use the exact slot poses at the ends to avoid drift across repeated switches.
            Vector3 position = Vector3.Lerp(from.Position, to.Position, amount);
            Quaternion rotation = direction == TransformRotationDirection.Shortest || amount >= 1f
                ? Quaternion.Slerp(startRotation, endRotation, amount) : Quaternion.Euler(from.Rotation + rotationDelta * amount);
            if (circular && startRadius > 0.001f && amount < 1f)
            {
                // Follow the wheel while blending the radius, height, and remaining rotation.
                Quaternion turn = Quaternion.AngleAxis(angle * amount, axis);
                position = pivot + turn * radial * Mathf.Lerp(startRadius, radius, amount)
                    + axis * Mathf.Lerp(startHeight, endHeight, amount);
                rotation = turn * startRotation * Quaternion.Slerp(Quaternion.identity, correction, amount);
            }
            target.SetLocalPositionAndRotation(position, rotation);
            target.localScale = Vector3.Lerp(from.Scale, to.Scale, amount);
        }

        #endregion

        #endregion
    }
}
