using System;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Sets the look and timing of an optional arm or muzzle burst.</summary>
    [Serializable]
    public sealed class PlayerToolEffectSettings
    {
        #region Fields

        [Header("Visual")]
        [Tooltip("Effect prefab. Leave empty to skip this effect.")]
        public GameObject Prefab;
        [Tooltip("Path for the Muzzle Effect attachment. Leave empty to use the Tools Hierarchy Root.")]
        public string Path = string.Empty;
        [Tooltip("Position offset from the arm or firing point.")]
        public Vector3 Position;
        [Tooltip("Extra rotation, in degrees.")]
        public Vector3 Rotation;
        [Tooltip("Multiplier for the prefab's size.")]
        [Range(0.01f, 5f)]
        public float Scale = 1f;
        [Tooltip("Seconds before the effect returns to its pool. Fit Particle Playback can match this time.")]
        [Range(0.01f, 30f)]
        public float Lifetime = 0.3f;
        [Tooltip("Optional changes to the prefab's particle and trail timing.")]
        public PlayerToolEffectPlayback Playback = new PlayerToolEffectPlayback();

        #endregion

        #region Methods

        #region Validation

        /// <summary>Checks the position, scale, and timing for an assigned effect prefab.</summary>
        /// <param name="attachment">Whether this effect selects an independent arm attachment.</param>
        /// <param name="warning">Explains the first problem with the effect settings.</param>
        /// <returns>True when no effect is assigned or the pool can use it.</returns>
        public bool TryValidate(bool attachment, out string warning)
        {
            warning = "Enabled shot effects need a hierarchy path, finite offsets and positive finite scale and lifetime.";
            if (Prefab != null && (attachment && Path == null || !PlayerToolWeaponSettings.Finite(Position)
                || !PlayerToolWeaponSettings.Finite(Rotation) || !float.IsFinite(Scale) || Scale <= 0f
                || !float.IsFinite(Lifetime) || Lifetime <= 0f))
                return false;
            if (Prefab != null && Playback != null && !Playback.TryValidate(Lifetime))
            {
                warning = "Fit Particle Playback requires a positive finite reference duration.";
                return false;
            }
            warning = string.Empty;
            return true;
        }

        #endregion

        #endregion
    }

    /// <summary>Sets whether particles and trails speed up or slow down to match the effect lifetime.</summary>
    [Serializable]
    public sealed class PlayerToolEffectPlayback
    {
        #region Fields

        [Header("Timing")]
        [Tooltip("Match particle and trail timing to Lifetime. Turn off to keep the prefab's timing.")]
        public bool FitParticlePlayback;
        [Tooltip("Prefab playback time at normal speed. For a loop, enter the span you want to fit.")]
        [Range(0.01f, 30f)]
        public float ReferenceDuration = 1f;

        #endregion

        #region Methods

        #region Timing

        /// <summary>Calculates the speed multiplier before the pool creates the effect instances.</summary>
        /// <param name="lifetime">Requested lifetime in game seconds.</param>
        /// <returns>Positive playback multiplier, or zero to retain the prefab timing.</returns>
        internal float Speed(float lifetime)
        {
            return FitParticlePlayback ? ReferenceDuration / lifetime : 0f;
        }

        /// <summary>Checks that the timing ratio can be used by the pool.</summary>
        /// <param name="lifetime">Positive pool lifetime already checked by the caller.</param>
        /// <returns>True when fitting is off or the multiplier is positive and finite.</returns>
        internal bool TryValidate(float lifetime)
        {
            if (!FitParticlePlayback)
                return true;
            float speed = Speed(lifetime);
            return float.IsFinite(speed) && speed > 0f;
        }

        #endregion

        #endregion
    }
}
