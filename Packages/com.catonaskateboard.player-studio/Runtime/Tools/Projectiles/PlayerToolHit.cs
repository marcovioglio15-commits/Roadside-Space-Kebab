using System;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Captures a projectile or cursor contact independently of later tool changes.</summary>
    public readonly struct PlayerToolHit
    {
        #region Properties

        /// <summary>Player who used the tool.</summary>
        public PlayerTools Shooter { get; }
        /// <summary>Tool selected when the shot started.</summary>
        public PlayerTool Tool { get; }
        /// <summary>Use Tool action ID captured at launch.</summary>
        public Guid ActionId { get; }
        /// <summary>Whether impact can send the tool action to matching interactions.</summary>
        public bool TriggersInteractions { get; }
        /// <summary>Physics contact identifying the exact struck collider and surface.</summary>
        public RaycastHit Contact { get; }
        /// <summary>World muzzle position at firing time.</summary>
        public Vector3 Origin { get; }
        /// <summary>Normalized world flight direction.</summary>
        public Vector3 Direction { get; }
        /// <summary>Speed used to calculate the hit impulse.</summary>
        public float Speed { get; }
        /// <summary>Whether this contact came from an instant cursor request.</summary>
        public bool IsCursorUse { get; }
        /// <summary>Whether this shot bypasses the target interaction's reach limit.</summary>
        public bool IgnoreInteractionRange { get; }
        /// <summary>Incoming world velocity used by interactions that derive an impulse from the shot.</summary>
        public Vector3 Velocity => Direction * Speed;

        #endregion

        #region Methods

        #region Construction

        /// <summary>Stores the launch details and contact so impact handlers use the same shot information.</summary>
        /// <param name="shooter">Player who fired or used the tool.</param>
        /// <param name="tool">Tool identity that fired the bullet.</param>
        /// <param name="actionId">Use Tool action ID at firing time.</param>
        /// <param name="triggersInteractions">Impact-only interaction setting captured at firing.</param>
        /// <param name="contact">Collider and surface hit by the shot.</param>
        /// <param name="origin">Original world muzzle position.</param>
        /// <param name="direction">Normalized flight direction.</param>
        /// <param name="speed">Speed used by impact handlers, in metres per second.</param>
        /// <param name="isCursorUse">Whether the contact represents an instant cursor interaction.</param>
        /// <param name="ignoreInteractionRange">Whether a cursor shot bypasses the target's reach limit.</param>
        internal PlayerToolHit(PlayerTools shooter, PlayerTool tool, Guid actionId, bool triggersInteractions,
            RaycastHit contact, Vector3 origin, Vector3 direction, float speed, bool isCursorUse = false, bool ignoreInteractionRange = true)
        {
            Shooter = shooter;
            Tool = tool;
            ActionId = actionId;
            TriggersInteractions = triggersInteractions;
            Contact = contact;
            Origin = origin;
            Direction = direction;
            Speed = speed;
            IsCursorUse = isCursorUse;
            // Physical hits already traveled to the target. Cursor uses can still check its reach limit.
            IgnoreInteractionRange = !isCursorUse || ignoreInteractionRange;
        }

        #endregion

        #endregion
    }
}
