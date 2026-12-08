using CatOnASkateboard.AudioStudio;
using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Selects the Ingredient label used by a released object's collision event.</summary>
    public enum CollisionSoundIngredient { Bread, Crunchy, Full }

    /// <summary>Selects the reference frame used by the held object's offset and rotation.</summary>
    public enum CarrySpace { Camera, Player }

    /// <summary>Configures targeting and the pose followed by one carried rigidbody.</summary>
    [Serializable]
    public sealed class GrabSettings
    {
        #region Fields

        [Header("Detection")]
        [Tooltip("Measure grab range from the Observer's flagged player, in metres.")]
        [Range(0.1f, 20f)]
        public float Distance = 3f;
        [Tooltip("Choose proximity to the view centre or an exact cursor hit on the object's colliders.")]
        public HoverTargetMode TargetMode;
        [Tooltip("Require the view-centre or cursor ray to hit a non-trigger collider on this object. Trigger volumes and nearby anchors cannot activate it; triggers in front of a solid hit are ignored.")]
        public bool SolidHitOnly;
        [Tooltip("Allowed distance from view centre as a fraction of viewport height.")]
        [Range(0.001f, 1f)]
        public float CenterRadius = 0.15f;
        [Tooltip("Local point used for grab range and view-centre targeting.")]
        public Vector3 TargetOffset;
        [Tooltip("Solid layers that prevent grabbing through walls. The player and this object are excluded.")]
        public LayerMask ObstacleMask = ~0;

        [Header("Item Value")]
        [Tooltip("Whole units represented by this one physical object in recipes and consumption requirements. Does not duplicate geometry or multiply mass.")]
        public int Units = 1;

        [Header("Carry Pose")]
        [Tooltip("Reference frame followed while carrying. Camera follows aim; Player follows the flagged root.")]
        public CarrySpace Space;
        [Tooltip("Carry position in metres along the reference frame's right, up and forward axes.")]
        public Vector3 Offset = new Vector3(0.35f, -0.2f, 1.5f);
        [Tooltip("Euler rotation in degrees relative to the selected carry frame.")]
        public Vector3 Rotation;
        [Tooltip("Place immediately at a clear carry pose without sweeping through obstacles around the original object. The destination and subsequent carry motion still respect world collisions.")]
        public bool Instant;
        [Tooltip("Seconds spent easing from the pickup pose to the moving carry pose.")]
        [Range(0.01f, 3f)]
        public float TransitionDuration = 0.2f;
        [Tooltip("Use dynamic physics during a non-instant pickup. Player collisions stay ignored; blocked pickups cancel after the time margin.")]
        public bool PhysicalPickup = true;
        [Tooltip("Maximum extra seconds allowed after Transition Duration to settle at the carry pose before cancelling.")]
        [Range(0.01f, 1f)]
        public float PickupTimeMargin = 0.15f;
        [Tooltip("Maximum pickup velocity in metres per second. Increase for distant pickups with short durations.")]
        [Range(1f, 50f)]
        public float PickupSpeed = 25f;
        [Tooltip("Velocity transfer to other loose Grab objects on impact. Values above one favor the picked object.")]
        [Range(1f, 10f)]
        public float PickupPush = 1.5f;
        [Tooltip("Keep collisions with the world while carrying. A weapon wheel retracts as a unit. The player's colliders are ignored.")]
        public bool WorldCollisions = true;
        [Tooltip("Speed in metres per second for ordinary carry and recovery after a collision.")]
        [Range(0.1f, 50f)]
        public float FollowSpeed = 12f;
        [Tooltip("Response per second for closing the distance left by a collision. Higher values return faster; unobstructed movement stays aligned with the carry frame.")]
        [Range(0.1f, 50f)]
        public float RecoveryResponse = 12f;
        [Tooltip("Rotation speed in degrees per second for ordinary carry with world collisions.")]
        [Range(1f, 1080f)]
        public float RotationSpeed = 360f;
        [Tooltip("Space kept between the held collider and world surfaces, in metres.")]
        [Range(0.001f, 0.1f)]
        public float CollisionPadding = 0.015f;
        [Tooltip("Tilt the object slightly on contact during ordinary carry. A weapon wheel holds its slot angles.")]
        public bool ContactRotation = true;
        [Tooltip("Maximum angular deflection from the carry pose in degrees after an impact.")]
        [Range(0.1f, 60f)]
        public float ContactAngle = 20f;
        [Tooltip("Response per second when entering contact or returning to the carry orientation.")]
        [Range(0.1f, 30f)]
        public float ContactResponse = 8f;
        [Tooltip("Keep existing hover labels eligible for their normal detection while the object is carried.")]
        public bool ShowHover = true;

        [Header("Audio")]
        [Tooltip("Play the pickup cue when this object acquires the carry slot.")]
        public bool PickupSound = true;
        [Tooltip("Collision sound thresholds after the first grab and subsequent release. Requires Drop or Throw.")]
        public ImpactAudioSettings CollisionAudio = new ImpactAudioSettings();
        [Tooltip("Ingredient label in sfx_ingredientcollision for this object. Crunchy preserves the event's default sound.")]
        public CollisionSoundIngredient CollisionIngredient = CollisionSoundIngredient.Crunchy;

        #endregion

        #region Methods

        #region Validation

        /// <summary>Rejects invalid authored values without changing them.</summary>
        /// <param name="warning">Receives the first setting that needs correction.</param>
        /// <returns>True when targeting and the carry pose are usable.</returns>
        public bool TryValidate(out string warning)
        {
            // Check only settings used by the selected modes.
            warning = string.Empty;
            if (CollisionAudio == null || !CollisionAudio.IsValid() || CollisionAudio.Enabled
                && CollisionIngredient is < CollisionSoundIngredient.Bread or > CollisionSoundIngredient.Full)
            {
                warning = "Collision audio needs a supported ingredient and finite nonnegative thresholds.";
                return false;
            }
            if (Units <= 0)
                warning = "Grab Units must be a positive whole number.";
            else if (!InteractionValues.Positive(Distance) || TargetMode == HoverTargetMode.ViewCenter && !SolidHitOnly && !InteractionValues.Finite(TargetOffset)
                || !InteractionValues.Finite(Offset) || !InteractionValues.Finite(Rotation))
                warning = "Grab needs a positive finite distance and finite position/rotation values.";
            else if (TargetMode is not (HoverTargetMode.ViewCenter or HoverTargetMode.Cursor or HoverTargetMode.CenterCollider)
                || Space is not (CarrySpace.Camera or CarrySpace.Player))
                warning = "Choose a supported grab target mode and carry space.";
            else if (!SolidHitOnly && TargetMode == HoverTargetMode.ViewCenter && (!InteractionValues.Positive(CenterRadius) || CenterRadius > 1f))
                warning = "Grab Center Radius must be greater than zero and at most one.";
            else if (!Instant && !InteractionValues.Positive(TransitionDuration))
                warning = "Grab Transition Duration must be positive and finite.";
            else if (!Instant && PhysicalPickup && (!InteractionValues.Positive(PickupTimeMargin)
                || !InteractionValues.Positive(PickupSpeed) || !InteractionValues.Positive(PickupPush)))
                warning = "Physical pickup needs positive finite time margin, speed and push strength.";
            else if (WorldCollisions && (!InteractionValues.Positive(FollowSpeed) || !InteractionValues.Positive(RecoveryResponse) || !InteractionValues.Positive(RotationSpeed)
                || RotationSpeed > 1080f || !InteractionValues.Positive(CollisionPadding)))
                warning = "Grab needs positive finite follow speed, recovery response and clearance, with rotation speed in (0, 1080] degrees per second.";
            else if (WorldCollisions && ContactRotation && (!InteractionValues.Positive(ContactAngle) || ContactAngle > 60f
                || !InteractionValues.Positive(ContactResponse)))
                warning = "Contact rotation needs an angle in (0, 60] degrees and a positive finite response.";
            return warning.Length == 0;
        }

        #endregion

        #endregion
    }
}
