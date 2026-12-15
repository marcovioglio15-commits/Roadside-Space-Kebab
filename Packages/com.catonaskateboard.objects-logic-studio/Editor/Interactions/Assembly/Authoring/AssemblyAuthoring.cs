using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Sets up the inactive child used to prepare new products.</summary>
    internal static class AssemblyAuthoring
    {
        #region Methods

        #region Staging

        /// <summary>Creates or reconnects the staging child within the current prefab edit.</summary>
        /// <param name="station">Table that will use the child to spawn its product.</param>
        internal static void Prepare(ObjectAssemblyStation station)
        {
            InteractionStagingAuthoring.Prepare(station, "Assembly Staging");
        }

        #endregion

        #endregion
    }
}
