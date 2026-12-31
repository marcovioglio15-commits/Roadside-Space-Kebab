using StudioGUI = CatOnASkateboard.StudioColors.Editor.StudioFieldGUI;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Draws the asset, material slots and local pose of a finished mesh part.</summary>
    internal static class AssemblyFinishedMeshControls
    {
        #region Methods

        /// <summary>Shows fields for the selected mesh part in the finished product layout.</summary>
        /// <param name="part">Part selected in the viewport or list.</param>
        internal static void Draw(SerializedProperty part)
        {
            SerializedProperty mesh = part.FindPropertyRelative(nameof(AssemblyFinishedMesh.Mesh));
            mesh.objectReferenceValue = StudioGUI.ObjectField(new GUIContent("Mesh", mesh.tooltip),
                mesh.objectReferenceValue, typeof(Mesh), false);
            if (mesh.objectReferenceValue is Mesh asset)
                DrawMaterials(part.FindPropertyRelative(nameof(AssemblyFinishedMesh.Materials)), asset.subMeshCount);
            DrawAxes(part.FindPropertyRelative(nameof(AssemblyFinishedMesh.Position)), "Position", -5f, 5f);
            DrawAxes(part.FindPropertyRelative(nameof(AssemblyFinishedMesh.Rotation)), "Rotation", -360f, 360f);
            DrawAxes(part.FindPropertyRelative(nameof(AssemblyFinishedMesh.Scale)), "Scale", 0.01f, 10f);
        }

        /// <summary>Edits one shared material or a slot for each submesh.</summary>
        /// <param name="materials">Material asset references on this part.</param>
        /// <param name="submeshes">Number of material slots in the selected mesh.</param>
        private static void DrawMaterials(SerializedProperty materials, int submeshes)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (materials.arraySize != 1 && GUILayout.Button(new GUIContent("Use One Material", "Use the first material for the whole mesh.")))
                    materials.arraySize = 1;
                if (submeshes > 1 && materials.arraySize != submeshes
                    && GUILayout.Button(new GUIContent("Use Submesh Slots", "Set materials separately for each submesh.")))
                    materials.arraySize = submeshes;
            }
            for (int index = 0; index < materials.arraySize; index++)
            {
                SerializedProperty material = materials.GetArrayElementAtIndex(index);
                material.objectReferenceValue = StudioGUI.ObjectField(
                    new GUIContent(materials.arraySize == 1 ? "Material" : $"Material {index + 1}", materials.tooltip),
                    material.objectReferenceValue, typeof(Material), false);
            }
        }

        /// <summary>Shows three sliders and keeps values already placed with handles editable.</summary>
        /// <param name="property">Local pose vector to edit.</param>
        /// <param name="label">Group name for the three axes.</param>
        /// <param name="minimum">Default lower slider bound.</param>
        /// <param name="maximum">Default upper slider bound.</param>
        private static void DrawAxes(SerializedProperty property, string label, float minimum, float maximum)
        {
            EditorGUILayout.LabelField(new GUIContent(label, property.tooltip), EditorStyles.miniBoldLabel);
            Vector3 value = property.vector3Value;
            for (int axis = 0; axis < 3; axis++)
            {
                float current = value[axis];
                // Keep the full value in view when the handles moved beyond the default range.
                float lower = float.IsFinite(current) && minimum < 0f ? Mathf.Min(minimum, current) : minimum;
                float upper = float.IsFinite(current) ? Mathf.Max(maximum, current) : maximum;
                value[axis] = StudioGUI.Slider(new GUIContent("XYZ"[axis].ToString(), property.tooltip), current, lower, upper);
            }
            property.vector3Value = value;
        }

        #endregion
    }
}
