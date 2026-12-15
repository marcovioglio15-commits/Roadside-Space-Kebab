using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Names extended interactions for the workspace and runtime filters.</summary>
    public enum ExtendedInteractionKind { 
        ModifyByContact, 
        Dialogue, 
        Outline, 
        Unlock, 
        AssemblyStation, 
        AssemblyProduct, 
        SpawnManagement, 
        Slice, 
        PlayAmbient, 
        AvailableOrders, 
        ObjectDegradation, 
        GravityGenerator, 
        ElasticDeformation, 
        DirtTrail, 
        SpraySauce, 
        Deathbox, 
        PresenceCap,
        Knockback,
        TemporaryWeapon
    }

    /// <summary>Requires an Object Item and exposes validation and scene guides for extended interactions.</summary>
    [RequireComponent(typeof(ObjectItem))]
    public abstract class ObjectExtendedInteraction : ObjectInteraction
    {
        #region Serialized Fields

        [Header("Debug")]
        [Tooltip("Draw the interaction's range or contact bounds when the object is selected.")]
        [SerializeField]
        private bool drawGizmos = true;

        #endregion

        #region Properties

        /// <summary>Feature represented by this component.</summary>
        public abstract ExtendedInteractionKind Kind { get; }
        /// <summary>Whether to show the selected interaction's scene guides.</summary>
        public bool DrawGizmos => drawGizmos;

        #endregion

        #region Methods

        #region Validation

        /// <summary>Checks configured dependencies before activation or an editor Apply.</summary>
        /// <param name="warning">First missing or invalid setting.</param>
        /// <returns>True if the settings and required components pass validation.</returns>
        public abstract bool TryValidate(out string warning);

        #endregion

        #endregion
    }
}
