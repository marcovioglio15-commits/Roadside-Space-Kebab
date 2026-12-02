using System;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Retains the tool and input that launched a projectile before the object is dropped.</summary>
    public readonly struct PlayerAdditionalShot
    {
        #region State

        private readonly PlayerTools shooter;
        private readonly PlayerTool tool;
        private readonly Guid action;
        private readonly Vector3 origin;
        private readonly bool routeImpact;

        #endregion
        #region Properties

        /// <summary>Whether a live player launched this droplet from an additional weapon.</summary>
        public bool IsValid => shooter != null && tool != null;

        #endregion
        #region Methods
        #region Contact

        /// <summary>Captures impact routing from the currently equipped carried weapon.</summary>
        /// <param name="shooter">Player owning the weapon.</param>
        /// <param name="tool">Firing identity.</param>
        /// <param name="action">Stable fire action.</param>
        /// <param name="origin">World launch position.</param>
        internal PlayerAdditionalShot(PlayerTools shooter, PlayerTool tool, Guid action, Vector3 origin)
        {
            this.shooter = shooter;
            this.tool = tool;
            this.action = action;
            this.origin = origin;
            routeImpact = tool.InteractOnBulletImpact;
        }

        /// <summary>Reports a swept hit through the shared weapon contact pipeline.</summary>
        /// <param name="contact">Collider and surface reached by the projectile.</param>
        /// <param name="velocity">World velocity at contact.</param>
        public void Publish(RaycastHit contact, Vector3 velocity)
        {
            // The default snapshot belongs to ordinary spray and publishes no weapon event.
            if (IsValid && contact.collider != null)
                PlayerTools.PublishImpact(new PlayerToolHit(shooter, tool, action, routeImpact,
                    contact, origin, velocity.normalized, velocity.magnitude), null);
        }

        #endregion
        #endregion
    }
}

