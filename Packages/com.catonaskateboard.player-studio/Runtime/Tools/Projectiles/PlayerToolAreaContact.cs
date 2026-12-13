using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Stores an exposed collider and hit point within the impact area.</summary>
    public readonly struct PlayerToolAreaContact
    {
        #region Properties

        /// <summary>Collider reached by the area query.</summary>
        public Collider Collider { get; }
        /// <summary>Closest sampled point on the target.</summary>
        public Vector3 Point { get; }
        /// <summary>Distance from the primary impact to the target surface.</summary>
        internal float Distance { get; }

        #endregion

        #region Methods

        #region Construction

        /// <summary>Saves one area contact for force and interaction handling.</summary>
        /// <param name="collider">Target shape reached by the impact.</param>
        /// <param name="point">Sampled world point on the shape.</param>
        /// <param name="distance">Distance from the main hit to this point.</param>
        internal PlayerToolAreaContact(Collider collider, Vector3 point, float distance)
        {
            Collider = collider;
            Point = point;
            Distance = distance;
        }

        #endregion

        #endregion
    }
}
