using UnityEditor;
using UnityEngine;
using CatOnASkateboard.StudioInput.Editor;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Shows controls for the selected secondary arm layout.</summary>
    internal static class PlayerAdditionalWeaponControls
    {
        #region Methods
        #region Layout

        /// <summary>Exposes switch input, spacing and model motion for a rotating arm.</summary>
        /// <param name="data">Player tools configuration being edited.</param>
        /// <param name="entry">Selected additional tool entry.</param>
        internal static void Draw(SerializedObject data, SerializedProperty entry)
        {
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
            // The active pose is shared by both layouts.
            if (fixedSlots.boolValue)
            {
                SerializedProperty slots = entry.FindPropertyRelative("ParkedPositions");
                EditorGUI.BeginChangeCheck();
                int count = EditorGUILayout.IntSlider(new GUIContent("Parked Slots", slots.tooltip), slots.arraySize, 1, 11);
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
