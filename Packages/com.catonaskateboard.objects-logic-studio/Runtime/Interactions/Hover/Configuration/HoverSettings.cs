using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Chooses an anchor near the reticle, a mouse hit or a reticle hit.</summary>
    public enum HoverTargetMode
    {
        ViewCenter,
        Cursor,
        CenterCollider
    }

    /// <summary>Chooses whether the Hover label appears at once or pops up.</summary>
    public enum HoverAppearance
    {
        Instant,
        PopUp
    }

    /// <summary>Sets how the observer finds this Hover target and where its label goes.</summary>
    [Serializable]
    public sealed class HoverSettings
    {
        #region Serialized Fields

        [Header("Detection")]
        [Tooltip("View Center checks an anchor near the reticle. Cursor checks a collider under the mouse. Center Collider checks a collider at the reticle.")]
        [SerializeField]
        private HoverTargetMode targetMode;

        [Tooltip("Maximum reach in metres from the player root to the anchor or hit surface.")]
        [SerializeField]
        [Range(0.1f, 20f)]
        private float playerDistance = 3f;

        [Tooltip("Radius around the reticle as a share of viewport height. 0.08 is 8%.")]
        [SerializeField]
        [Range(0f, 1f)]
        private float centerRadius = 0.08f;

        [Tooltip("Seconds between aim checks. Zero checks every frame. Label motion still updates every visible frame.")]
        [SerializeField]
        [Range(0f, 0.5f)]
        private float queryInterval = 0.05f;

        [Tooltip("Seconds to keep the label after a brief aim miss. Helps stop flicker along edges.")]
        [SerializeField]
        [Range(0f, 1f)]
        private float releaseDelay = 0.08f;

        [Header("Suspension")]
        [Tooltip("Hide this label while the object is held, even when Grab allows hover.")]
        [SerializeField]
        private bool suspendCarried;

        [Tooltip("Hide this label while the object moves faster than Speed Threshold.")]
        [SerializeField]
        private bool suspendMoving;

        [Tooltip("Hide above this speed in metres per second. Show again below 85% of that speed.")]
        [SerializeField]
        [Range(0.01f, 10f)]
        private float speedThreshold = 0.5f;

        [Tooltip("Solid collider layers that can block sight to the target.")]
        [SerializeField]
        private LayerMask obstacleMask = Physics.DefaultRaycastLayers;

        [Header("Placement")]
        [Tooltip("Keep the label near the reticle. Show and hide animations change only its size.")]
        [SerializeField]
        private bool fixedHud;

        [Tooltip("Offset in the anchor's local space. Uses the object root if no anchor is set.")]
        [SerializeField]
        private Vector3 anchorOffset;

        [Tooltip("Moves the label from the anchor along world axes, in metres.")]
        [SerializeField]
        private Vector3 worldOffset = new Vector3(0f, 0.25f, 0f);

        [Tooltip("Offset from the projected label or Fixed HUD centre. Pixels are relative to a 1080-pixel viewport.")]
        [SerializeField]
        private Vector2 screenOffset = new Vector2(0f, 35f);

        [Tooltip("Seconds to smooth the moving label anchor. Zero follows its position directly.")]
        [SerializeField]
        [Range(0f, 1f)]
        private float followSmoothing = 0.035f;

        [Header("Appearance")]
        [Tooltip("Instant shows the label at once. Pop Up grows it and can move it out from the anchor.")]
        [SerializeField]
        private HoverAppearance appearance = HoverAppearance.PopUp;

        [Tooltip("Seconds for the pop-up to reach its final pose, in unscaled time.")]
        [SerializeField]
        [Range(0.01f, 2f)]
        private float duration = 0.18f;

        [Tooltip("Starting label scale from 0 to 1. One is full size.")]
        [SerializeField]
        [Range(0f, 1f)]
        private float startScale = 0.2f;

        [Tooltip("Shrink the label when Hover ends. A new hit can reverse the exit before it finishes.")]
        [SerializeField]
        private bool popIn;

        [Tooltip("Seconds for the exit animation, in unscaled time.")]
        [SerializeField]
        [Range(0.01f, 2f)]
        private float exitDuration = 0.16f;

        #endregion

        #region Properties

        /// <summary>Method the observer uses to aim at this label.</summary>
        public HoverTargetMode TargetMode => targetMode;
        /// <summary>Maximum player-to-target distance in metres.</summary>
        public float PlayerDistance => playerDistance;
        /// <summary>Allowed distance from the reticle as a share of viewport height.</summary>
        public float CenterRadius => centerRadius;
        /// <summary>Minimum time between visibility queries.</summary>
        public float QueryInterval => queryInterval;
        /// <summary>How long a brief aim miss can keep the label.</summary>
        public float ReleaseDelay => releaseDelay;
        /// <summary>Hides this label during carry even if Grab allows it.</summary>
        public bool SuspendCarried => suspendCarried;
        /// <summary>Hides this label when the object moves too fast.</summary>
        public bool SuspendMoving => suspendMoving;
        /// <summary>Speed above which detection is suspended.</summary>
        public float SpeedThreshold => speedThreshold;
        /// <summary>Smoothing time for the label's world anchor.</summary>
        public float FollowSmoothing => followSmoothing;
        /// <summary>Allows a closing animation when hover ends.</summary>
        public bool PopIn => popIn;
        /// <summary>Exit length in unscaled seconds.</summary>
        public float ExitDuration => exitDuration;
        /// <summary>Layers included in obstruction queries.</summary>
        public int ObstacleMask => obstacleMask;
        /// <summary>Offset from the transform used for the aim point.</summary>
        public Vector3 AnchorOffset => anchorOffset;
        /// <summary>World displacement of the final label.</summary>
        public Vector3 WorldOffset => worldOffset;
        /// <summary>Label offset in pixels at a 1080-pixel viewport height.</summary>
        public Vector2 ScreenOffset => screenOffset;
        /// <summary>Keeps the label at a fixed offset from the reticle.</summary>
        public bool FixedHud => fixedHud;
        /// <summary>Selected entry animation.</summary>
        public HoverAppearance Appearance => appearance;
        /// <summary>Entry animation length in unscaled seconds.</summary>
        public float Duration => duration;
        /// <summary>Initial scale multiplier for a pop-up.</summary>
        public float StartScale => startScale;

        #endregion

        #region Methods

        #region Construction

        /// <summary>Uses the field defaults for a new Hover setup.</summary>
        public HoverSettings()
        {
        }

        /// <summary>Copies settings for this activation so later preset edits stay separate.</summary>
        /// <param name="source">Saved settings to copy after validation.</param>
        public HoverSettings(HoverSettings source)
        {
            targetMode = source.targetMode;
            playerDistance = source.playerDistance;
            centerRadius = source.centerRadius;
            queryInterval = source.queryInterval;
            obstacleMask = source.obstacleMask;
            anchorOffset = source.anchorOffset;
            worldOffset = source.worldOffset;
            screenOffset = source.screenOffset;
            fixedHud = source.fixedHud;
            appearance = source.appearance;
            duration = source.duration;
            startScale = source.startScale;
            releaseDelay = source.releaseDelay;
            suspendCarried = source.suspendCarried;
            suspendMoving = source.suspendMoving;
            speedThreshold = source.speedThreshold;
            followSmoothing = source.followSmoothing;
            popIn = source.popIn;
            exitDuration = source.exitDuration;
        }

        #endregion

        #region Validation

        /// <summary>Checks values used by the selected targeting, placement and animation modes.</summary>
        /// <param name="warning">First setting that needs a correction.</param>
        /// <returns>True if the observer and label can use these settings.</returns>
        public bool TryValidate(out string warning)
        {
            warning = string.Empty;
            if (targetMode is not (HoverTargetMode.ViewCenter or HoverTargetMode.Cursor or HoverTargetMode.CenterCollider))
                warning = "Choose a supported hover target mode.";
            else if (!float.IsFinite(playerDistance) || playerDistance <= 0f || playerDistance > 100000f)
                warning = "Set Player Distance above 0 and at most 100000 metres.";
            else if (!float.IsFinite(queryInterval) || queryInterval < 0f)
                warning = "Set Query Interval to a finite value of 0 or more.";
            else if (!float.IsFinite(releaseDelay) || releaseDelay < 0f || !fixedHud && (!float.IsFinite(followSmoothing) || followSmoothing < 0f))
                warning = "Set Release Delay and any Follow Smoothing to finite values of 0 or more.";
            else if (suspendMoving && !InteractionValues.Positive(speedThreshold))
                warning = "Speed Threshold must be positive and finite.";
            else if (popIn && !InteractionValues.Positive(exitDuration))
                warning = "Exit Duration must be positive and finite.";
            else if (targetMode == HoverTargetMode.ViewCenter && (!float.IsFinite(centerRadius) || centerRadius < 0f || centerRadius > 1f))
                warning = "Center Radius must be between zero and one.";
            else if (obstacleMask.value == 0)
                warning = "Obstacle Mask must include the layers that can block sight.";
            else if (!InteractionValues.Finite(anchorOffset) || !fixedHud && !InteractionValues.Finite(worldOffset) || !InteractionValues.Finite(screenOffset))
                warning = "All offset coordinates must be finite.";
            else if (appearance is not (HoverAppearance.Instant or HoverAppearance.PopUp))
                warning = "Choose a supported hover appearance.";
            else if (appearance == HoverAppearance.PopUp && (!float.IsFinite(duration) || duration <= 0f
                || !float.IsFinite(startScale) || startScale < 0f || startScale > 1f))
                warning = "Pop Up requires a positive duration and Start Scale between zero and one.";
            return warning.Length == 0;
        }

        #endregion

        #endregion
    }
}
