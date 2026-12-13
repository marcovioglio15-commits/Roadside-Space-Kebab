using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Stores the point and triangle a drop hit. The triangle weights let a mark follow the mesh.</summary>
    internal struct SpraySurfaceHit
    {
        internal SpraySurface Surface;
        internal int Triangle;
        internal Vector3 Barycentric;
        internal Vector3 Point;
        internal Vector3 Normal;
        internal float Distance;
    }
}
