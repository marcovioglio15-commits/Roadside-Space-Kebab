using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Prepares model imports so Elastic Deformation can read their vertices in Play Mode.</summary>
    internal static class ElasticAuthoring
    {
        #region Methods
        #region Preparation
        /// <summary>Enables Read/Write on the imported models used under the selected branch.</summary>
        /// <param name="root">Branch whose meshes should be prepared.</param>
        internal static void Prepare(GameObject root)
        {
            if (root == null)
                return;
            // One model can supply several meshes. Reimport it only once.
            HashSet<string> paths = new HashSet<string>();
            foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true))
                Collect(filter.sharedMesh, paths);
            foreach (SkinnedMeshRenderer skin in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                Collect(skin.sharedMesh, paths);
            foreach (string path in paths)
                if (AssetImporter.GetAtPath(path) is ModelImporter importer && !importer.isReadable)
                {
                    Undo.RecordObject(importer, "Prepare Elastic Mesh");
                    importer.isReadable = true;
                    importer.SaveAndReimport();
                }
        }
        /// <summary>Adds the asset path of an unreadable mesh for the import step.</summary>
        /// <param name="mesh">Mesh assigned to the renderer.</param>
        /// <param name="paths">Set of asset paths to check.</param>
        private static void Collect(Mesh mesh, HashSet<string> paths)
        {
            if (mesh != null && !mesh.isReadable)
                paths.Add(AssetDatabase.GetAssetPath(mesh));
        }
        #endregion
        #endregion
    }
}
