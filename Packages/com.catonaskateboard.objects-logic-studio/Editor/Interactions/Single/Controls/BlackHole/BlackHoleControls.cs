using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Draws the Black Hole settings in the Eject card.</summary>
    internal static class BlackHoleControls
    {
        #region Methods
        #region Sections

        /// <summary>Groups the destination, pull, launch and feedback in separate foldouts.</summary>
        /// <param name="eject">Eject draft, including the force mode used on arrival.</param>
        /// <param name="sections">Saved foldout state.</param>
        internal static void Draw(SerializedProperty eject, ObjectStudioSections sections)
        {
            SerializedProperty settings = eject.FindPropertyRelative("BlackHole");
            GameObject source = HierarchyPathMenu.Source(settings);
            if (sections.Draw("Black Hole Destination", "Choose where the pull ends and where bodies approach from.", settings,
                "ColliderPath", "ColliderIndex", "Offset", "ArrivalRadius", "GuideEntrance", "EntranceOffset"))
                using (new StudioIndentScope())
                    Destination(settings, source);
            if (sections.Draw("Black Hole Effect Area", "Set where the pull looks for bodies.", settings, "Area", "Radius"))
                using (new StudioIndentScope())
                    Area(settings);
            if (sections.Draw("Black Hole Selection & Capacity", "Choose which bodies to pull and how many can enter per run.", settings, "Filter", "ReleaseKinematic", "Performance"))
                using (new StudioIndentScope())
                    Selection(settings);
            if (sections.Draw("Black Hole Attraction", "Set how long and how fast bodies are pulled.", settings, "Duration", "Acceleration", "MaximumSpeed", "Spiral", "SpiralAxis", "SpiralSpeed"))
                using (new StudioIndentScope())
                    Attraction(settings);
            if (sections.Draw("Black Hole Collision & Navigation", "Choose which bodies pass through each other and which obstacles they steer around.", settings,
                "IgnoreParticipantCollisions", "PassThrough", "PassageLayers", "Obstacles"))
                using (new StudioIndentScope())
                    Collisions(settings);
            if (sections.Draw("Black Hole Arrival Impulse", "Launch the body once it arrives. The despawn delay starts there if enabled.", eject,
                "Mode", "BlackHole.Impulse", "BlackHole.ImpulseSpace", "BlackHole.ReplaceVelocity"))
                using (new StudioIndentScope())
                {
                    HoverControls.Field(eject, "Mode", "Force Mode");
                    Vector(settings, "Impulse", -100f, 100f);
                    Fields(settings, "ImpulseSpace", "ReplaceVelocity");
                }
            BlackHoleFeedbackControls.Draw(settings, source, sections);
        }

        #endregion
        #region Destination & Selection

        /// <summary>Shows the destination picker and the approach offset when enabled.</summary>
        /// <param name="settings">Black Hole draft.</param>
        /// <param name="source">Ejector whose colliders appear in the picker.</param>
        private static void Destination(SerializedProperty settings, GameObject source)
        {
            BlackHoleColliderMenu.Draw(settings, source);
            Vector(settings, "Offset", -10f, 10f);
            HoverControls.Field(settings, "ArrivalRadius");
            HoverControls.Field(settings, "GuideEntrance");
            if (settings.FindPropertyRelative("GuideEntrance").boolValue)
                Vector(settings, "EntranceOffset", -50f, 50f);
        }

        /// <summary>Shows the default radius or the enabled custom area's shape and entry rules.</summary>
        /// <param name="settings">Black Hole draft.</param>
        private static void Area(SerializedProperty settings)
        {
            SerializedProperty area = settings.FindPropertyRelative("Area");
            HoverControls.Field(area, "Enabled", "Custom Area");
            if (!area.FindPropertyRelative("Enabled").boolValue)
            {
                HoverControls.Field(settings, "Radius");
                return;
            }
            // A sphere needs a radius. A box needs size and rotation.
            HoverControls.Field(area, "Shape");
            Vector(area, "Offset", -50f, 50f);
            switch ((GravityAreaShape)area.FindPropertyRelative("Shape").enumValueIndex)
            {
                case GravityAreaShape.Sphere:
                    HoverControls.Field(area, "Radius");
                    break;
                case GravityAreaShape.Box:
                    Vector(area, "Size", 0.1f, 100f);
                    Vector(area, "Rotation", -180f, 180f);
                    break;
            }
            Fields(area, "TrackEntries", "RestoreOutside");
        }

        /// <summary>Shows the per-run body cap and filters.</summary>
        /// <param name="settings">Black Hole draft.</param>
        private static void Selection(SerializedProperty settings)
        {
            HoverControls.Field(settings.FindPropertyRelative("Performance"), "MaximumParticipants", "Object Cap");
            HoverControls.Field(settings, "ReleaseKinematic");
            GravityControls.Filter(settings.FindPropertyRelative("Filter"), false);
        }

        #endregion
        #region Motion

        /// <summary>Shows pull speed and timing, with an axis and speed when spiral is enabled.</summary>
        /// <param name="settings">Black Hole draft.</param>
        private static void Attraction(SerializedProperty settings)
        {
            Fields(settings, "Duration", "Acceleration", "MaximumSpeed");
            HoverControls.Field(settings, "Spiral");
            if (!settings.FindPropertyRelative("Spiral").boolValue)
                return;
            Vector(settings, "SpiralAxis", -1f, 1f);
            HoverControls.Field(settings, "SpiralSpeed");
        }

        /// <summary>Shows obstacle controls when some layers can still block the pull.</summary>
        /// <param name="settings">Black Hole draft.</param>
        private static void Collisions(SerializedProperty settings)
        {
            HoverControls.Field(settings, "IgnoreParticipantCollisions");
            HoverControls.Field(settings, "PassThrough");
            if (settings.FindPropertyRelative("PassThrough").boolValue)
            {
                HoverControls.Field(settings, "PassageLayers");
                // Steering around obstacles has no effect when bodies pass through every layer.
                if (settings.FindPropertyRelative("PassageLayers").intValue == -1)
                    return;
            }
            SerializedProperty obstacles = settings.FindPropertyRelative("Obstacles");
            HoverControls.Field(obstacles, "Enabled", "Navigate Obstacles");
            if (obstacles.FindPropertyRelative("Enabled").boolValue)
                HoverControls.Field(obstacles, "PathSpacing", "Navigation Precision");
        }

        #endregion
        #region Shared Fields

        /// <summary>Shows one slider and number field per axis of an allowed vector.</summary>
        /// <param name="parent">Draft that holds the vector.</param>
        /// <param name="name">Serialized field name.</param>
        /// <param name="minimum">Low end of each slider.</param>
        /// <param name="maximum">High end of each slider.</param>
        internal static void Vector(SerializedProperty parent, string name, float minimum, float maximum)
        {
            SerializedProperty field = parent.FindPropertyRelative(name);
            if (!ObjectGroupScope.Allows(field))
                return;
            // Write the vector only after the user edits one of its axes.
            Vector3 value = field.vector3Value;
            EditorGUI.BeginChangeCheck();
            value.x = StudioFieldGUI.Slider(new GUIContent(field.displayName + " X", field.tooltip), value.x, minimum, maximum);
            value.y = StudioFieldGUI.Slider(new GUIContent(field.displayName + " Y", field.tooltip), value.y, minimum, maximum);
            value.z = StudioFieldGUI.Slider(new GUIContent(field.displayName + " Z", field.tooltip), value.z, minimum, maximum);
            if (EditorGUI.EndChangeCheck())
                field.vector3Value = value;
        }

        /// <summary>Shows a list of fields with their saved tooltips and numeric sliders.</summary>
        /// <param name="parent">Draft that holds the fields.</param>
        /// <param name="names">Serialized names to draw in order.</param>
        internal static void Fields(SerializedProperty parent, params string[] names)
        {
            foreach (string name in names)
                HoverControls.Field(parent, name);
        }

        #endregion
        #endregion
    }
}
