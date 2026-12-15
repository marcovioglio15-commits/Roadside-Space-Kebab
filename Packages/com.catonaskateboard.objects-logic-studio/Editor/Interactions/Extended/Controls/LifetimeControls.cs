using CatOnASkateboard.StudioIdentity.Editor;
using UnityEditor;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Shows Deathbox and Presence Cap settings in the object and preset editors.</summary>
    internal static class LifetimeControls
    {
        #region Methods
        #region Configuration

        /// <summary>Shows the layers, respawn, and scan timing for a deathbox.</summary>
        /// <param name="settings">Deathbox settings in the draft.</param>
        internal static void Deathbox(SerializedProperty settings)
        {
            HoverControls.Field(settings, "Layers");
            HoverControls.Field(settings, "AffectPlayer");
            HoverControls.Field(settings, "AffectStatic");
            HoverControls.Field(settings, "QueryInterval");
        }

        /// <summary>Shows the count limit and offers a flag picker when the object uses selected flags.</summary>
        /// <param name="settings">Presence Cap settings in the draft.</param>
        internal static void PresenceCap(SerializedProperty settings)
        {
            HoverControls.Field(settings, "Maximum");
            HoverControls.Field(settings, "IncludeFixedObjects");
            HoverControls.Field(settings, "UseOwnFlags");
            if (!settings.FindPropertyRelative("UseOwnFlags").boolValue && ObjectGroupScope.Allows(settings.FindPropertyRelative("Flags")))
                ObjectFlagSelector.Draw(settings.FindPropertyRelative("Flags"));
            HoverControls.Field(settings, "OffscreenDelay");
        }

        #endregion
        #endregion
    }
}
