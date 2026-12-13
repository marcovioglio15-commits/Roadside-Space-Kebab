using StudioGUI = CatOnASkateboard.StudioColors.Editor.StudioFieldGUI;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Edits footsteps and collision sounds in the locomotion draft.</summary>
    internal static class PlayerAudioControls
    {
        #region Methods
        #region Drawing

        /// <summary>Shows active audio settings and saves edits to the Player Studio draft.</summary>
        /// <param name="owner">Player Studio window that owns the draft.</param>
        /// <param name="sections">Saved foldouts for the audio groups.</param>
        /// <param name="headTilt">Whether the applied camera supplies step timing.</param>
        /// <returns>True when a serialized audio setting changed.</returns>
        internal static bool Draw(Object owner, PlayerStudioSections sections, bool headTilt)
        {
            using SerializedObject data = new SerializedObject(owner);
            SerializedProperty audio = data.FindProperty("state.Locomotion.audio");
            if (sections.Draw("Locomotion.Footsteps", "Footsteps"))
                using (new StudioFieldLayout.SectionScope(1))
                {
                    Field(audio, "Footsteps", "Enabled");
                    if (audio.FindPropertyRelative("Footsteps").boolValue)
                    {
                        // Head Tilt provides step timing, so the fixed interval is only useful without it.
                        if (!headTilt)
                            Field(audio, "Interval");
                        Field(audio, "MinimumSpeed", "Min Speed");
                        Field(audio, "DefaultSurface", "Default Surface");
                        Field(audio, "Surfaces", "Surface Layers");
                    }
                }
            if (sections.Draw("Locomotion.ImpactAudio", "Collision Audio"))
                using (new StudioFieldLayout.SectionScope(1))
                {
                    SerializedProperty impact = audio.FindPropertyRelative("Collision");
                    Field(impact, "Enabled");
                    if (impact.FindPropertyRelative("Enabled").boolValue)
                    {
                        Field(impact, "MinimumSpeed", "Min Speed");
                        Field(impact, "Cooldown");
                    }
                }
            return data.ApplyModifiedProperties();
        }

        /// <summary>Draws an audio field with its saved tooltip and optional label.</summary>
        /// <param name="parent">Settings being edited.</param>
        /// <param name="name">Serialized field.</param>
        /// <param name="label">Label to show instead of the field's own name, if supplied.</param>
        private static void Field(SerializedProperty parent, string name, string label = null)
        {
            SerializedProperty property = parent.FindPropertyRelative(name);
            StudioGUI.PropertyField(property, new GUIContent(label ?? property.displayName, property.tooltip), true);
        }

        #endregion
        #endregion
    }
}
