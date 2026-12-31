using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Places one static mesh in the finished product's local space.</summary>
    [Serializable]
    public sealed class AssemblyFinishedMesh
    {
        #region Fields

        [Header("Finished Mesh")]
        [Tooltip("Mesh asset shown when this finished product is selected.")]
        public Mesh Mesh;
        [Tooltip("Use one material for the whole mesh or one per submesh in slot order.")]
        public Material[] Materials = Array.Empty<Material>();
        [Tooltip("Offset from the product root in local metres.")]
        public Vector3 Position;
        [Tooltip("Rotation relative to the product root in degrees.")]
        public Vector3 Rotation;
        [Tooltip("Size multiplier relative to the product root on each axis.")]
        public Vector3 Scale = Vector3.one;

        #endregion

        #region Properties

        /// <summary>Whether the local transform can be drawn.</summary>
        internal bool HasValidPose => InteractionValues.Finite(Position) && InteractionValues.Finite(Rotation)
            && InteractionValues.Positive(Scale.x) && InteractionValues.Positive(Scale.y) && InteractionValues.Positive(Scale.z);

        #endregion

        #region Methods

        /// <summary>Checks that the mesh, its materials and local pose can be used after completion.</summary>
        /// <param name="warning">First field that needs attention.</param>
        /// <returns>True when the mesh part can be drawn.</returns>
        internal bool TryValidate(out string warning)
        {
            warning = "Assign a Mesh with at least one submesh.";
            if (Mesh == null || Mesh.subMeshCount == 0)
                return false;
            warning = "Assign one Material for the whole mesh or one for each submesh.";
            if (Materials == null || Materials.Length != 1 && Materials.Length != Mesh.subMeshCount)
                return false;
            foreach (Material material in Materials)
                if (material == null)
                    return false;
            warning = "Use finite Position and Rotation values and positive finite Scale on every axis.";
            if (!HasValidPose)
                return false;
            warning = string.Empty;
            return true;
        }

        #endregion
    }
}
