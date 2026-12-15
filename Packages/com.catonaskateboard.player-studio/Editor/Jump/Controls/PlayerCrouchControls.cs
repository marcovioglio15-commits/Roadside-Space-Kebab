using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Shows crouch controls in the locomotion preset and Player Studio draft.</summary>
    internal static class PlayerCrouchControls
    {
        #region Methods
        #region Drawing

        /// <summary>Shows crouch size, speed, and clearance settings when crouch is enabled.</summary>
        /// <param name="settings">Serialized crouch settings in a preset or a window draft.</param>
        internal static void Draw(SerializedProperty settings)
        {
            Field(settings, "Enabled");
            if (!settings.FindPropertyRelative("Enabled").boolValue)
                return;
            Field(settings, "Toggle");
            Field(settings, "HeightRatio");
            Field(settings, "SpeedMultiplier");
            Field(settings, "Transition");
            Field(settings, "LowerCamera");
            Field(settings, "AllowJump");
            Field(settings, "ClearanceLayers");
        }

        /// <summary>Draws the Crouch foldout and saves edits to the window draft.</summary>
        /// <param name="owner">Window that owns the locomotion draft.</param>
        /// <param name="sections">Saved foldout state.</param>
        /// <returns>True when a crouch setting changed.</returns>
        internal static bool Draw(Object owner, PlayerStudioSections sections)
        {
            using SerializedObject data = new SerializedObject(owner);
            if (sections.Draw("Locomotion.Crouch", "Crouch"))
                using (new StudioFieldLayout.SectionScope(1))
                    Draw(data.FindProperty("state.Locomotion.crouch"));
            return data.ApplyModifiedProperties();
        }

        /// <summary>Uses the shared field control with the preset's tooltip and slider range.</summary>
        /// <param name="settings">Parent settings.</param>
        /// <param name="name">Field to display.</param>
        private static void Field(SerializedProperty settings, string name)
        {
            StudioFieldGUI.PropertyField(settings.FindPropertyRelative(name));
        }

        #endregion
        #endregion
    }
}
