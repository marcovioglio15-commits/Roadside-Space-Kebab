using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Duplicates a preset asset so a single reference can use its own settings.</summary>
    internal static class ObjectPresetCopy
    {
        #region Methods

        #region Assets

        /// <summary>Asks where to save a copy of the selected preset.</summary>
        /// <typeparam name="T">Reusable preset type.</typeparam>
        /// <param name="source">Preset to copy.</param>
        /// <returns>The separate asset, or null when the file picker is cancelled.</returns>
        internal static T Save<T>(T source) where T : ScriptableObject
        {
            string path = EditorUtility.SaveFilePanelInProject("Copy preset", source.name + " Copy", "asset", "Save a separate preset for this reference.");
            if (string.IsNullOrEmpty(path))
                return null;
            path = AssetDatabase.GenerateUniqueAssetPath(path);
            T copy = Object.Instantiate(source);
            copy.name = System.IO.Path.GetFileNameWithoutExtension(path);
            AssetDatabase.CreateAsset(copy, path);
            // A copied group needs its own preview choices. Keep other linked assets shared.
            if (copy is ObjectGroupPreset group && group.Context != null)
            {
                group.Context = Object.Instantiate(group.Context);
                AssetDatabase.AddObjectToAsset(group.Context, copy);
            }
            EditorUtility.SetDirty(copy);
            AssetDatabase.SaveAssets();
            return copy;
        }

        #endregion

        #endregion
    }
}
