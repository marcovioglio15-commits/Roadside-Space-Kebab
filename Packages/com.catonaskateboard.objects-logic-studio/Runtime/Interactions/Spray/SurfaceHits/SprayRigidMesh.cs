using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Shares rigid geometry across renderers that use the same source mesh.</summary>
    internal sealed class SprayRigidMesh
    {
        internal readonly Mesh Source;
        internal readonly SprayMeshData Data;
        internal readonly SprayTriangleTree Tree;
        internal int Users;

        #region Methods
        /// <summary>Builds the ray test data once per mesh. If reading fails, later drops skip this mesh.</summary>
        /// <param name="source">Mesh shared by rigid renderers.</param>
        internal SprayRigidMesh(Mesh source)
        {
            Source = source;
            try
            {
                Data = new SprayMeshData(source);
                Tree = new SprayTriangleTree(Data);
            }
            catch (Exception exception) when (exception is UnityException or InvalidOperationException or ArgumentException)
            {
                Debug.LogWarning($"Spray Sauce could not read mesh '{source.name}'. Enable Read/Write on the mesh if the graphics device cannot expose its buffers.", source);
            }
        }
        #endregion
    }
}
