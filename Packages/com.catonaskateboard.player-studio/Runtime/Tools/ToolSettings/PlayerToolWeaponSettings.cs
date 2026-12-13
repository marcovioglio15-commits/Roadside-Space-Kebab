using System;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Chooses a flying projectile or a hit aimed directly by the cursor.</summary>
    public enum PlayerToolWeaponMode { Projectile, CursorInteraction }

    /// <summary>Chooses the starting rotation of the impact effect.</summary>
    public enum PlayerToolImpactOrientation { SurfaceNormal, TravelDirection, PrefabRotation }

    /// <summary>Chooses how automatic placement rotates an impact effect.</summary>
    public enum PlayerToolImpactPlacementMode { FaceCamera, PreserveOrientation }

    /// <summary>Sets firing, aim, and impact behavior for a Player Studio tool.</summary>
    [Serializable]
    public sealed class PlayerToolWeaponSettings
    {
        #region Fields

        [Header("Firing")]
        [Tooltip("Fire a moving projectile or target an interaction with the cursor.")]
        public PlayerToolWeaponMode Mode;
        [Tooltip("Use the tool's Distance even when the target's interaction reach is shorter.")]
        public bool IgnoreInteractionRange = true;
        [Tooltip("Shots in one burst. An empty magazine ends the burst early.")]
        [Range(1, 32)]
        public int ShotsPerUse = 1;
        [Tooltip("Seconds from one shot to the next within a burst.")]
        [Range(0f, 2f)]
        public float ShotInterval = 0.08f;

        [Header("Audio")]
        [Tooltip("Play the shot sound each time the tool fires.")]
        public bool PlayShootSound = true;
        [Tooltip("Play the reload sound at the start of manual and automatic reloads.")]
        public bool PlayReloadSound = true;

        [Header("Cursor Travel")]
        [Tooltip("Delay cursor hits by travel time, up to 0.75 seconds.")]
        public bool DelayCursorImpact;
        [Tooltip("Multiply cursor travel time. Use 1 for distance divided by Speed.")]
        [Range(0.05f, 2f)]
        public float CursorTravelMultiplier = 1f;

        [Header("Shot Effects")]
        [Tooltip("Burst attached to a chosen part of the tool arm.")]
        public PlayerToolEffectSettings MuzzleEffect = new PlayerToolEffectSettings();
        [Tooltip("Burst played at the shot origin and attached to the muzzle.")]
        public PlayerToolEffectSettings ShotEffect = new PlayerToolEffectSettings();

        [Header("Muzzle")]
        [Tooltip("Path to the muzzle. Leave empty to use the Tools Hierarchy Root.")]
        public string MuzzlePath = string.Empty;
        [Tooltip("Local offset of the muzzle from the selected part. Use Muzzle Preview to place it.")]
        public Vector3 MuzzlePosition;
        [Tooltip("Muzzle rotation in degrees. The blue Z axis points along the shot.")]
        public Vector3 MuzzleRotation;

        [Header("Bullet")]
        [Tooltip("Prefab shown in flight. Its blue Z axis points forward.")]
        public GameObject Bullet;
        [Tooltip("Shot speed in metres per second. Cursor shots also use it to calculate travel time.")]
        [Range(0.1f, 300f)]
        public float Speed = 40f;
        [Tooltip("Maximum shot range in metres.")]
        [Range(0.1f, 1000f)]
        public float Distance = 100f;
        [Tooltip("Projectile sweep radius in metres. Use 0 for a ray.")]
        [Range(0f, 0.5f)]
        public float Radius;
        [Tooltip("Layers the shot can hit. The player's shapes are ignored.")]
        public LayerMask Layers = ~0;
        [Tooltip("Let the shot hit trigger colliders as well as solid colliders.")]
        public bool HitTriggers;
        [Tooltip("Number of slots reserved for each projectile or effect pool.")]
        [Range(1, 128)]
        public int Capacity = 16;

        [Header("Impact")]
        [Tooltip("Effect prefab for an impact. Leave empty for no visual effect.")]
        public GameObject Impact;
        [Tooltip("Play the effect on a cursor hit. Turn off to wait for a successful interaction.")]
        public bool ImpactOnCursorContact;
        [Tooltip("Find room for the effect along the shot path.")]
        public bool AutomaticImpactPlacement;
        [Tooltip("Face the camera or use the impact rotation set below.")]
        public PlayerToolImpactPlacementMode ImpactPlacementMode;
        [Tooltip("Metres the effect may overlap a surface during automatic placement.")]
        [Range(0f, 0.5f)]
        public float ImpactPenetration;
        [Tooltip("Multiplier for the prefab's impact effect size.")]
        [Range(0.01f, 5f)]
        public float ImpactScale = 1f;
        [Tooltip("Game seconds before the impact effect returns to its pool.")]
        [Range(0.01f, 30f)]
        public float ImpactLifetime = 1f;
        [Tooltip("Optional particle and trail timing for the impact effect.")]
        public PlayerToolEffectPlayback ImpactPlayback = new PlayerToolEffectPlayback();
        [Tooltip("Use the hit normal, the direction of the shot, or the prefab rotation.")]
        public PlayerToolImpactOrientation ImpactOrientation;
        [Tooltip("Lay billboard particles flat on the surface.")]
        public bool ImpactSurfaceAligned;
        [Tooltip("Add this rotation in degrees after choosing the base orientation.")]
        public Vector3 ImpactRotation;
        [Tooltip("Metres to offset a manually placed effect along the hit normal.")]
        [Range(0f, 0.5f)]
        public float ImpactOffset = 0.005f;
        [Tooltip("Play the effect at maximum range when the bullet hits nothing.")]
        public bool ImpactAtRange;
        [Tooltip("Include exposed nearby objects in the impact.")]
        public bool ImpactAreaEnabled;
        [Tooltip("Radius around the hit, in metres. Solid cover can block nearby targets.")]
        [Range(0.1f, 8f)]
        public float ImpactAreaRadius = 0.9f;
        [Tooltip("Optional push and damage settings for accepted hits.")]
        public PlayerToolImpactForceSettings SimulatedImpactForce = new PlayerToolImpactForceSettings();

        [Header("Aim")]
        [Tooltip("Turn the arm toward the cursor or the view center when locked.")]
        public bool AutoAim;
        [Tooltip("Child of the player to rotate when aiming. The muzzle must be below it in the hierarchy.")]
        public string AimPath = string.Empty;
        [Tooltip("Metres to search from the camera when finding an aim point.")]
        [Range(1f, 1000f)]
        public float AimDistance = 100f;
        [Tooltip("How quickly the arm turns toward the aim point. Zero turns it at once.")]
        [Range(0f, 40f)]
        public float AimResponse = 15f;
        [Tooltip("Let the arm move horizontally to clear obstacles while aiming.")]
        public bool RepositionAim;
        [Tooltip("Farthest the arm can move from its starting point, in metres.")]
        [Range(0.1f, 3f)]
        public float RepositionDistance = 1.5f;
        [Tooltip("Space in metres to keep clear around the aiming arm and muzzle.")]
        [Range(0.01f, 0.3f)]
        public float RepositionRadius = 0.06f;
        [Tooltip("How quickly the arm moves away from obstacles and returns.")]
        [Range(1f, 40f)]
        public float RepositionResponse = 18f;

        [Header("Shot Alignment")]
        [Tooltip("Move the arm to the chosen shot pose before the projectile is fired.")]
        public bool AlignBeforeShot;
        [Tooltip("Seconds to move into the aligned pose before firing.")]
        [Range(0.03f, 0.5f)]
        public float ShotAlignmentDuration = 0.12f;
        [Tooltip("Number of arm poses sampled before firing. More samples run more physics checks.")]
        [Range(8, 48)]
        public int ShotAlignmentSamples = 24;

        #endregion

        #region Properties

        /// <summary>Whether placement uses the saved impact orientation and rotation offset.</summary>
        internal bool UsesImpactOrientation => !AutomaticImpactPlacement || ImpactPlacementMode == PlayerToolImpactPlacementMode.PreserveOrientation;
        /// <summary>Whether the projectile can use pre-shot pose alignment.</summary>
        internal bool UsesShotAlignment => Mode == PlayerToolWeaponMode.Projectile && AlignBeforeShot && AutoAim && RepositionAim && AutomaticImpactPlacement && Impact != null;

        #endregion

        #region Methods

        #region Validation

        /// <summary>Checks firing, muzzle, and enabled effect settings before the tool is prepared.</summary>
        /// <param name="warning">Explains the first missing or invalid tool setting.</param>
        /// <returns>True when the selected firing mode and its active options can run.</returns>
        public bool TryValidate(out string warning)
        {
            // Check force and area settings even when there is no impact effect prefab.
            if (SimulatedImpactForce != null && !SimulatedImpactForce.TryValidate(out warning))
                return false;
            warning = "Impact Area needs a radius from 0.1 to 8 metres.";
            if (ImpactAreaEnabled && (!float.IsFinite(ImpactAreaRadius) || ImpactAreaRadius is < 0.1f or > 8f))
                return false;
            // Check settings shared by both modes before validating their optional parts.
            warning = "Choose a supported weapon mode, 1 to 32 shots, a non-negative interval, finite muzzle coordinates, positive distance and a capacity from 1 to 128.";
            if (Mode is not (PlayerToolWeaponMode.Projectile or PlayerToolWeaponMode.CursorInteraction)
                || ShotsPerUse < 1 || ShotsPerUse > 32 || ShotsPerUse > 1 && !NonNegative(ShotInterval)
                || MuzzlePath == null || !Finite(MuzzlePosition) || !Finite(MuzzleRotation)
                || !Positive(Distance) || Capacity < 1 || Capacity > 128)
                return false;
            warning = "Use a positive speed. Projectile mode also needs a bullet prefab and a non-negative collision radius.";
            if (!Positive(Speed) || Mode == PlayerToolWeaponMode.Projectile && (Bullet == null || !NonNegative(Radius)))
                return false;
            warning = "Cursor travel needs a positive finite time multiplier.";
            if (Mode == PlayerToolWeaponMode.CursorInteraction && DelayCursorImpact && !Positive(CursorTravelMultiplier))
                return false;
            if (MuzzleEffect != null && !MuzzleEffect.TryValidate(true, out warning)
                || ShotEffect != null && !ShotEffect.TryValidate(false, out warning))
                return false;
            warning = "Use positive impact scale/lifetime, supported placement/orientation modes, finite rotation and non-negative enabled overlap/offset values.";
            if (Impact != null && (!Positive(ImpactScale) || !Positive(ImpactLifetime)
                || AutomaticImpactPlacement && ImpactPlacementMode is not (PlayerToolImpactPlacementMode.FaceCamera or PlayerToolImpactPlacementMode.PreserveOrientation)
                || AutomaticImpactPlacement && !NonNegative(ImpactPenetration)
                || UsesImpactOrientation && (!Finite(ImpactRotation) || ImpactOrientation is not (PlayerToolImpactOrientation.SurfaceNormal
                    or PlayerToolImpactOrientation.TravelDirection or PlayerToolImpactOrientation.PrefabRotation))
                || !AutomaticImpactPlacement && !NonNegative(ImpactOffset)))
                return false;
            if (Impact != null && ImpactPlayback != null && !ImpactPlayback.TryValidate(ImpactLifetime))
            {
                warning = "Fit Particle Playback on Impact requires a positive finite reference duration.";
                return false;
            }
            warning = "Auto Aim needs a hierarchy pivot, positive distance and non-negative response. Enabled repositioning needs positive distance, radius and response. All values must be finite.";
            if (AutoAim && (AimPath == null || !Positive(AimDistance) || !NonNegative(AimResponse)
                || RepositionAim && (!Positive(RepositionDistance) || !Positive(RepositionRadius) || !Positive(RepositionResponse))))
                return false;
            warning = "Shot alignment needs a positive finite duration and a sample count from 8 to 48.";
            if (UsesShotAlignment && (!Positive(ShotAlignmentDuration) || ShotAlignmentSamples < 8 || ShotAlignmentSamples > 48))
                return false;
            warning = string.Empty;
            return true;
        }

        /// <summary>Checks each vector axis before using it as a position or rotation.</summary>
        /// <param name="value">Position or Euler vector.</param>
        /// <returns>True for finite coordinates.</returns>
        public static bool Finite(Vector3 value)
        {
            return float.IsFinite(value.x) && float.IsFinite(value.y) && float.IsFinite(value.z);
        }

        /// <summary>Checks a required distance, duration, or speed.</summary>
        /// <param name="value">Value to check.</param>
        /// <returns>True for finite values greater than zero.</returns>
        private static bool Positive(float value)
        {
            return float.IsFinite(value) && value > 0f;
        }

        /// <summary>Checks optional radius, response and offset values.</summary>
        /// <param name="value">Value to check.</param>
        /// <returns>True for finite values at least zero.</returns>
        private static bool NonNegative(float value)
        {
            return float.IsFinite(value) && value >= 0f;
        }

        #endregion

        #endregion
    }
}
