using System;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Remembers whose shot it was if the player drops the weapon before it lands.</summary>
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

        /// <summary>Saves the player, tool and action at launch so later slot changes cannot change the hit.</summary>
        /// <param name="shooter">Player owning the weapon.</param>
        /// <param name="tool">Tool that fired the shot.</param>
        /// <param name="action">Fire action ID at launch.</param>
        /// <param name="origin">World launch position.</param>
        internal PlayerAdditionalShot(PlayerTools shooter, PlayerTool tool, Guid action, Vector3 origin)
        {
            this.shooter = shooter;
            this.tool = tool;
            this.action = action;
            this.origin = origin;
            routeImpact = tool.InteractOnBulletImpact;
        }

        /// <summary>Sends the hit to PlayerTools when an armed drop reaches a collider.</summary>
        /// <param name="contact">Collider and surface reached by the projectile.</param>
        /// <param name="velocity">World velocity at contact.</param>
        public void Publish(RaycastHit contact, Vector3 velocity)
        {
            // An ordinary spray drop has no firing player or tool to report.
            if (IsValid && contact.collider != null)
                PlayerTools.PublishImpact(new PlayerToolHit(shooter, tool, action, routeImpact,
                    contact, origin, velocity.normalized, velocity.magnitude), null);
        }

        #endregion
        #endregion
    }
}

