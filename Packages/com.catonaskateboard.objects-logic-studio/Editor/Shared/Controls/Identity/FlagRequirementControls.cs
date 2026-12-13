using CatOnASkateboard.StudioColors.Editor;
using System;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Draws flags, groups and quantities for recipes and consumption checks.</summary>
    internal static class FlagRequirementControls
    {
        #region Methods

        #region Drawing

        /// <summary>Draws flag requirements and the quantity needed for each.</summary>
        /// <param name="requirements">Rows with a flag list and unit count.</param>
        /// <param name="addLabel">Label for adding a requirement.</param>
        /// <param name="optional">True if a recipe ingredient can be marked optional.</param>
        /// <param name="drawFlag">Custom flag picker. Null uses the Studio Identity picker.</param>
        internal static void Draw(SerializedProperty requirements, string addLabel, bool optional, Action<SerializedProperty> drawFlag = null)
        {
            DrawRows(requirements, addLabel, "Flags", optional, drawFlag ?? ExtendedInteractionControls.Flag);
        }

        /// <summary>Draws named group requirements and the quantity needed for each.</summary>
        /// <param name="requirements">Rows with a group name and unit count.</param>
        /// <param name="drawGroup">Selector for the row's group name.</param>
        internal static void DrawGroups(SerializedProperty requirements, Action<SerializedProperty> drawGroup)
        {
            DrawRows(requirements, "+ Add Consumed Group", "Group", false, drawGroup);
        }

        /// <summary>Draws the identity picker and quantity field and labels invalid counts.</summary>
        /// <param name="requirements">Serialized requirement rows.</param>
        /// <param name="addLabel">Caption for adding another row.</param>
        /// <param name="identityField">Name of the flag list or group field in each row.</param>
        /// <param name="optional">True to show the Optional checkbox.</param>
        /// <param name="drawIdentity">Picker for a flag list or a group name.</param>
        private static void DrawRows(SerializedProperty requirements, string addLabel, string identityField, bool optional,
            Action<SerializedProperty> drawIdentity)
        {
            for (int index = 0; index < requirements.arraySize; index++)
            {
                SerializedProperty requirement = requirements.GetArrayElementAtIndex(index);
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        drawIdentity(requirement.FindPropertyRelative(identityField));
                        if (GUILayout.Button(new GUIContent("−", "Remove this requirement."), GUILayout.Width(28f)))
                        {
                            requirements.DeleteArrayElementAtIndex(index);
                            break;
                        }
                    }
                    SerializedProperty count = requirement.FindPropertyRelative("Count");
                    ObjectNumericFields.Draw(count, new GUIContent("Quantity", count.tooltip));
                    if (optional)
                        HoverControls.Field(requirement, "Optional");
                    if (count.intValue <= 0)
                        EditorGUILayout.LabelField("Quantity must be a positive whole number.", EditorStyles.miniLabel);
                }
            }
            if (StudioButton.Draw(new GUIContent(addLabel, "Add a requirement with a unit count.")))
            {
                // Start with an empty identity and one unit.
                requirements.arraySize++;
                SerializedProperty added = requirements.GetArrayElementAtIndex(requirements.arraySize - 1);
                SerializedProperty identity = added.FindPropertyRelative(identityField);
                if (identity.isArray)
                    identity.arraySize = 0;
                else
                    identity.stringValue = string.Empty;
                added.FindPropertyRelative("Count").intValue = 1;
                if (optional)
                    added.FindPropertyRelative("Optional").boolValue = false;
            }
        }

        #endregion

        #endregion
    }
}
