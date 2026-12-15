using CatOnASkateboard.StudioColors.Editor;
using CatOnASkateboard.StudioIdentity.Editor;
using CatOnASkateboard.StudioIdentity;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Draws the optional flag change saved on an interaction card.</summary>
    internal static class InteractionFlagControls
    {
        #region Methods

        #region Drawing

        /// <summary>Shows the operation, moment and any flag the operation needs.</summary>
        /// <param name="settings">Flag change settings in the card draft.</param>
        /// <param name="sections">Foldouts in the current editor.</param>
        internal static void Draw(SerializedProperty settings, ObjectStudioSections sections)
        {
            if (!sections.Draw("Identity Change", "Change the item's flags when the card starts or completes.", settings))
                return;
            using StudioIndentScope sectionIndent = new StudioIndentScope();
            HoverControls.Field(settings, "Enabled");
            if (!settings.FindPropertyRelative("Enabled").boolValue)
                return;
            HoverControls.Field(settings, "Operation");
            if (settings.FindPropertyRelative("Operation").enumValueIndex != (int)ObjectFlagOperation.Clear)
                ObjectFlagSelector.Draw(settings.FindPropertyRelative("Flag"));
            HoverControls.Field(settings, "Moment");
        }

        #endregion

        #endregion
    }
}
