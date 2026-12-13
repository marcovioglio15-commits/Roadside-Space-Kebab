using StudioGUI = CatOnASkateboard.StudioColors.Editor.StudioFieldGUI;
using CatOnASkateboard.StudioColors.Editor;
using CatOnASkateboard.StudioIdentity.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Draws the flag and collider requirements for a contact check.</summary>
    internal static class FlagContactControls
    {
        #region Methods

        #region Drawing

        /// <summary>Shows flags, tolerance and trigger options when contact is required.</summary>
        /// <param name="settings">Contact requirement in the draft.</param>
        internal static void Draw(SerializedProperty settings)
        {
            SerializedProperty enabled = settings.FindPropertyRelative("Enabled");
            enabled.boolValue = StudioGUI.Toggle(StudioFieldMenu.Value(enabled, new GUIContent("Require Contact", enabled.tooltip)), enabled.boolValue);
            if (!enabled.boolValue)
                return;
            SerializedProperty flags = settings.FindPropertyRelative("Flags");
            using StudioIndentScope indent = new StudioIndentScope();
            ObjectFlagSelector.Draw(flags, new GUIContent("Contact Flags", flags.tooltip));
            if (flags.arraySize > 1)
                HoverControls.Field(settings, "Match");
            HoverControls.Field(settings, "Tolerance");
            HoverControls.Field(settings, "IncludeTriggers");
        }

        #endregion

        #endregion
    }
}
