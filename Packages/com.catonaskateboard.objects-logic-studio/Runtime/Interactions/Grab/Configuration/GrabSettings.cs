using CatOnASkateboard.AudioStudio;
using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Chooses the ingredient sound sent to FMOD after Drop or Throw.</summary>
    public enum CollisionSoundIngredient { Bread, Crunchy, Full }

    /// <summary>Chooses whether carry position and rotation follow the camera or player root.</summary>
    public enum CarrySpace { Camera, Player }

    /// <summary>Sets how the player picks up, holds and moves this object.</summary>
    [Serializable]
    public sealed class GrabSettings
    {
        #region Fields

        [Header("Detection")]
        [Tooltip("Farthest the player can reach to grab the object, in metres.")]
        [Range(0.1f, 20f)]
        public float Distance = 3f;
        [Tooltip("Choose a zone near the view centre, a ray through the centre, or a ray through the cursor.")]
        public HoverTargetMode TargetMode;
        [Tooltip("Require the aim ray to hit a solid collider to start the grab.")]
        public bool SolidHitOnly;
        [Tooltip("Radius of the grab zone around the view centre, as a fraction of screen height.")]
        [Range(0.001f, 1f)]
        public float CenterRadius = 0.15f;
        [Tooltip("Local point used for range and aim in View Center mode.")]
        public Vector3 TargetOffset;
        [Tooltip("Solid layers that block the reach test between the player and the object.")]
        public LayerMask ObstacleMask = ~0;

        [Header("Item Value")]
        [Tooltip("How many recipe units one object counts for.")]
        [Range(1, 32)]
        public int Units = 1;

        [Header("Carry Pose")]
        [Tooltip("Choose whether the object follows the camera or player root.")]
        public CarrySpace Space;
        [Tooltip("Carry position in metres along the chosen frame's right, up and forward axes.")]
        public Vector3 Offset = new Vector3(0.35f, -0.2f, 1.5f);
        [Tooltip("Carry angles in degrees relative to the camera or player root.")]
        public Vector3 Rotation;
        [Tooltip("Skip the move into the carry pose. Grab still checks that the destination is clear.")]
        public bool Instant;
        [Tooltip("Seconds to move from the starting pose into the carry pose.")]
        [Range(0.01f, 3f)]
        public float TransitionDuration = 0.2f;
        [Tooltip("Use the Rigidbody to move during pickup so solid contacts can push it back.")]
        public bool PhysicalPickup = true;
        [Tooltip("Extra seconds to finish a blocked physical pickup before cancelling.")]
        [Range(0.01f, 1f)]
        public float PickupTimeMargin = 0.15f;
        [Tooltip("Top speed of a physical pickup in metres per second.")]
        [Range(1f, 50f)]
        public float PickupSpeed = 25f;
        [Tooltip("How hard a physical pickup pushes other loose Grab objects out of its way.")]
        [Range(1f, 10f)]
        public float PickupPush = 1.5f;
        [Tooltip("Stop the carry at solid obstacles. Weapons on the wheel pull back together.")]
        public bool WorldCollisions = true;
        [Tooltip("Speed limit in metres per second when following or returning to the carry pose.")]
        [Range(0.1f, 50f)]
        public float FollowSpeed = 12f;
        [Tooltip("How quickly the object catches up once the obstacle clears.")]
        [Range(0.1f, 50f)]
        public float RecoveryResponse = 12f;
        [Tooltip("Rotation speed in degrees per second when carrying with world collisions.")]
        [Range(1f, 1080f)]
        public float RotationSpeed = 360f;
        [Tooltip("Clearance in metres between the held collider and solid surfaces.")]
        [Range(0.001f, 0.1f)]
        public float CollisionPadding = 0.015f;
        [Tooltip("Tilt the held item when it hits an obstacle. Weapon wheel slots keep their angles.")]
        public bool ContactRotation = true;
        [Tooltip("Maximum tilt away from the carry pose, in degrees.")]
        [Range(0.1f, 60f)]
        public float ContactAngle = 20f;
        [Tooltip("How quickly contact tilt builds and settles.")]
        [Range(0.1f, 30f)]
        public float ContactResponse = 8f;
        [Tooltip("Keep showing this object's hover label while it is held.")]
        public bool ShowHover = true;

        [Header("Audio")]
        [Tooltip("Play the pickup sound when Grab starts.")]
        public bool PickupSound = true;
        [Tooltip("Controls impact sounds after an object with Drop or Throw has been picked up.")]
        public ImpactAudioSettings CollisionAudio = new ImpactAudioSettings();
        [Tooltip("Ingredient sound used for later impacts. Crunchy uses the event default.")]
        public CollisionSoundIngredient CollisionIngredient = CollisionSoundIngredient.Crunchy;

        #endregion

        #region Methods

        #region Validation

        /// <summary>Checks the sound, targeting and motion settings used by the selected options.</summary>
        /// <param name="warning">First setting that needs a correction.</param>
        /// <returns>True if the settings can be used to pick up and carry an object.</returns>
        public bool TryValidate(out string warning)
        {
            warning = string.Empty;
            if (CollisionAudio == null || !CollisionAudio.IsValid() || CollisionAudio.Enabled
                && CollisionIngredient is < CollisionSoundIngredient.Bread or > CollisionSoundIngredient.Full)
            {
                warning = "Collision audio needs a supported ingredient and finite nonnegative thresholds.";
                return false;
            }
            // Check the settings used for the reach test and the carry pose.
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
