using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Holds a predicted projectile contact and its possible impact effect pose.</summary>
    internal readonly struct PlayerToolShotPrediction
    {
        #region Properties

        /// <summary>Whether the predicted path hits a collider.</summary>
        internal bool Hit { get; }
        /// <summary>Physical hit before moving the effect to fit around the surface.</summary>
        internal RaycastHit Contact { get; }
        /// <summary>Whether the effect can fit at the predicted position.</summary>
        internal bool HasImpact { get; }
        /// <summary>Effect position if it fits, or the predicted flight endpoint otherwise.</summary>
        internal Vector3 Position { get; }
        /// <summary>Rotation chosen for the impact effect.</summary>
        internal Quaternion Rotation { get; }
        /// <summary>Scale multiplier used to fit the effect.</summary>
        internal float Scale { get; }

        #endregion

        #region Methods

        #region Construction

        /// <summary>Saves the preview result used to compare possible shooting poses.</summary>
        /// <param name="hit">Whether a physical surface was found.</param>
        /// <param name="contact">Nearest swept contact.</param>
        /// <param name="hasImpact">Whether the effect fits at the predicted hit.</param>
        /// <param name="position">Visual origin or physical endpoint.</param>
        /// <param name="rotation">Final visual rotation.</param>
        /// <param name="scale">Visual fit multiplier.</param>
        internal PlayerToolShotPrediction(bool hit, RaycastHit contact, bool hasImpact, Vector3 position, Quaternion rotation, float scale)
        {
            Hit = hit;
            Contact = contact;
            HasImpact = hasImpact;
            Position = position;
            Rotation = rotation;
            Scale = scale;
        }

        #endregion

        #endregion
    }
}
