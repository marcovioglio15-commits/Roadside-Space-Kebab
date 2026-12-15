using System;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Moves pooled projectiles until they hit a surface or reach their range limit.</summary>
    internal sealed class PlayerToolProjectiles : IDisposable
    {
        #region State

        /// <summary>Keeps a projectile's motion, prediction, and firing action across slot changes.</summary>
        private struct Flight
        {
            internal float Speed;
            internal Vector3 Position;
            internal Vector3 Direction;
            internal float Remaining;
            internal Vector3 Origin;
            internal Guid ActionId;
            internal bool TriggersInteractions;
            internal PlayerToolShotPrediction Prediction;
        }

        private readonly PlayerToolWeaponSettings settings;
        private readonly PlayerTool tool;
        private readonly PlayerTools owner;
        private readonly PlayerToolPhysics physics;
        private readonly PlayerToolVisualPool bullets;
        private readonly PlayerToolImpactEffects impacts;
        private readonly Flight[] flights;
        private readonly float lookAhead;
        private int activeBullets;
        private bool disposed;

        #endregion

        #region Properties

        /// <summary>Whether the pool has a free projectile slot.</summary>
        internal bool CanFire => !disposed && bullets.HasSpace;

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Prepares this tool's flight slots and projectile visuals in the player's scene.</summary>
        /// <param name="identity">Tool with the checked projectile settings.</param>
        /// <param name="player">Owner excluded from collision queries.</param>
        /// <param name="queries">Physics queries used by this tool.</param>
        /// <param name="effects">Impact effect placement and playback.</param>
        /// <param name="shooter">Player Tools component that supplies the firing action.</param>
        internal PlayerToolProjectiles(PlayerTool identity, Transform player, PlayerToolPhysics queries, PlayerToolImpactEffects effects, PlayerTools shooter)
        {
            tool = identity;
            owner = shooter;
            PlayerToolWeaponSettings weapon = settings = identity.Weapon;
            physics = queries;
            bullets = new PlayerToolVisualPool(weapon.Bullet, weapon.Capacity, player.gameObject.scene);
            flights = new Flight[weapon.Capacity];
            impacts = effects;
            lookAhead = effects.LookAhead;
        }

        /// <summary>Releases the projectile pool when the tool runtime stops.</summary>
        public void Dispose()
        {
            disposed = true;
            bullets.Dispose();
        }

        #endregion

        #region Simulation

        /// <summary>Starts a projectile from the muzzle with the tool's speed and range.</summary>
        /// <param name="position">World muzzle point.</param>
        /// <param name="rotation">World firing orientation, with forward along positive Z.</param>
        /// <returns>True when the pool had room and started a flight.</returns>
        internal bool Fire(Vector3 position, Quaternion rotation)
        {
            if (disposed)
                return false;
            int slot = bullets.Rent(position, rotation);
            if (slot < 0)
                return false;
            // Capture the firing action and tool so later slot changes cannot change the hit.
            Vector3 direction = rotation * Vector3.forward;
            flights[slot] = new Flight
            {
                Position = position, Origin = position, Direction = direction, Remaining = settings.Distance, Speed = settings.Speed,
                ActionId = owner != null ? owner.UseActionId : Guid.Empty, TriggersInteractions = tool.InteractOnBulletImpact,
                Prediction = impacts.Automatic ? Preview(position, direction, settings.Distance) : default
            };
            activeBullets++;
            return true;
        }

        /// <summary>Moves each live projectile, checks for contact, and returns finished visuals to the pool.</summary>
        /// <param name="delta">Scaled physics step duration.</param>
        internal void Advance(float delta)
        {
            // A previous hit callback may have stopped this pool.
            if (disposed)
                return;
            if (activeBullets == 0)
                return;
            // Sweep the full step so fast projectiles do not skip thin targets.
            for (int index = 0; index < flights.Length; index++)
            {
                if (flights[index].Remaining <= 0f)
                    continue;
                ref Flight flight = ref flights[index];
                float travel = Mathf.Min(flight.Speed * delta, flight.Remaining);
                bool ahead = physics.Cast(flight.Position, flight.Direction, Mathf.Min(flight.Remaining, travel + lookAhead), settings.Radius, settings.Layers,
                    settings.HitTriggers, out RaycastHit contact);
                bool hit = ahead && contact.distance <= travel;
                // Refresh the prediction when the effect is due, its target disappeared, or the next contact changed.
                if (impacts.Automatic && (flight.Prediction.HasImpact && (flight.Prediction.Hit && flight.Prediction.Contact.collider == null
                    || Vector3.Dot(flight.Prediction.Position - flight.Position, flight.Direction) <= travel)
                    || ahead && (hit || !flight.Prediction.Hit || contact.collider != flight.Prediction.Contact.collider
                        || (contact.point - flight.Prediction.Contact.point).sqrMagnitude > 0.000625f)))
                    flight.Prediction = Preview(flight.Position, flight.Direction, flight.Remaining);
                if (flight.Prediction.HasImpact && Vector3.Dot(flight.Prediction.Position - flight.Position, flight.Direction) <= travel)
                {
                    // Automatic placement can end the visual before the physical hit to leave room for the effect.
                    flight.Position = flight.Prediction.Position;
                    impacts.Emit(flight.Prediction);
                    Finish(index, flight.Prediction.Hit, flight.Prediction.Contact);
                }
                else
                {
                    flight.Position += flight.Direction * (hit ? contact.distance : travel);
                    flight.Remaining -= travel;
                    if (!hit && flight.Remaining > 0f)
                    {
                        bullets.Move(index, flight.Position);
                        continue;
                    }
                    if (!impacts.Automatic && (hit || settings.ImpactAtRange))
                        impacts.Emit(flight.Origin, hit ? contact.point : flight.Position, hit ? contact.normal : -flight.Direction, flight.Direction);
                    Finish(index, hit, contact);
                }
                // Stop checking flights if a hit listener disabled the shooter.
                if (disposed)
                    return;
            }
        }

        /// <summary>Checks a candidate shot with the same physics and effect fitting as a live projectile.</summary>
        /// <param name="position">Proposed world muzzle position.</param>
        /// <param name="direction">Normalized proposed shot direction.</param>
        /// <param name="distance">Remaining straight flight distance.</param>
        /// <returns>Predicted contact and effect placement for shot alignment or flight.</returns>
        internal PlayerToolShotPrediction Preview(Vector3 position, Vector3 direction, float distance)
        {
            return impacts.Preview(position, direction, distance);
        }

        /// <summary>Returns the projectile visual and sends any confirmed physical hit.</summary>
        /// <param name="index">Live bullet slot.</param>
        /// <param name="hit">Whether the final sweep confirmed a collider.</param>
        /// <param name="contact">Physical contact before any visual offset.</param>
        private void Finish(int index, bool hit, RaycastHit contact)
        {
            // Copy the hit details and free the flight before impact callbacks can reuse the slot.
            PlayerToolHit result = new PlayerToolHit(owner, tool, flights[index].ActionId, flights[index].TriggersInteractions,
                contact, flights[index].Origin, flights[index].Direction, flights[index].Speed);
            flights[index].Remaining = 0f;
            bullets.Return(index);
            activeBullets--;
            if (hit)
                physics.DispatchImpact(settings, result, settings.Layers);
        }

        #endregion

        #endregion
    }
}
