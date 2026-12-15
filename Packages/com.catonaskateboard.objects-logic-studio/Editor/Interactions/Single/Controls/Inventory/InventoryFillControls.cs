using CatOnASkateboard.StudioColors.Editor;
using CatOnASkateboard.StudioIdentity.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Edits how storage and supply change as their item count changes.</summary>
    internal static class InventoryFillControls
    {
        #region Methods

        #region Drawing

        /// <summary>Draws the look and flag settings for each item-count threshold.</summary>
        /// <param name="steps">Fill steps in the draft.</param>
        /// <param name="sections">Foldouts in the workspace or Inspector.</param>
        /// <param name="title">Heading for this list.</param>
        /// <param name="allowItemFill">True when this container can show copies of the items it holds.</param>
        internal static void Draw(SerializedProperty steps, ObjectStudioSections sections, string title, bool allowItemFill = false)
        {
            if (!sections.Draw(title, steps.tooltip, steps))
                return;
            using StudioIndentScope indent = new StudioIndentScope();
            for (int index = 0; index < steps.arraySize; index++)
            {
                SerializedProperty step = steps.GetArrayElementAtIndex(index);
                using (new EditorGUILayout.HorizontalScope())
                {
                    step.isExpanded = StudioArrayGUI.Foldout(step, new GUIContent("At least "
                        + step.FindPropertyRelative("Count").intValue + " items", "The highest reached count picks the current fill step."));
                    if (GUILayout.Button(new GUIContent("−", "Remove this fill step."), GUILayout.Width(26f)))
                    {
                        steps.DeleteArrayElementAtIndex(index);
                        break;
                    }
                }
                if (!step.isExpanded)
                    continue;
                using StudioIndentScope rowIndent = new StudioIndentScope();
                HoverControls.Field(step, "Count");
                SerializedProperty mode = step.FindPropertyRelative("Mode");
                if (allowItemFill || mode.enumValueIndex == (int)InventoryFillMode.ActualItemFill)
                    HoverControls.Field(step, "Mode");
                if (mode.enumValueIndex == (int)InventoryFillMode.ActualItemFill)
                    InventoryFillMagnetControls.Draw(step);
                else
                    ItemAppearanceControls.Draw(step.FindPropertyRelative("Appearance"));
                SerializedProperty flags = step.FindPropertyRelative("Flags");
                HoverControls.Field(flags, "Mode", "Flag Update Mode");
                if (flags.FindPropertyRelative("Mode").enumValueIndex == (int)InventoryFlagMode.KeepBase)
                    continue;
                ObjectFlagSelector.Draw(flags.FindPropertyRelative("Flags"));
                if (flags.FindPropertyRelative("Mode").enumValueIndex == (int)InventoryFlagMode.AddRemove)
                    ObjectFlagSelector.Draw(flags.FindPropertyRelative("Remove"));
            }
            if (StudioButton.Draw(new GUIContent("+ Add Fill Step", "Set a new item count and how the container looks at that count.")))
            {
                steps.arraySize++;
                steps.GetArrayElementAtIndex(steps.arraySize - 1).boxedValue = new InventoryFillStep();
                steps.GetArrayElementAtIndex(steps.arraySize - 1).isExpanded = true;
            }
        }

        #endregion

        #endregion
    }
}
