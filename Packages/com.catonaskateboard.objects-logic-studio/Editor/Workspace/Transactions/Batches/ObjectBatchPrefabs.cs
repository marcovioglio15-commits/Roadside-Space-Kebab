using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Finds project prefabs and their open stages for batch edits.</summary>
    internal static class ObjectBatchPrefabs
    {
        #region Methods
        #region Scope

        /// <summary>Lists Unity prefab asset paths in project path order.</summary>
        /// <returns>Native prefab paths inside Assets.</returns>
        internal static IEnumerable<string> Paths()
        {
            return AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath)
                .Where(path => path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase)).OrderBy(path => path, StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>Checks if the prefab to be edited is already open in Prefab Mode.</summary>
        /// <param name="path">Project-relative prefab path.</param>
        /// <returns>The matching stage, or null when Unity has no live copy.</returns>
        internal static PrefabStage Stage(string path)
        {
            PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
            return stage != null && stage.assetPath == path ? stage : null;
        }

        #endregion
        #endregion
    }
}
