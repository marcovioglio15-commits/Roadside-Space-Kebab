using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Chooses between changing the container's look and showing copies of the contents.</summary>
    public enum InventoryFillMode { Appearance, ActualItemFill }

    /// <summary>Sets the pose for one visible piece inside the container.</summary>
    [Serializable]
    public sealed class InventoryFillMagnet
    {
        #region Fields

        [Tooltip("Local position of the displayed piece inside the container.")]
        public Vector3 Position;
        [Tooltip("Local rotation of the displayed piece in degrees.")]
        public Vector3 Rotation;
        [Tooltip("Relative scale of the displayed piece.")]
        public Vector3 Scale = Vector3.one;

        #endregion
    }

    /// <summary>Sets the visual models and slots for one fill step.</summary>
    [Serializable]
    public sealed class InventoryItemFill
    {
        #region Fields

        [Header("Actual Item Fill")]
        [Tooltip("Optional model for this ingredient. Leave empty to copy the item's meshes and materials.")]
        public GameObject VisualPrefab;
        [Tooltip("One slot per visible piece. The first slots fill first.")]
        public InventoryFillMagnet[] Magnets = Array.Empty<InventoryFillMagnet>();

        #endregion

        #region Methods

        #region Validation

        /// <summary>Checks that this fill step has enough slots with valid poses.</summary>
        /// <param name="count">Number of items needed to activate this step.</param>
        /// <param name="warning">Receives an unusable layout or model reference.</param>
        /// <returns>True when the model and all slot poses can be used.</returns>
        internal bool TryValidate(int count, out string warning)
        {
            warning = "Add one slot per item at this step. Use valid poses, positive scales and a prefab for the optional model.";
            if (Magnets == null || Magnets.Length < Mathf.Max(1, count) || VisualPrefab != null && VisualPrefab.scene.IsValid())
                return false;
            foreach (InventoryFillMagnet magnet in Magnets)
                if (magnet == null || !InteractionValues.Finite(magnet.Position) || !InteractionValues.Finite(magnet.Rotation)
                    || !InteractionValues.Finite(magnet.Scale) || magnet.Scale.x <= 0f || magnet.Scale.y <= 0f || magnet.Scale.z <= 0f)
                    return false;
            warning = string.Empty;
            return true;
        }

        #endregion

        #endregion
    }
}
