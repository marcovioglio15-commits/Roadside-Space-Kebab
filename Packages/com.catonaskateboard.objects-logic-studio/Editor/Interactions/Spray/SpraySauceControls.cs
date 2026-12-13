using CatOnASkateboard.StudioColors.Editor;
using CatOnASkateboard.StudioIdentity.Editor;
using UnityEditor;
using UnityEngine;
using static CatOnASkateboard.ObjectsLogicStudio.Editor.SurfaceInteractionControls;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Shows the bottle's spray settings in Objects Logic Studio.</summary>
    internal static class SpraySauceControls
    {
        #region Methods
        #region Configuration
        /// <summary>Draws the fields used by the selected spray modes.</summary>
        /// <param name="settings">Spray settings in the draft.</param>
        /// <param name="sections">Section state for this window.</param>
        internal static void Draw(SerializedProperty settings, ObjectStudioSections sections)
        {
            if (sections.Draw("Activation And Burst", "Choose when the spray starts and stops.", settings,
                "Emission", "BurstDuration", "Repeat", "HeldOnly"))
                using (new StudioIndentScope())
                {
                    Fields(settings, "Emission", "HeldOnly");
                    if (settings.FindPropertyRelative("Emission").enumValueIndex == (int)SprayEmissionMode.TimedBurst)
                        Fields(settings, "BurstDuration", "Repeat");
                }
            if (!settings.FindPropertyRelative("HeldOnly").boolValue)
                TransferInteractionControls.Target(settings.FindPropertyRelative("Target"), sections);
            if (settings.serializedObject.targetObject is ObjectWorkspace workspace
                && workspace.Target.Resolve() is GameObject owner && owner.TryGetComponent<ObjectTemporaryWeapon>(out _))
                WeaponFire(settings.FindPropertyRelative("WeaponFire"), sections);
            Nozzle(settings, sections);
            if (sections.Draw("Jet Launch", "Set how drops leave the nozzle.", settings,
                "Speed", "LaunchPower", "Spread", "InheritVelocity"))
                using (new StudioIndentScope())
                {
                    HoverControls.Field(settings, "Speed", "Speed Range (m/s)");
                    HoverControls.Field(settings, "LaunchPower", "Launch Power");
                    HoverControls.Field(settings, "Spread", "Spread (Degrees)");
                    Fields(settings, "InheritVelocity");
                }
            if (sections.Draw("Jet Continuity", "Set the drop size, rate, and when the jet splits.", settings,
                "Radius", "Rate", "Cohesion", "BreakupTime", "StretchLimit"))
                using (new StudioIndentScope())
                {
                    HoverControls.Field(settings, "Radius", "Radius Range (m)");
                    HoverControls.Field(settings, "Rate", "Samples / Second");
                    Fields(settings, "Cohesion");
                    if (settings.FindPropertyRelative("Cohesion").floatValue > 0f)
                        Fields(settings, "BreakupTime", "StretchLimit");
                }
            Group(settings, sections, "Flight And Collisions", "Set flight limits and the layers that stop drops.",
                "Mass", "Damping", "Lifetime", "MaximumRange", "Layers", "AllowGravitySuspension");
            if (sections.Draw("Liquid Capacity", "Limit the seconds of spray in one bottle.", settings, "Limited", "Capacity"))
                using (new StudioIndentScope())
                {
                    Fields(settings, "Limited");
                    if (settings.FindPropertyRelative("Limited").boolValue)
                        HoverControls.Field(settings, "Capacity", "Capacity (Seconds)");
                }
            if (sections.Draw("Bottle Squeeze", "Compression during held emission or before a timed burst.", settings,
                "Squeeze", "SqueezeAxis", "Compression", "SqueezeDuration", "SqueezeSound"))
                using (new StudioIndentScope())
                {
                    Fields(settings, "Squeeze");
                    if (settings.FindPropertyRelative("Squeeze").boolValue)
                        Fields(settings, "SqueezeAxis", "Compression", "SqueezeDuration", "SqueezeSound");
                }
            Group(settings, sections, "Flow Audio", "Play a looping cue during emission.", "FlowSound");
            bool deposits = settings.boxedValue is SpraySauceSettings configuration && configuration.UsesDeposits;
            if (sections.Draw("Surface Deposits", "Set where the spray can leave marks.", settings, "LeaveTrail", "DepositLayers", "DepositInterval"))
                using (new StudioIndentScope())
                {
                    Fields(settings, "LeaveTrail");
                    if (deposits)
                        Fields(settings, "DepositLayers", "DepositInterval");
                }
            Trail(settings.FindPropertyRelative("Trail"), sections, deposits, spray: true);
            Rules(settings, sections);
        }

        /// <summary>Shows shot timing when the object can be a temporary weapon.</summary>
        /// <param name="settings">Weapon fire settings in the draft.</param>
        /// <param name="sections">Section state for this window.</param>
        private static void WeaponFire(SerializedProperty settings, ObjectStudioSections sections)
        {
            if (!sections.Draw("Weapon Fire", "Choose how an equipped weapon fires sauce.", settings,
                "Mode", "HoldThreshold", "BurstDuration", "LimitContinuous", "MaximumDuration", "Arc", "ArcDuration"))
                return;
            using StudioIndentScope indent = new StudioIndentScope();
            Fields(settings, "Mode");
            if (settings.FindPropertyRelative("Mode").enumValueIndex == (int)SprayWeaponFireMode.TapOrHold)
                Fields(settings, "HoldThreshold", "BurstDuration");
            Fields(settings, "LimitContinuous");
            if (settings.FindPropertyRelative("LimitContinuous").boolValue)
                Fields(settings, "MaximumDuration");
            Fields(settings, "Arc");
            if (settings.FindPropertyRelative("Arc").boolValue)
                Fields(settings, "ArcDuration");
        }

        /// <summary>Shows the nozzle pose and opens its preview.</summary>
        /// <param name="settings">Spray settings in the draft.</param>
        /// <param name="sections">Section state for this window.</param>
        private static void Nozzle(SerializedProperty settings, ObjectStudioSections sections)
        {
            SerializedProperty nozzle = settings.FindPropertyRelative("Nozzle");
            if (!sections.Draw("Nozzle", "Object-local outlet position and forward direction.", nozzle))
                return;
            using StudioIndentScope indent = new StudioIndentScope();
            if (settings.serializedObject.targetObject is ObjectWorkspace workspace
                && StudioButton.Draw(new GUIContent("Nozzle Layout", "Place the nozzle on the bottle preview.")))
            {
                settings.serializedObject.ApplyModifiedProperties();
                OutletLayoutWindow.Open(workspace, ObjectPointLayout.Nozzle);
            }
            Fields(nozzle, "Position", "Rotation");
        }
        #endregion
        #region Surface Rules
        /// <summary>Shows each rule's flag filter, effects, and mark timing.</summary>
        /// <param name="settings">Spray settings in the draft.</param>
        /// <param name="sections">Section state for this window.</param>
        private static void Rules(SerializedProperty settings, ObjectStudioSections sections)
        {
            if (!sections.Draw("Target Surface Rules", "Apply effects after repeated hits on matching objects.", settings, "ChangeAppearance", "Rules"))
                return;
            using StudioIndentScope indent = new StudioIndentScope();
            HoverControls.Field(settings, "ChangeAppearance", "Enable Rules");
            if (!settings.FindPropertyRelative("ChangeAppearance").boolValue)
                return;
            SerializedProperty rules = settings.FindPropertyRelative("Rules");
            StudioArrayGUI.Add(rules, "Add Surface Rule", () => new SpraySurfaceRule());
            for (int index = 0; index < rules.arraySize; index++)
            {
                SerializedProperty rule = rules.GetArrayElementAtIndex(index);
                if (StudioArrayGUI.Header(rules, index, new GUIContent("Surface Rule " + (index + 1), "The first rule that matches the hit object wins.")))
                    break;
                if (!rule.isExpanded)
                    continue;
                using StudioIndentScope ruleIndent = new StudioIndentScope();
                ObjectFlagSelector.Draw(rule.FindPropertyRelative("Flags"));
                Fields(rule, "Match", "Exposure", "ContactGap");
                ItemAppearanceControls.Draw(rule.FindPropertyRelative("Appearance"), explicitSource: true);
                SerializedProperty tint = rule.FindPropertyRelative("Tint");
                tint.isExpanded = StudioArrayGUI.Foldout(tint, new GUIContent("Material Tint", tint.tooltip));
                if (tint.isExpanded)
                    using (new StudioIndentScope())
                        MaterialTintControls.Draw(tint, true);
                Fields(rule, "TrailMode");
                if ((SprayTrailMode)rule.FindPropertyRelative("TrailMode").enumValueIndex == SprayTrailMode.Timed)
                    Fields(rule, "TrailLifetime", "TrailFadeDuration");
            }
        }
        #endregion
        #endregion
    }
}
