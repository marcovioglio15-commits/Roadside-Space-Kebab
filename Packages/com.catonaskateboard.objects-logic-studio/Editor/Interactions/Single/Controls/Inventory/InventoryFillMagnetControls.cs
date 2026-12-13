using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Edits the positions of items displayed inside a container.</summary>
    internal static class InventoryFillMagnetControls
    {
        #region Methods

        #region Drawing

        /// <summary>Shows the model and the placement of each visible item at this fill step.</summary>
        /// <param name="step">Fill step using Actual Item Fill.</param>
        internal static void Draw(SerializedProperty step)
        {
            SerializedProperty fill = step.FindPropertyRelative("ItemFill");
            HoverControls.Field(fill, "VisualPrefab");
            if (step.serializedObject.targetObject is ObjectWorkspace workspace
                && StudioButton.Draw(new GUIContent("Fill Magnet Layout", "Move, rotate and scale visible units inside the container.")))
            {
                int threshold = step.FindPropertyRelative("Count").intValue;
                step.serializedObject.ApplyModifiedProperties();
                AssemblyPreviewWindow.OpenFill(workspace, threshold);
            }

            // Each magnet can be edited directly here or in the preview.
            SerializedProperty magnets = fill.FindPropertyRelative("Magnets");
            for (int index = 0; index < magnets.arraySize; index++)
            {
                SerializedProperty magnet = magnets.GetArrayElementAtIndex(index);
                if (StudioArrayGUI.Header(magnets, index, new GUIContent("Fill Unit " + (index + 1), magnets.tooltip)))
                    break;
                if (magnet.isExpanded)
                    Pose(magnet);
            }
            StudioArrayGUI.Add(magnets, "Add Fill Magnet", () => new InventoryFillMagnet());
        }

        /// <summary>Draws position, rotation and optional scale for one fill magnet.</summary>
        /// <param name="magnet">Fill magnet being edited.</param>
        /// <param name="scale">True when this layout supports changing item size.</param>
        internal static void Pose(SerializedProperty magnet, bool scale = true)
        {
            StudioVectorControls.Draw(magnet.FindPropertyRelative("Position"), -1f, 1f);
            StudioVectorControls.Draw(magnet.FindPropertyRelative("Rotation"), -360f, 360f);
            if (scale)
                StudioVectorControls.Draw(magnet.FindPropertyRelative("Scale"), 0.01f, 5f);
        }

        #endregion

        #endregion
    }
}
