using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Edits continuous floating and opens the orbit center preview.</summary>
    internal static class GravityFloatControls
    {
        #region Methods

        #region Drawing

        /// <summary>Shows the settings used by the current float height and rotation mode.</summary>
        /// <param name="motion">Continuous floating properties.</param>
        internal static void Draw(SerializedProperty motion)
        {
            // Frequency matters only when the body moves up and down.
            HoverControls.Field(motion, "Height");
            if (motion.FindPropertyRelative("Height").floatValue > 0f)
                HoverControls.Field(motion, "Frequency");
            HoverControls.Field(motion, "Acceleration");
            HoverControls.Field(motion, "Rotation");
            switch ((GravityFloatRotation)motion.FindPropertyRelative("Rotation").enumValueIndex)
            {
                case GravityFloatRotation.Spin:
                    HoverControls.Field(motion, "SpinSpeed");
                    break;
                case GravityFloatRotation.Orbit:
                    HoverControls.Field(motion, "OrbitSpeed");
                    DrawCenters(motion);
                    break;
            }
        }

        /// <summary>Offers numeric orbit centers and a 3D layout when the object workspace is open.</summary>
        /// <param name="motion">Orbit settings containing the center list.</param>
        private static void DrawCenters(SerializedProperty motion)
        {
            if (motion.serializedObject.targetObject is ObjectWorkspace workspace
                && StudioButton.Draw(new GUIContent("Orbit Center Layout", "Move orbit centers and rotate their axes in the preview.")))
            {
                motion.serializedObject.ApplyModifiedProperties();
                OutletLayoutWindow.Open(workspace, ObjectPointLayout.OrbitCenters);
            }

            // Always show numeric fields, including when a standalone preset has no preview.
            SerializedProperty centers = motion.FindPropertyRelative("Centers");
            for (int index = 0; index < centers.arraySize; index++)
            {
                SerializedProperty center = centers.GetArrayElementAtIndex(index);
                if (StudioArrayGUI.Header(centers, index, new GUIContent("Orbit Center " + (index + 1), centers.tooltip)))
                    break;
                if (!center.isExpanded)
                    continue;
                StudioVectorControls.Draw(center.FindPropertyRelative("Position"), -20f, 20f);
                StudioVectorControls.Draw(center.FindPropertyRelative("Rotation"), -360f, 360f);
            }
            StudioArrayGUI.Add(centers, "Add Orbit Center", () => new GravityOrbitCenter());
        }

        #endregion

        #endregion
    }
}

