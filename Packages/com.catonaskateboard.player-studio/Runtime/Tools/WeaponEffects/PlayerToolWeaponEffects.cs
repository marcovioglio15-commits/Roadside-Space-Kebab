using System;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Owns the pooled arm, muzzle, and impact effects for a tool.</summary>
    internal sealed class PlayerToolWeaponEffects : IDisposable
    {
        #region State

        private readonly PlayerToolWeaponSettings settings;
        private readonly Transform arm;
        private readonly Transform muzzle;
        private readonly PlayerToolEffectPool armEffects;
        private readonly PlayerToolEffectPool shotEffects;
        private readonly Quaternion armRotation;
        private readonly Quaternion shotRotation;

        #endregion

        #region Properties

        /// <summary>Impact effect shared by projectile and cursor hits.</summary>
        internal PlayerToolImpactEffects Impacts { get; }

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Finds effect attachment points and prepares the assigned pools after tool validation.</summary>
        /// <param name="weapon">Validated weapon settings.</param>
        /// <param name="root">Existing Tools hierarchy root.</param>
        /// <param name="player">Player owning the pools.</param>
        /// <param name="physics">Shared collision queries.</param>
        /// <param name="camera">Existing view rig used by impact fitting.</param>
        internal PlayerToolWeaponEffects(PlayerToolWeaponSettings weapon, Transform root, Transform player,
            PlayerToolPhysics physics, PlayerCameraRig camera)
        {
            settings = weapon;
            muzzle = PlayerHierarchy.Resolve(root, weapon.MuzzlePath);
            arm = weapon.MuzzleEffect?.Prefab != null ? PlayerHierarchy.Resolve(root, weapon.MuzzleEffect.Path) : null;
            armEffects = Prepare(weapon.MuzzleEffect, weapon.Capacity, player);
            shotEffects = Prepare(weapon.ShotEffect, weapon.Capacity, player);
            armRotation = armEffects != null ? Quaternion.Euler(weapon.MuzzleEffect.Rotation) : Quaternion.identity;
            shotRotation = shotEffects != null ? Quaternion.Euler(weapon.ShotEffect.Rotation) : Quaternion.identity;
            Impacts = new PlayerToolImpactEffects(weapon, player, physics, camera);
        }

        /// <summary>Builds a timed pool for an assigned burst prefab.</summary>
        /// <param name="effect">Optional burst settings.</param>
        /// <param name="capacity">Shared validated pool capacity.</param>
        /// <param name="player">Player supplying scene ownership.</param>
        /// <returns>Pool ready to play, or null if no prefab is assigned.</returns>
        private static PlayerToolEffectPool Prepare(PlayerToolEffectSettings effect, int capacity, Transform player)
        {
            return effect?.Prefab != null ? new PlayerToolEffectPool(new PlayerToolVisualPool(effect.Prefab, capacity,
                player.gameObject.scene, effect.Scale, playbackSpeed: effect.Playback?.Speed(effect.Lifetime) ?? 0f), capacity, effect.Lifetime) : null;
        }

        /// <summary>Releases this tool's effect pools when its runtime stops.</summary>
        public void Dispose()
        {
            armEffects?.Dispose();
            shotEffects?.Dispose();
            Impacts.Dispose();
        }

        #endregion

        #region Playback

        /// <summary>Plays the arm and muzzle bursts on their animated attachment points.</summary>
        /// <param name="position">Final world firing point.</param>
        /// <param name="rotation">Final world shot orientation.</param>
        internal void Emit(Vector3 position, Quaternion rotation)
        {
            // Parent each burst so it follows its attachment during playback.
            if (armEffects != null && arm != null)
                armEffects.Emit(arm.TransformPoint(settings.MuzzleEffect.Position), arm.rotation * armRotation, parent: arm);
            if (shotEffects != null && muzzle != null)
                shotEffects.Emit(position + rotation * settings.ShotEffect.Position, rotation * shotRotation, parent: muzzle);
        }

        /// <summary>Expires all visible bursts, including effects from parked tools.</summary>
        /// <param name="now">Scaled frame time.</param>
        internal void Advance(double now)
        {
            armEffects?.Advance(now);
            shotEffects?.Advance(now);
            Impacts.Advance(now);
        }

        #endregion

        #endregion
    }
}
