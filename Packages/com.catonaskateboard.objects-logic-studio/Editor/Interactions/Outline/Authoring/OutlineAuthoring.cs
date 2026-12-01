using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Collects original renderers and prepares the shared pipeline effect before Play.</summary>
    internal static class OutlineAuthoring
    {
        #region Methods

        #region Setup

        /// <summary>Refreshes original source references without creating shell geometry.</summary>
        /// <param name="outline">Outline in a prefab workspace.</param>
        internal static void Rebuild(ObjectOutline outline)
        {
            Collect(outline, true);
            OutlinePipelineAuthoring.Prepare();
        }

        /// <summary>Updates the renderer references stored inside the destination prefab.</summary>
        /// <param name="outline">Outline receiving its own renderer references.</param>
        /// <param name="recordUndo">Whether to track edits to a live component.</param>
        internal static void Collect(ObjectOutline outline, bool recordUndo)
        {
            // Nested items keep their independent interactions until explicitly joined by assembly.
            Renderer[] sources = outline.CollectRenderers();
            using (SerializedObject data = new SerializedObject(outline))
            {
                SerializedProperty renderers = data.FindProperty("renderers");
                renderers.arraySize = sources.Length;
                for (int index = 0; index < sources.Length; index++)
                    renderers.GetArrayElementAtIndex(index).objectReferenceValue = sources[index];
                if (recordUndo)
                    data.ApplyModifiedProperties();
                else
                    data.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        #endregion

        #endregion
    }
}
