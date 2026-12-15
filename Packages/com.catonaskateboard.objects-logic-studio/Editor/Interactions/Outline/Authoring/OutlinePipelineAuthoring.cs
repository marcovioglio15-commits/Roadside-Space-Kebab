using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Installs the shared outline pass on project URP renderers.</summary>
    internal static class OutlinePipelineAuthoring
    {
        #region Methods

        #region Pipeline Setup

        /// <summary>Adds the Outline feature to URP renderer assets that do not have it yet.</summary>
        internal static void Prepare()
        {
            // Look under Assets when the Outline tool explicitly prepares the pipeline.
            foreach (string guid in AssetDatabase.FindAssets("t:UniversalRendererData", new[] { "Assets" }))
            {
                UniversalRendererData renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(AssetDatabase.GUIDToAssetPath(guid));
                bool exists = false;
                foreach (ScriptableRendererFeature feature in renderer.rendererFeatures)
                    exists |= feature is OutlineRendererFeature;
                if (exists)
                    continue;
                OutlineRendererFeature created = ScriptableObject.CreateInstance<OutlineRendererFeature>();
                created.name = "Objects Logic Studio Edge Glow";
                using (SerializedObject data = new SerializedObject(created))
                {
                    data.FindProperty("material").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(
                        "Packages/com.catonaskateboard.objects-logic-studio/Runtime/Shaders/Outline.mat");
                    data.ApplyModifiedPropertiesWithoutUndo();
                }
                Undo.RegisterCreatedObjectUndo(created, "Add object edge glow");
                Undo.RecordObject(renderer, "Add object edge glow");
                AssetDatabase.AddObjectToAsset(created, renderer);
                renderer.rendererFeatures.Add(created);
                // Save each feature's local asset ID where Unity can recover it on reload.
                using (SerializedObject data = new SerializedObject(renderer))
                {
                    SerializedProperty map = data.FindProperty("m_RendererFeatureMap");
                    map.arraySize = renderer.rendererFeatures.Count;
                    for (int index = 0; index < map.arraySize; index++)
                        if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(renderer.rendererFeatures[index], out string _, out long identity))
                            map.GetArrayElementAtIndex(index).longValue = identity;
                    data.ApplyModifiedPropertiesWithoutUndo();
                }
                renderer.SetDirty();
                EditorUtility.SetDirty(renderer);
                AssetDatabase.SaveAssetIfDirty(renderer);
            }
        }

        #endregion

        #endregion
    }
}
