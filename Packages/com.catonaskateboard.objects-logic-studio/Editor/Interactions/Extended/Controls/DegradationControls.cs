using CatOnASkateboard.StudioColors.Editor;
using CatOnASkateboard.StudioIdentity;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Shows degradation settings in the object and preset editors.</summary>
    internal static class DegradationControls
    {
        #region Methods
        #region Drawing

        /// <summary>Shows the trigger, steps, clash sound, and options used by a final break.</summary>
        /// <param name="settings">Detached or preset degradation settings.</param>
        /// <param name="sections">Persistent foldout state.</param>
        internal static void Draw(SerializedProperty settings, ObjectStudioSections sections)
        {
            GameObject source = HierarchyPathMenu.Source(settings);
            bool impacts = settings.FindPropertyRelative("Mode").enumValueIndex == (int)DegradationMode.Impacts;
            if (sections.Draw("Degradation trigger", "Choose when the object starts degrading.", settings, "Mode", "Carry", "AllowSimulatedImpactBeforeGrab", "MinimumImpulse", "ImpactInterval"))
            {
                using StudioIndentScope sectionContent1 = new StudioIndentScope();
                HoverControls.Field(settings, "Mode", "Degradation Mode");
                SerializedProperty carry = settings.FindPropertyRelative("Carry");
                if (source == null || source.GetComponent<ObjectGrab>() != null || carry.enumValueIndex != (int)DegradationCarryPolicy.FromSpawn)
                    HoverControls.Field(settings, "Carry");
                if (impacts)
                {
                    // This exception is used only in After First Grab mode.
                    if (carry.enumValueIndex == (int)DegradationCarryPolicy.AfterFirstGrab)
                        HoverControls.Field(settings, "AllowSimulatedImpactBeforeGrab", "Allow Shot Before Grab");
                    HoverControls.Field(settings, "MinimumImpulse");
                    HoverControls.Field(settings, "ImpactInterval");
                }
            }
            if (sections.Draw("Degradation Steps", "Set the trigger and changes for each step.", settings, "Steps"))
            {
                using StudioIndentScope sectionContent2 = new StudioIndentScope();
                SerializedProperty steps = settings.FindPropertyRelative("Steps");
                StudioArrayGUI.Add(steps, "Add Degradation Step", () => new DegradationStep());
                for (int index = 0; index < steps.arraySize; index++)
                {
                    SerializedProperty step = steps.GetArrayElementAtIndex(index);
                    if (StudioArrayGUI.Header(steps, index, new GUIContent(step.FindPropertyRelative("Name").stringValue, "Open this step's settings.")))
                        break;
                    if (!step.isExpanded)
                        continue;
                    using StudioIndentScope indent = new StudioIndentScope();
                    HoverControls.Field(step, "Name");
                    HoverControls.Field(step, impacts ? "Impacts" : "Duration");
                    ItemAppearanceControls.Draw(step.FindPropertyRelative("Appearance"), suggested: source);
                    HoverControls.Field(step, "ChangeFlag");
                    if (!step.FindPropertyRelative("ChangeFlag").boolValue)
                        continue;
                    HoverControls.Field(step, "Operation");
                    if (step.FindPropertyRelative("Operation").enumValueIndex != (int)ObjectFlagOperation.Clear)
                        ExtendedInteractionControls.Flag(step.FindPropertyRelative("Flag"));
                }
            }
            if (sections.Draw("Degradation collision audio", "Dish clashes before the final step.", settings, "CollisionAudio"))
            {
                using StudioIndentScope audioContent = new StudioIndentScope();
                SerializedProperty audio = settings.FindPropertyRelative("CollisionAudio");
                HoverControls.Field(audio, "Enabled", "Dish Clash");
                if (audio.FindPropertyRelative("Enabled").boolValue)
                {
                    HoverControls.Field(audio, "WithoutDegradation");
                    HoverControls.Field(audio, "MinimumSpeed");
                    HoverControls.Field(audio, "Cooldown");
                    HoverControls.Field(audio, "FilterTargets");
                    if (audio.FindPropertyRelative("FilterTargets").boolValue)
                    {
                        SerializedProperty targets = audio.FindPropertyRelative("Targets");
                        if (ObjectGroupScope.Allows(targets))
                            targets.intValue = (int)(DegradationCollisionTargets)StudioFieldGUI.EnumFlagsField(StudioFieldMenu.Value(targets,
                                new GUIContent(targets.displayName, targets.tooltip)), (DegradationCollisionTargets)targets.intValue);
                    }
                }
            }
            if (sections.Draw("Degradation ending", "Set destruction, fragments, and sound for the last step.", settings, "DestroyAtEnd", "Fragments", "BreakSound", "BreakMaterial"))
            {
                using StudioIndentScope sectionContent3 = new StudioIndentScope();
                HoverControls.Field(settings, "DestroyAtEnd");
                if (!settings.FindPropertyRelative("DestroyAtEnd").boolValue)
                    return;
                HoverControls.Field(settings, "Fragments");
                if (impacts)
                {
                    HoverControls.Field(settings, "BreakSound");
                    if (settings.FindPropertyRelative("BreakSound").boolValue)
                        HoverControls.Field(settings, "BreakMaterial");
                }
            }
        }

        #endregion
        #endregion
    }
}
