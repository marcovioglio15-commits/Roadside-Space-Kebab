using UnityEditor;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Shows first-person Head Tilt settings in the camera preset and draft.</summary>
    internal static class PlayerHeadTiltControls
    {
        #region Methods

        #region Drawing

        /// <summary>Shows the controls used by enabled head motion and step variation.</summary>
        /// <param name="settings">Head Tilt block inside the Camera preset.</param>
        internal static void Draw(SerializedProperty settings)
        {
            PlayerPresetField.Draw(settings, "Enabled");
            if (!settings.FindPropertyRelative("Enabled").boolValue)
                return;
            PlayerPresetField.Draw(settings, "GroundedOnly");
            PlayerPresetField.Draw(settings, "StrideLength");
            PlayerPresetField.Draw(settings, "ReferenceSpeed");
            PlayerPresetField.Draw(settings, "Height");
            PlayerPresetField.Draw(settings, "SideAmplitude");
            PlayerPresetField.Draw(settings, "Lean");
            if (settings.FindPropertyRelative("Lean").floatValue > 0f)
                PlayerPresetField.Draw(settings, "RollAmplitude");
            PlayerPresetField.Draw(settings, "Response");
            PlayerPresetField.Draw(settings, "Irregular");
            // Variation rate and seed matter only when a variation amount is above zero.
            if (!settings.FindPropertyRelative("Irregular").boolValue)
                return;
            PlayerPresetField.Draw(settings, "AmplitudeVariation");
            PlayerPresetField.Draw(settings, "CadenceVariation");
            if (settings.FindPropertyRelative("AmplitudeVariation").floatValue > 0f
                || settings.FindPropertyRelative("CadenceVariation").floatValue > 0f)
            {
                PlayerPresetField.Draw(settings, "VariationRate");
                PlayerPresetField.Draw(settings, "Seed");
            }
        }

        #endregion

        #endregion
    }
}
