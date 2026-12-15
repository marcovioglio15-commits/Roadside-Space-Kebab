using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Draws the visual effect that plays when a card starts.</summary>
    internal static class InteractionVfxControls
    {
        #region Methods

        #region Drawing

        /// <summary>Shows the effect prefab and the timing and placement options this card supports.</summary>
        /// <param name="settings">Effect settings in the draft.</param>
        /// <param name="sections">Foldouts in the current editor.</param>
        /// <param name="duration">Card duration in seconds, or zero if it has no fixed duration.</param>
        /// <param name="contact">True if the effect can appear on the item that made contact.</param>
        internal static void Draw(SerializedProperty settings, ObjectStudioSections sections, float duration, bool contact = false)
        {
            if (!sections.Draw("Start VFX", "Play an effect when this card starts.", settings))
                return;
            using StudioIndentScope indent = new StudioIndentScope();
            HoverControls.Field(settings, "Enabled");
            if (!settings.FindPropertyRelative("Enabled").boolValue)
                return;
            TransferInteractionControls.Prefab(settings.FindPropertyRelative("Prefab"));
            SerializedProperty automatic = settings.FindPropertyRelative("AutoTiming");
            // A saved automatic choice stays visible so it can be fixed if the duration is removed.
            if (duration > 0f || automatic.boolValue)
                HoverControls.Field(settings, "AutoTiming");
            if (!automatic.boolValue)
                HoverControls.Field(settings, "Duration");
            else if (duration > 0f)
                StudioFieldGUI.ReadOnly("Effect Duration", duration.ToString("0.###") + " s", EditorStyles.miniLabel);
            else
                EditorGUILayout.LabelField("This card has no fixed duration. Set the effect time manually.", EditorStyles.miniLabel);
            if (contact)
                HoverControls.Field(settings, "OnContactObject");
            HoverControls.Field(settings, "FollowObject", "Follow Target");
            HoverControls.Field(settings, "Position");
            HoverControls.Field(settings, "Rotation");
            HoverControls.Field(settings, "Scale");
        }

        #endregion

        #endregion
    }
}
