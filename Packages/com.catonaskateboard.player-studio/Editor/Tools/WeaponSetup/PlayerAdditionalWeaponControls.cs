using UnityEditor;
using UnityEngine;
using CatOnASkateboard.StudioInput.Editor;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Shows how the additional weapon arm holds and switches carried objects.</summary>
    internal static class PlayerAdditionalWeaponControls
    {
        #region Methods
        #region Layout

        /// <summary>Shows only the layout and rotation settings used by the selected arm.</summary>
        /// <param name="data">Tools preset or draft being edited.</param>
        /// <param name="entry">Additional tool entry to edit.</param>
        internal static void Draw(SerializedObject data, SerializedProperty entry)
        {
            // Keep the model selector visible even when the arm cannot switch weapons.
            SerializedProperty model = entry.FindPropertyRelative("ArmModel");
            EditorGUILayout.PropertyField(model);
            SerializedProperty rotation = entry.FindPropertyRelative("WeaponRotation");
            EditorGUILayout.PropertyField(rotation);
            if (!rotation.boolValue)
                return;
            StudioInputActionMenu.Draw(data, entry.FindPropertyRelative("SwitchWeapon").propertyPath,
                "PlayerStudio.SwitchAdditional", PlayerAdditionalTool.SupportsSwitch);
            SerializedProperty fixedSlots = entry.FindPropertyRelative("FixedSlots");
            EditorGUILayout.PropertyField(fixedSlots);
            // Fixed slots use explicit parked positions. The other layout spaces them by radius.
            if (fixedSlots.boolValue)
            {
                SerializedProperty slots = entry.FindPropertyRelative("ParkedPositions");
                EditorGUI.BeginChangeCheck();
                int count = EditorGUILayout.IntSlider(new GUIContent("Parked Slots", "Number of places for carried weapons outside the firing slot."), slots.arraySize, 1, 11);
                if (EditorGUI.EndChangeCheck())
                    slots.arraySize = count;
                for (int index = 0; index < slots.arraySize; index++)
                    PlayerToolFields.Vector(slots.GetArrayElementAtIndex(index), -2f, 2f);
            }
            else
            {
                EditorGUILayout.PropertyField(entry.FindPropertyRelative("Capacity"));
                EditorGUILayout.PropertyField(entry.FindPropertyRelative("Radius"));
            }
            // Smoothing adds a response speed and a limit on how far rotation can lag.
            EditorGUILayout.PropertyField(entry.FindPropertyRelative("SwitchDuration"));
            SerializedProperty smoothing = entry.FindPropertyRelative("SmoothRotation");
            EditorGUILayout.PropertyField(smoothing);
            if (smoothing.boolValue)
            {
                EditorGUILayout.PropertyField(entry.FindPropertyRelative("RotationResponse"));
                EditorGUILayout.PropertyField(entry.FindPropertyRelative("MaximumRotationLag"));
            }
            if (model.objectReferenceValue != null)
                EditorGUILayout.PropertyField(entry.FindPropertyRelative("RotateArmModel"));
        }

        #endregion
        #endregion
    }
}
