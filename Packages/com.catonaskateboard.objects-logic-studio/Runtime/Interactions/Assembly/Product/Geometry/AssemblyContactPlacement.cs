using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Keeps an accidental ingredient in contact while the supporting ingredient settles.</summary>
    internal readonly struct AssemblyContactPlacement
    {
        #region State

        private readonly Pose local;

        #endregion
        #region Properties

        /// <summary>Ingredient that supplied the contact mesh.</summary>
        internal Transform Support { get; }
        /// <summary>Distance squared from the original collision pose to the mesh.</summary>
        internal float DistanceSquared { get; }

        #endregion
        #region Methods

        /// <summary>Records the point on the visible surface in the supporting ingredient's coordinates.</summary>
        /// <param name="support">Transform of the ingredient that was touched.</param>
        /// <param name="piece">Incoming ingredient's transform at the time of contact.</param>
        /// <param name="offset">World translation to the exact visible surface.</param>
        internal AssemblyContactPlacement(Transform support, Transform piece, Vector3 offset)
        {
            Support = support;
            DistanceSquared = offset.sqrMagnitude;
            local = new Pose(support.InverseTransformPoint(piece.position + offset), Quaternion.Inverse(support.rotation) * piece.rotation);
        }

        /// <summary>Places the piece on the same point of the supporting ingredient at its new pose.</summary>
        /// <param name="piece">Accidental ingredient to move.</param>
        internal void Place(Transform piece)
        {
            piece.SetPositionAndRotation(Support.TransformPoint(local.position), Support.rotation * local.rotation);
        }

        #endregion
    }
}
