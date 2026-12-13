using UnityEditor;
using UnityEditor.SceneManagement;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Saves the prefab ID used by the dish clash filter in Play and builds.</summary>
    internal static class DegradationAudioAuthoring
    {
        #region Methods
        #region Binding

        /// <summary>Writes the containing prefab's GUID during Apply.</summary>
        /// <param name="feature">Degradation interaction receiving the applied configuration.</param>
        internal static void Bind(ObjectDegradation feature)
        {
            // Prefab Mode uses a separate scene, so read its asset path from the stage.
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
