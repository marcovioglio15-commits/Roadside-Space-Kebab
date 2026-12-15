using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Stores the triangle's three vertex indices and its material slot.</summary>
    internal readonly struct SprayTriangle
    {
        internal readonly int A;
        internal readonly int B;
        internal readonly int C;
        internal readonly int Slot;

        #region Methods
        /// <summary>Keeps the mesh's vertex order so the ray test can tell the front from the back.</summary>
        /// <param name="a">First vertex index.</param>
        /// <param name="b">Second vertex index.</param>
        /// <param name="c">Third vertex index.</param>
        /// <param name="slot">Submesh index used to look up the material.</param>
        internal SprayTriangle(int a, int b, int c, int slot) => (A, B, C, Slot) = (a, b, c, slot);
        #endregion
    }
}
