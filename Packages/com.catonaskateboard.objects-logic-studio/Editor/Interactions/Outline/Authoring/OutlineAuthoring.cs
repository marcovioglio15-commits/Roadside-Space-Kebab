using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Saves the item's outline renderers and installs the shared render pass.</summary>
    internal static class OutlineAuthoring
    {
        #region Methods

        #region Setup

        /// <summary>Refreshes the prefab's renderer list and checks the URP setup.</summary>
        /// <param name="outline">Outline card in the open prefab.</param>
        internal static void Rebuild(ObjectOutline outline)
        {
            Collect(outline, true);
            OutlinePipelineAuthoring.Prepare();
        }

        /// <summary>Stores the list of mesh renderers owned by the item.</summary>
        /// <param name="outline">Outline card that receives the list.</param>
        /// <param name="recordUndo">True to record the change for Undo on a live component.</param>
        internal static void Collect(ObjectOutline outline, bool recordUndo)
        {
            // Nested items supply their own outlines until they join an assembly.
            Renderer[] sources = outline.CollectRenderers();
            using SerializedObject data = new SerializedObject(outline);
            SerializedProperty renderers = data.FindProperty("renderers");
            renderers.arraySize = sources.Length;
            for (int index = 0; index < sources.Length; index++)
                renderers.GetArrayElementAtIndex(index).objectReferenceValue = sources[index];
            if (recordUndo)
                data.ApplyModifiedProperties();
            else
                data.ApplyModifiedPropertiesWithoutUndo();
        }

        #endregion

        #endregion
    }
}
