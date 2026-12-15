using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Stores where an output appears relative to the dispenser root.</summary>
    [Serializable]
    public sealed class DispenserOutlet
    {
        #region Fields

        [Tooltip("Point where the output appears, relative to the dispenser root.")]
        public Vector3 Position;
        [Tooltip("Local output rotation in degrees. The preview arrow points along its forward axis.")]
        public Vector3 Rotation;

        #endregion

        #region Properties

        /// <summary>Whether the outlet position and rotation are finite.</summary>
        public bool IsValid => InteractionValues.Finite(Position) && InteractionValues.Finite(Rotation);

        #endregion
    }
}
