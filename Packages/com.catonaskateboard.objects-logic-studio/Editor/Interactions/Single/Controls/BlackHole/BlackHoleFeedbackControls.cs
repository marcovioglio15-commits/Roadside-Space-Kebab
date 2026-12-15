using CatOnASkateboard.PlayerStudio;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Draws the camera rumble and air particle settings for Black Hole.</summary>
    internal static class BlackHoleFeedbackControls
    {
        #region Methods
        #region Drawing

        /// <summary>Shows separate sections for camera rumble and air particles.</summary>
        /// <param name="settings">Black Hole draft.</param>
        /// <param name="source">Ejector that owns the air particles.</param>
        /// <param name="sections">Saved foldout state.</param>
        internal static void Draw(SerializedProperty settings, GameObject source, ObjectStudioSections sections)
        {
            if (sections.Draw("Black Hole Camera Rumble", "Shake the camera while the player is within range.", settings, "Rumble"))
                using (new StudioIndentScope())
                    Rumble(settings.FindPropertyRelative("Rumble"), sections);
            if (sections.Draw("Black Hole Air Suction", "Move existing particles toward the destination during the pull.", settings, "Air", "AirPath", "AirSpeed"))
                using (new StudioIndentScope())
                {
                    HoverControls.Field(settings, "Air", "Enabled");
                    if (settings.FindPropertyRelative("Air").boolValue)
                        Air(settings, source);
                }
        }

        /// <summary>Shows the rumble settings used by the selected timing options.</summary>
        /// <param name="settings">Camera rumble draft.</param>
        /// <param name="sections">Saved foldout state.</param>
        private static void Rumble(SerializedProperty settings, ObjectStudioSections sections)
        {
            HoverControls.Field(settings, "Enabled", "Camera Rumble");
            if (!settings.FindPropertyRelative("Enabled").boolValue)
                return;
            // Skip motion settings when no part of the pull uses camera rumble.
            BlackHoleControls.Fields(settings, "AtStart", "Sustained", "AtEnd");
            if (!settings.FindPropertyRelative("AtStart").boolValue && !settings.FindPropertyRelative("Sustained").boolValue
                && !settings.FindPropertyRelative("AtEnd").boolValue)
                return;
            HoverControls.Field(settings, "Range");
            if (settings.FindPropertyRelative("AtStart").boolValue || settings.FindPropertyRelative("AtEnd").boolValue)
                HoverControls.Field(settings, "PulseDuration");
            if (sections.Draw("Black Hole Rumble Motion", "Set the speed and size of the shake.", settings, "Frequency", "Position", "Rotation", "CustomWave", "Wave"))
                using (new StudioIndentScope())
                {
                    HoverControls.Field(settings, "Frequency");
                    BlackHoleControls.Vector(settings, "Position", 0f, 0.3f);
                    BlackHoleControls.Vector(settings, "Rotation", 0f, 10f);
                    HoverControls.Field(settings, "CustomWave");
                    if (settings.FindPropertyRelative("CustomWave").boolValue)
                        HoverControls.Field(settings, "Wave");
                }
        }

        /// <summary>Links an existing particle system or creates one in the open prefab.</summary>
        /// <param name="settings">Black Hole draft.</param>
        /// <param name="source">Ejector that owns the particle system.</param>
        private static void Air(SerializedProperty settings, GameObject source)
        {
            // Store a path inside the prefab so the link also works on scene instances.
            SerializedProperty path = settings.FindPropertyRelative("AirPath");
            Transform branch = source != null ? PlayerHierarchy.Resolve(source.transform, path.stringValue) : null;
            ParticleSystem current = branch != null ? branch.GetComponent<ParticleSystem>() : null;
            ParticleSystem selected = (ParticleSystem)StudioFieldGUI.ObjectField(new GUIContent("Air Particles", path.tooltip), current, typeof(ParticleSystem), true);
            if (selected != current && selected != null && source != null && selected.transform.IsChildOf(source.transform))
                path.stringValue = AnimationUtility.CalculateTransformPath(selected.transform, source.transform);
            using (new EditorGUI.DisabledScope(source == null || EditorUtility.IsPersistent(source) || Application.isPlaying))
                if (current == null && StudioButton.Draw(new GUIContent("Prepare Air Effect", "Create particles in the open prefab. Save the prefab, then apply the Eject settings.")))
                {
                    ParticleSystem created = BlackHoleAirAuthoring.Build(source, (BlackHoleSettings)settings.boxedValue);
                    path.stringValue = AnimationUtility.CalculateTransformPath(created.transform, source.transform);
                }
            HoverControls.Field(settings, "AirSpeed");
        }

        #endregion
        #endregion
    }
}
