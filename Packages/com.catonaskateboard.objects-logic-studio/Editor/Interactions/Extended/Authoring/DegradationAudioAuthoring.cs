using UnityEditor;
using UnityEditor.SceneManagement;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Saves a stable prefab asset ID used by collision filters in player builds.</summary>
    internal static class DegradationAudioAuthoring
    {
        #region Methods
        #region Binding

        /// <summary>Binds the containing prefab when the interaction's settings are applied.</summary>
        /// <param name="feature">Degradation interaction receiving the applied configuration.</param>
        internal static void Bind(ObjectDegradation feature)
        {
            // Prefab Mode and direct asset editing resolve to the same persistent source.
            PrefabStage stage = PrefabStageUtility.GetPrefabStage(feature.gameObject);
            string path = stage != null ? stage.assetPath : AssetDatabase.GetAssetPath(feature);
            if (string.IsNullOrEmpty(path))
                return;
            using SerializedObject data = new SerializedObject(feature);
            data.FindProperty("prefabId").stringValue = AssetDatabase.AssetPathToGUID(path);
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        #endregion
        #endregion
    }
}
