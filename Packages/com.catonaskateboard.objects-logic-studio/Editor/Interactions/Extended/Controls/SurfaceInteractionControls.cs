using CatOnASkateboard.StudioColors.Editor;
using CatOnASkateboard.StudioIdentity.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Shows the settings shared by surface effects in object and preset editors.</summary>
    internal static class SurfaceInteractionControls
    {
        #region Methods
        #region Deformation
        /// <summary>Shows mesh selection, preparation and impact settings for elastic deformation.</summary>
        /// <param name="settings">Elastic deformation settings being edited.</param>
        /// <param name="sections">Saved foldout states.</param>
        internal static void ElasticDeformation(SerializedProperty settings, ObjectStudioSections sections)
        {
            GameObject source = HierarchyPathMenu.Source(settings);
            if (sections.Draw("Deformable mesh", "Choose the part to bend.", settings, "Path", "Pivot", "Volume"))
            {
                using StudioIndentScope sectionContent1 = new StudioIndentScope();
                HierarchyPathMenu.Draw(settings.FindPropertyRelative("Path"), source, false, transforms: true);
                Fields(settings, "Pivot", "Volume");
                using (new EditorGUI.DisabledScope(source == null || Application.isPlaying))
                    if (StudioButton.Draw(new GUIContent("Prepare Visual Meshes", "Allow these meshes to bend.")))
                        ElasticAuthoring.Prepare(source);
            }
            if (sections.Draw("Deformation response", "Choose how the mesh reacts and recovers.", settings, "Collisions", "Layers", "MinimumImpact", "FullImpact", "Compression", "Duration", "Oscillations", "Damping", "Cooldown", "StrongestWins"))
            {
                using StudioIndentScope sectionContent2 = new StudioIndentScope();
                Fields(settings, "Collisions");
                if (settings.FindPropertyRelative("Collisions").boolValue)
                    Fields(settings, "Layers", "MinimumImpact", "FullImpact", "Compression", "Duration", "Oscillations", "Damping", "Cooldown", "StrongestWins");
            }
        }
        #endregion
        #region Trails
        /// <summary>Shows receiver filters, sliding controls and the dirt mark settings.</summary>
        /// <param name="settings">Dirt trail settings being edited.</param>
        /// <param name="sections">Saved foldout states.</param>
        internal static void DirtTrail(SerializedProperty settings, ObjectStudioSections sections)
        {
            if (sections.Draw("Trail detection", "Choose where and when to leave marks.", settings, "Layers", "FilterFlags", "Flags", "MinimumSpeed", "Sliding", "Spacing", "Interval"))
            {
                using StudioIndentScope sectionContent3 = new StudioIndentScope();
                Fields(settings, "Layers", "FilterFlags");
                if (settings.FindPropertyRelative("FilterFlags").boolValue && ObjectGroupScope.Allows(settings.FindPropertyRelative("Flags")))
                    ObjectFlagSelector.Draw(settings.FindPropertyRelative("Flags"));
                Fields(settings, "MinimumSpeed", "Sliding");
                if (settings.FindPropertyRelative("Sliding").boolValue)
                    Fields(settings, "Spacing");
                Fields(settings, "Interval");
            }
            Trail(settings.FindPropertyRelative("Trail"), sections);
        }
        /// <summary>Shows the color controls and, when needed, mark shape, fade and projection.</summary>
        /// <param name="settings">Dirt or spray appearance settings being edited.</param>
        /// <param name="sections">Saved foldout states.</param>
        /// <param name="deposits">Whether the effect leaves marks on surfaces.</param>
        /// <param name="spray">Whether the colors also apply to the spray jet.</param>
        internal static void Trail(SerializedProperty settings, ObjectStudioSections sections, bool deposits = true, bool spray = false)
        {
            if (sections.Draw("Color And Wetness", "Choose the colors and how wet the effect looks.", settings,
                "Liquidity", "Gloss", "DetectColors", "Colors", "ColorBlend", "Opacity"))
            {
                using StudioIndentScope indent = new StudioIndentScope();
                Fields(settings, "Liquidity", "Gloss", "DetectColors");
                Colors(settings);
                // Show blending when the palette can provide more than one color.
                if ((spray || deposits) && (settings.FindPropertyRelative("DetectColors").boolValue
                    || settings.FindPropertyRelative("Colors").arraySize > 1))
                    HoverControls.Field(settings, "ColorBlend", tooltip: spray
                        ? "Zero uses the first color. One uses the average of the other colors."
                        : "How much of a second palette color to mix into the mark.");
                Fields(settings, "Opacity");
            }
            if (!deposits)
                return;
            Group(settings, sections, "Deposit Shape", "Set the size, outline and spread of the marks.",
                "Shape", "Radius", "Stretch", "Patches", "Scatter", "Irregularity");
            Group(settings, sections, "Deposit Lifetime", "Set the default lifetime and fade. A spray surface rule can override them.", "Lifetime", "FadeDuration");
            Group(settings, sections, "Surface Projection", "Fit the patch to the receiving surface.",
                "ProjectionDepth", "SurfaceOffset", "MaximumAngle");
        }

        /// <summary>Lets you add, edit or remove colors in the manual or fallback palette.</summary>
        /// <param name="settings">Shared surface appearance.</param>
        private static void Colors(SerializedProperty settings)
        {
            SerializedProperty colors = settings.FindPropertyRelative("Colors");
            StudioArrayGUI.Add(colors, settings.FindPropertyRelative("DetectColors").boolValue ? "Add Fallback Color" : "Add Color", () => Color.white);
            for (int index = 0; index < colors.arraySize; index++)
            {
                SerializedProperty color = colors.GetArrayElementAtIndex(index);
                using EditorGUILayout.HorizontalScope row = new EditorGUILayout.HorizontalScope();
                StudioFieldGUI.PropertyField(color, new GUIContent("Color " + (index + 1), "Color available to this effect."));
                if (GUILayout.Button(new GUIContent("-", "Remove this color."), GUILayout.Width(24f)))
                {
                    colors.DeleteArrayElementAtIndex(index);
                    break;
                }
            }
        }
        #endregion
        #region Spray
        /// <summary>Shows Spray Sauce controls for the selected modes.</summary>
        /// <param name="settings">Spray settings being edited.</param>
        /// <param name="sections">Saved foldout states.</param>
        internal static void SpraySauce(SerializedProperty settings, ObjectStudioSections sections)
        {
            SpraySauceControls.Draw(settings, sections);
        }
        #endregion
        #region Fields
        /// <summary>Shows a foldout with Copy and Paste for the fields in that group.</summary>
        /// <param name="owner">Serialized configuration.</param>
        /// <param name="sections">Which sections are open.</param>
        /// <param name="title">Section caption.</param>
        /// <param name="tooltip">Purpose of the section.</param>
        /// <param name="names">Fields belonging to this section.</param>
        internal static void Group(SerializedProperty owner, ObjectStudioSections sections, string title, string tooltip, params string[] names)
        {
            if (sections.Draw(title, tooltip, owner, names))
                using (new StudioIndentScope())
                    Fields(owner, names);
        }

        /// <summary>Shows fields with their tooltips, ranges and context menus.</summary>
        /// <param name="owner">Serialized configuration.</param>
        /// <param name="names">Visible field names.</param>
        internal static void Fields(SerializedProperty owner, params string[] names)
        {
            foreach (string name in names)
                HoverControls.Field(owner, name);
        }
        #endregion
        #endregion
    }
}
