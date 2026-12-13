using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Puts down a carried object using the Drop card's release settings.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(ObjectGrab))]
    [AddComponentMenu("Objects Logic Studio/Object Drop")]
    public sealed class ObjectDrop : ObjectRelease
    {
        #region Properties

        /// <summary>Identifies the Drop card in the interaction stack.</summary>
        public override SingleInteractionKind Kind => SingleInteractionKind.Drop;

        #endregion
    }
}
