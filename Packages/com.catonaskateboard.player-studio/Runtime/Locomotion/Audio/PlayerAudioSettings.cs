using System;
using CatOnASkateboard.AudioStudio;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Surface labels understood by the FMOD footstep event.</summary>
    public enum FootstepSurface { Concrete, ConcreteWet, Dirt, Metal }

    /// <summary>Chooses a footstep surface for ground colliders on these layers.</summary>
    [Serializable]
    public sealed class FootstepLayers
    {
        #region Fields

        [Tooltip("Layers that use this sound. The first matching row wins.")]
        public LayerMask Layers;
        [Tooltip("Surface label sent to FMOD for footsteps on these layers.")]
        public FootstepSurface Surface;

        #endregion
    }

    /// <summary>Sets when footsteps and player collision sounds play.</summary>
    [Serializable]
    public sealed class PlayerAudioSettings
    {
        #region Fields

        [Header("Footsteps")]
        [Tooltip("Play footsteps on the ground. Head Tilt sets the timing when active. A short walk can play a stop step.")]
        public bool Footsteps = true;
        [Tooltip("Seconds between footsteps when Head Tilt is off.")]
        [Range(0.01f, 2f)]
        public float Interval = 0.45f;
        [Tooltip("Actual horizontal speed must exceed this value to start footsteps, in metres per second.")]
        [Range(0f, 5f)]
        public float MinimumSpeed = 0.15f;
        [Tooltip("Footstep sound to use when the ground layer has no match.")]
        public FootstepSurface DefaultSurface;
        [Tooltip("Ground layer overrides in the order they are checked.")]
        public FootstepLayers[] Surfaces = Array.Empty<FootstepLayers>();
        [Header("Player Impacts")]
        [Tooltip("Minimum speed and cooldown for body collision sounds.")]
        public ImpactAudioSettings Collision = new ImpactAudioSettings { MinimumSpeed = 3f, Cooldown = 0.25f };

        #endregion

        #region Methods
        #region Validation

        /// <summary>Checks the sound settings before the motor enables player audio.</summary>
        /// <param name="warning">Explains invalid step timing, surface values, or collision settings.</param>
        /// <returns>True when collision settings and enabled footstep settings pass.</returns>
        public bool TryValidate(out string warning)
        {
            warning = "Player audio needs finite positive step timing and nonnegative speed/collision thresholds.";
            if (Collision == null || !Collision.IsValid() || Footsteps && (!float.IsFinite(Interval) || Interval <= 0f
                || !float.IsFinite(MinimumSpeed) || MinimumSpeed < 0f || Surfaces == null))
                return false;
            if (Footsteps)
            {
                // Check surface labels before turning them into FMOD parameter values.
                if (DefaultSurface is < FootstepSurface.Concrete or > FootstepSurface.Metal)
                    return false;
                foreach (FootstepLayers row in Surfaces)
                    if (row == null || row.Surface is < FootstepSurface.Concrete or > FootstepSurface.Metal)
                        return false;
            }
            warning = string.Empty;
            return true;
        }

        #endregion
        #endregion
    }
}
