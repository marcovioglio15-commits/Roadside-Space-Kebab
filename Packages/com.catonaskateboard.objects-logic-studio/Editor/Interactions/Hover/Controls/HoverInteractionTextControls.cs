using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Draws the rules that can replace the default Hover text.</summary>
    internal static class HoverInteractionTextControls
    {
        #region Methods

        #region Drawing

        /// <summary>Shows the rules in match order and lets each pick a card on the item.</summary>
        /// <param name="rules">Text rules to edit.</param>
        /// <param name="sections">Saved foldout state.</param>
        internal static void Draw(SerializedProperty rules, ObjectStudioSections sections)
        {
            if (!sections.Draw("Interaction Labels", "Show the first matching label. Use Hover Text if none match.", rules))
                return;
            using StudioIndentScope indent = new StudioIndentScope();
            // Stop drawing old entries after a rule moves or is removed.
            for (int index = 0; index < rules.arraySize; index++)
            {
                SerializedProperty rule = rules.GetArrayElementAtIndex(index);
                if (StudioArrayGUI.Header(rules, index, new GUIContent("Label " + (index + 1), rules.tooltip)))
                    break;
                if (!rule.isExpanded)
                    continue;
                LocalInteractionMenu.Draw(rule.FindPropertyRelative("Source"), includeAnimations: true, excludeHover: true);
                HoverControls.Field(rule, "Condition");
                HoverControls.Field(rule, "Text");
            }
            StudioArrayGUI.Add(rules, "Add Label Rule", () => new HoverInteractionText());
        }

        #endregion

        #endregion
    }
}
