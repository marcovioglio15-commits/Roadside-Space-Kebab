using StudioGUI = CatOnASkateboard.StudioColors.Editor.StudioFieldGUI;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Shows the settings used by the selected camera mode and its active options.</summary>
    internal static class PlayerCameraControls
    {
        #region Methods

        #region Fields

        /// <summary>Draws the camera groups in a preset or the Player Studio draft.</summary>
        /// <param name="serialized">Camera preset properties owned by the caller.</param>
        /// <param name="sections">Saved foldouts for each camera group.</param>
        public static void Draw(SerializedObject serialized, PlayerStudioSections sections)
        {
            SerializedProperty settings = serialized.FindProperty("settings");
            PlayerCameraMode mode = (PlayerCameraMode)settings.FindPropertyRelative("mode").enumValueIndex;
            if (sections.Draw("Camera.View", "View"))
                using (new StudioFieldLayout.SectionScope(1))
                {
                    PlayerPresetField.Draw(settings, "mode", "Camera Mode");
                    mode = (PlayerCameraMode)settings.FindPropertyRelative("mode").enumValueIndex;
                    if (mode != PlayerCameraMode.Fixed || settings.FindPropertyRelative("fixedTrackTarget").boolValue)
                        Field(settings, "targetOffset");
                    if (mode != PlayerCameraMode.Fixed)
                    {
                        // Only a moving camera uses follow and initial orbit angles.
                        Field(settings, "follow");
                        if ((PlayerCameraFollow)settings.FindPropertyRelative("follow").enumValueIndex == PlayerCameraFollow.Damped)
                        {
                            Field(settings, "followResponse");
                            if (mode == PlayerCameraMode.ThirdPerson)
                                Field(settings, "dampOrbit");
                        }
                        Field(settings, "initialAngles");
                    }
                    else
                    {
                        Field(settings, "fixedPosition");
                        Field(settings, "fixedTrackTarget");
                        if (!settings.FindPropertyRelative("fixedTrackTarget").boolValue)
                            Field(settings, "fixedEuler");
                    }
                    if (mode == PlayerCameraMode.ThirdPerson)
                        Field(settings, "distance");
                }
            if (mode != PlayerCameraMode.Fixed && sections.Draw("Camera.Look", "Look"))
                using (new StudioFieldLayout.SectionScope(1))
                {
                    Field(settings, "lookEnabled");
                    if (settings.FindPropertyRelative("lookEnabled").boolValue)
                    {
                        Sensitivity(settings, "deltaSensitivity", new Vector2(0.12f, 0.12f), "Mouse Sensitivity",
                            "At 1, each mouse delta unit turns the camera 0.12 degrees on that axis.");
                        Sensitivity(settings, "rateSensitivity", new Vector2(160f, 120f), "Stick Sensitivity",
                            "At 1, full stick input turns at 160 degrees per second horizontally and 120 vertically.");
                        Field(settings, "smoothLook");
                        if (settings.FindPropertyRelative("smoothLook").boolValue)
                        {
                            Field(settings, "lookSmoothingTime");
                            Field(settings, "adaptiveLookSmoothing");
                            if (settings.FindPropertyRelative("adaptiveLookSmoothing").boolValue)
                                Field(settings, "lookSmoothingSpeed");
                        }
                        Field(settings, "invertY");
                        Field(settings, "pitchLimits");
                        Field(settings, "limitYaw");
                        if (settings.FindPropertyRelative("limitYaw").boolValue)
                            Field(settings, "yawLimits");
                    }
                }
            if (mode != PlayerCameraMode.Fixed && settings.FindPropertyRelative("lookEnabled").boolValue
                && sections.Draw("Camera.Cursor", "Cursor"))
                using (new StudioFieldLayout.SectionScope(1))
                {
                    Field(settings, "lockCursor");
                    if (settings.FindPropertyRelative("lockCursor").boolValue)
                    {
                        Field(settings, "showCenteredCursor");
                        if (settings.FindPropertyRelative("showCenteredCursor").boolValue)
                        {
                            Field(settings, "cursorTexture");
                            Field(settings, "cursorScale");
                        }
                    }
                }
            if (mode == PlayerCameraMode.ThirdPerson && sections.Draw("Camera.Obstacles", "Obstacles"))
                using (new StudioFieldLayout.SectionScope(1))
                {
                    Field(settings, "avoidObstacles");
                    if (settings.FindPropertyRelative("avoidObstacles").boolValue)
                    {
                        Field(settings, "obstacleMask");
                        Field(settings, "collisionRadius");
                        Field(settings, "collisionPadding");
                        Field(settings, "obstacleReturnTime");
                    }
                }
            if (mode == PlayerCameraMode.FirstPerson && sections.Draw("Camera.HeadTilt", "Head Tilt"))
                using (new StudioFieldLayout.SectionScope(1))
                    PlayerHeadTiltControls.Draw(settings.FindPropertyRelative("headTilt"));
            if (sections.Draw("Camera.Lens", "Lens"))
                using (new StudioFieldLayout.SectionScope(1))
                {
                    Field(settings, "fieldOfView");
                    Field(settings, "nearClip");
                    Field(settings, "farClip");
                }
            if (sections.Draw("Camera.Presentation", "Movement and Model"))
                using (new StudioFieldLayout.SectionScope(1))
                {
                    Field(settings, "movementFrame");
                    Field(settings, "modelFacing");
                    if ((PlayerModelFacing)settings.FindPropertyRelative("modelFacing").enumValueIndex != PlayerModelFacing.Authored)
                        Field(settings, "turnSpeed");
                    if (mode == PlayerCameraMode.FirstPerson)
                        Field(settings, "hideVisualInFirstPerson");
                }
        }

        /// <summary>Checks whether the camera draft needs a model for turning or hiding.</summary>
        /// <param name="data">Current Camera preset draft.</param>
        /// <returns>True when the camera uses a model child.</returns>
        internal static bool UsesModel(SerializedObject data)
        {
            if (data == null)
                return false;
            SerializedProperty settings = data.FindProperty("settings");
            return settings.FindPropertyRelative("modelFacing").enumValueIndex != (int)PlayerModelFacing.Authored
                || settings.FindPropertyRelative("mode").enumValueIndex == (int)PlayerCameraMode.FirstPerson
                && settings.FindPropertyRelative("hideVisualInFirstPerson").boolValue;
        }

        /// <summary>Draws one camera field with the tooltip from the preset.</summary>
        /// <param name="settings">Parent settings property.</param>
        /// <param name="name">Serialized child field name.</param>
        private static void Field(SerializedProperty settings, string name)
        {
            PlayerPresetField.Draw(settings, name);
        }

        /// <summary>Shows a sensitivity multiplier and converts edits back to the device's angle units.</summary>
        /// <param name="settings">Serialized camera settings.</param>
        /// <param name="name">Serialized sensitivity field.</param>
        /// <param name="calibration">Angular units corresponding to multiplier one.</param>
        /// <param name="label">Device-specific field label.</param>
        /// <param name="tooltip">Explanation of calibration and timing.</param>
        private static void Sensitivity(SerializedProperty settings, string name, Vector2 calibration, string label, string tooltip)
        {
            using SerializedProperty property = settings.FindPropertyRelative(name);
            EditorGUI.BeginChangeCheck();
            Vector2 value = StudioGUI.Vector2Field(StudioFieldMenu.Value(property, new GUIContent(label, tooltip)),
                new Vector2(property.vector2Value.x / calibration.x, property.vector2Value.y / calibration.y));
            if (EditorGUI.EndChangeCheck())
                // Convert only on edit to preserve the saved value during repaint.
                property.vector2Value = Vector2.Scale(value, calibration);
        }

        #endregion

        #endregion
    }
}
