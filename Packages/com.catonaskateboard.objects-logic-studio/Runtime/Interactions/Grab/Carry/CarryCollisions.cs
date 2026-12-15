using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Ignores selected collider pairs during carry and restores them as the bodies separate.</summary>
    internal sealed class CarryCollisions
    {
        #region State

        private readonly List<Pair> pairs = new List<Pair>();

        /// <summary>Stores an item collider and the other collider Grab needs to ignore.</summary>
        private readonly struct Pair
        {
            internal readonly Collider Object;
            internal readonly Collider Player;

            #region Methods
            #region Pair Setup

            /// <summary>Saves one enabled pair before Grab disables it.</summary>
            /// <param name="owned">Collider attached to the held body.</param>
            /// <param name="player">Collider the held body should pass through.</param>
            internal Pair(Collider owned, Collider player)
            {
                Object = owned;
                Player = player;
            }

            #endregion
            #endregion
        }

        #endregion

        #region Properties

        /// <summary>True while collisions still need to be restored.</summary>
        internal bool Pending => pairs.Count > 0;

        #endregion

        #region Methods

        #region Ignoring and Restoring

        /// <summary>Starts a new set of ignored pairs for this pickup and the player.</summary>
        /// <param name="owned">Colliders attached to the grabbed body.</param>
        /// <param name="player">Player root found by the observer.</param>
        internal void Ignore(Collider[] owned, Transform player)
        {
            // Some pairs from a previous carry may still be waiting for separation.
            Restore(true);
            Add(owned, player.GetComponentsInChildren<Collider>(true));
        }

        /// <summary>Adds another set of colliders to the list of ignored pairs.</summary>
        /// <param name="owned">Colliders on the carried body.</param>
        /// <param name="others">Other colliders this item should pass through.</param>
        internal void Add(Collider[] owned, Collider[] others)
        {
            // Leave pairs already ignored by another interaction alone.
            foreach (Collider collider in owned)
                foreach (Collider other in others)
                    if (collider != null && other != null && collider != other && !Physics.GetIgnoreCollision(collider, other))
                    {
                        pairs.Add(new Pair(collider, other));
                        Physics.IgnoreCollision(collider, other);
                    }
        }

        /// <summary>Applies saved ignores again if Unity cleared them during carry.</summary>
        internal void Maintain()
        {
            // Unity may clear ignored pairs when a collider is deactivated.
            foreach (Pair pair in pairs)
                if (pair.Object != null && pair.Player != null && !Physics.GetIgnoreCollision(pair.Object, pair.Player))
                    Physics.IgnoreCollision(pair.Object, pair.Player);
        }

        /// <summary>Restores collisions once the saved pairs have separated.</summary>
        /// <param name="immediate">True to restore every pair during cleanup, even if they overlap.</param>
        internal void Restore(bool immediate)
        {
            // Use bounds so the check also works with a CharacterController.
            for (int index = pairs.Count - 1; index >= 0; index--)
            {
                Pair pair = pairs[index];
                if (!immediate && pair.Object != null && pair.Player != null && pair.Object.enabled && pair.Player.enabled
                    && pair.Object.gameObject.activeInHierarchy && pair.Player.gameObject.activeInHierarchy
                    && pair.Object.bounds.Intersects(pair.Player.bounds))
                    continue;
                if (pair.Object != null && pair.Player != null)
                    Physics.IgnoreCollision(pair.Object, pair.Player, false);
                pairs.RemoveAt(index);
            }
        }

        #endregion

        #endregion
    }
}
