using System;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Places and plays impact effects for cursor hits and projectiles.</summary>
    internal sealed class PlayerToolImpactEffects : IDisposable
    {
        #region State

        private readonly PlayerToolWeaponSettings settings;
        private readonly PlayerToolPhysics physics;
        private readonly PlayerToolEffectPool effects;
        private readonly PlayerToolImpactPlacement placement;
        private readonly Quaternion rotationOffset;

        #endregion

        #region Properties

        /// <summary>Whether projectiles use automatic effect placement.</summary>
        internal bool Automatic => placement != null;
        /// <summary>Extra distance to check ahead of the projectile so a large effect can fit.</summary>
        internal float LookAhead => Automatic ? effects.Envelope.size.magnitude : 0f;

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Prepares the assigned impact pool and measures its bounds for automatic placement.</summary>
        /// <param name="weapon">Validated impact settings.</param>
        /// <param name="player">Player whose scene owns the effects.</param>
        /// <param name="queries">Shared owner-filtered physics queries.</param>
        /// <param name="camera">Existing rig supplying camera-facing placement.</param>
        internal PlayerToolImpactEffects(PlayerToolWeaponSettings weapon, Transform player, PlayerToolPhysics queries, PlayerCameraRig camera)
        {
            settings = weapon;
            physics = queries;
            if (weapon.Impact == null)
                return;
            // Measure the effect only if the placement search needs its bounds.
            bool faceCamera = weapon.AutomaticImpactPlacement && weapon.ImpactPlacementMode == PlayerToolImpactPlacementMode.FaceCamera;
            effects = new PlayerToolEffectPool(new PlayerToolVisualPool(weapon.Impact, weapon.Capacity, player.gameObject.scene,
                weapon.ImpactScale, weapon.UsesImpactOrientation && weapon.ImpactSurfaceAligned
                    && weapon.ImpactOrientation == PlayerToolImpactOrientation.SurfaceNormal,
                weapon.AutomaticImpactPlacement ? weapon.ImpactLifetime : 0f, faceCamera,
                weapon.ImpactPlayback?.Speed(weapon.ImpactLifetime) ?? 0f), weapon.Capacity, weapon.ImpactLifetime);
            placement = weapon.AutomaticImpactPlacement
                ? new PlayerToolImpactPlacement(physics, camera, effects.Envelope, faceCamera, weapon.ImpactPenetration) : null;
            rotationOffset = weapon.UsesImpactOrientation ? (weapon.ImpactOrientation == PlayerToolImpactOrientation.PrefabRotation
                ? weapon.Impact.transform.rotation : Quaternion.identity) * Quaternion.Euler(weapon.ImpactRotation) : Quaternion.identity;
        }

        /// <summary>Releases the impact pool when the tool runtime stops.</summary>
        public void Dispose()
        {
            effects?.Dispose();
        }

        /// <summary>Returns finished impacts even if this tool is no longer selected.</summary>
        /// <param name="now">Scaled frame time.</param>
        internal void Advance(double now)
        {
            effects?.Advance(now);
        }

        #endregion

        #region Placement

        /// <summary>Plays a confirmed impact using the saved offset or the automatic fit.</summary>
        /// <param name="origin">World muzzle position at emission.</param>
        /// <param name="position">Confirmed contact point or projectile range endpoint.</param>
        /// <param name="normal">Surface normal or reverse projectile travel.</param>
        /// <param name="direction">Normalized incoming shot direction.</param>
        internal void Emit(Vector3 origin, Vector3 position, Vector3 normal, Vector3 direction)
        {
            if (effects == null)
                return;
            // Keep the original hit for gameplay while adjusting the effect's position.
            if (placement == null)
                effects.Emit(position + normal * settings.ImpactOffset, Orient(normal, direction));
            else if (placement.TryPlace(origin, position, direction, settings.UsesImpactOrientation ? Orient(normal, direction) : Quaternion.identity,
                out Vector3 fitted, out Quaternion rotation, out float scale))
                effects.Emit(fitted, rotation, scale);
        }

        /// <summary>Plays the effect at the position and size accepted by the flight prediction.</summary>
        /// <param name="prediction">Fitted endpoint shared by the flight and its visible impact.</param>
        internal void Emit(PlayerToolShotPrediction prediction)
        {
            effects?.Emit(prediction.Position, prediction.Rotation, prediction.Scale);
        }

        /// <summary>Predicts the next contact and checks where an automatic effect can fit.</summary>
        /// <param name="position">Proposed world muzzle position.</param>
        /// <param name="direction">Normalized proposed shot direction.</param>
        /// <param name="distance">Remaining projectile range.</param>
        /// <returns>Physical contact and optional fitted visual endpoint.</returns>
        internal PlayerToolShotPrediction Preview(Vector3 position, Vector3 direction, float distance)
        {
            bool hit = physics.Cast(position, direction, distance, settings.Radius, settings.Layers, settings.HitTriggers, out RaycastHit contact);
            Vector3 endpoint = position + direction * (hit ? contact.distance : distance);
            Vector3 impact = endpoint;
            Quaternion rotation = Quaternion.identity;
            float scale = 1f;
            bool fitted = placement != null && (hit || settings.ImpactAtRange) && placement.TryPlace(position, endpoint, direction,
                settings.UsesImpactOrientation ? Orient(hit ? contact.normal : -direction, direction) : Quaternion.identity,
                out impact, out rotation, out scale);
            return new PlayerToolShotPrediction(hit, contact, fitted, fitted ? impact : endpoint, rotation, scale);
        }

        /// <summary>Rotates the effect using the surface, shot direction, or prefab rotation.</summary>
        /// <param name="normal">Confirmed surface normal.</param>
        /// <param name="direction">Normalized incoming direction.</param>
        /// <returns>World orientation including the additional Euler offset.</returns>
        private Quaternion Orient(Vector3 normal, Vector3 direction)
        {
            if (settings.ImpactOrientation == PlayerToolImpactOrientation.PrefabRotation)
                return rotationOffset;
            Vector3 forward = settings.ImpactOrientation == PlayerToolImpactOrientation.SurfaceNormal ? normal : direction;
            return Quaternion.LookRotation(forward, Mathf.Abs(Vector3.Dot(forward, Vector3.up)) > 0.99f ? Vector3.right : Vector3.up) * rotationOffset;
        }

        #endregion

        #endregion
    }
}
