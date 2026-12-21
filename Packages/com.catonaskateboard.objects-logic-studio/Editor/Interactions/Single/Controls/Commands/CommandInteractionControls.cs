using StudioGUI = CatOnASkateboard.StudioColors.Editor.StudioFieldGUI;
using CatOnASkateboard.StudioColors.Editor;
using CatOnASkateboard.PlayerStudio;
using CatOnASkateboard.StudioIdentity.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Draws Trigger Animation and Eject settings in cards and presets.</summary>
    internal static class CommandInteractionControls
    {
        #region Methods

        #region Animation

        /// <summary>Draws the animation trigger, saved poses and return settings.</summary>
        /// <param name="settings">Animation settings in the draft or preset.</param>
        /// <param name="sections">Foldouts in the current editor.</param>
        internal static void Animation(SerializedProperty settings, ObjectStudioSections sections)
        {
            if (sections.Draw("Animation activation", "Choose when the animation starts.", settings, "Activation", "Target", "ProximityDistance", "ExitDistance", "Loop", "OnExit", "ResumeOnReentry", "Source", "Moment"))
            {
                using StudioIndentScope activationIndent = new StudioIndentScope();
                HoverControls.Field(settings, "Activation");
                switch ((TriggerAnimationActivation)settings.FindPropertyRelative("Activation").enumValueIndex)
                {
                    case TriggerAnimationActivation.Action:
                        break;
                    case TriggerAnimationActivation.CenterCollider:
                        HoverControls.Field(settings.FindPropertyRelative("Target"), "Distance");
                        HoverControls.Field(settings.FindPropertyRelative("Target"), "ObstacleMask");
                        break;
                    case TriggerAnimationActivation.Proximity:
                        HoverControls.Field(settings, "ProximityDistance");
                        HoverControls.Field(settings, "ExitDistance");
                        HoverControls.Field(settings, "Loop");
                        HoverControls.Field(settings, "OnExit");
                        if (settings.FindPropertyRelative("OnExit").enumValueIndex == (int)TriggerAnimationExit.Pause)
                            HoverControls.Field(settings, "ResumeOnReentry");
                        break;
                    case TriggerAnimationActivation.Interaction:
                        LocalInteractionMenu.Draw(settings.FindPropertyRelative("Source"));
                        HoverControls.Field(settings, "Moment");
                        break;
                }
            }
            if (settings.FindPropertyRelative("Activation").enumValueIndex == (int)TriggerAnimationActivation.Action)
                TransferInteractionControls.Target(settings.FindPropertyRelative("Target"), sections);
            if (!sections.Draw("Transform Animation", "Choose the tween or poses and set the return behaviour.", settings, "Path", "Tween", "StateA", "StateB", "StartAtB", "Duration", "ForwardRotation", "ReturnRotation", "AutoReturn", "ReturnDelay", "AutoReturnDuration", "AutoReturnRotation"))
                return;
            using StudioIndentScope indent = new StudioIndentScope();
            GameObject source = HierarchyPathMenu.Source(settings);
            SerializedProperty path = settings.FindPropertyRelative("Path");
            if (ObjectGroupScope.Allows(path))
                HierarchyPathMenu.Draw(path, source, false, transforms: true);
            Transform target = source != null ? PlayerHierarchy.Resolve(source.transform, path.stringValue) : null;
            HoverControls.Field(settings, "Tween");
            bool tween = settings.FindPropertyRelative("Tween").objectReferenceValue != null;
            HoverControls.Field(settings, "StartAtB");
            if (!tween)
            {
                Pose(settings.FindPropertyRelative("StateA"), target, "Read State A");
                Pose(settings.FindPropertyRelative("StateB"), target, "Read State B");
                HoverControls.Field(settings, "Duration");
                if (settings.FindPropertyRelative("Duration").floatValue > 0f)
                {
                    HoverControls.Field(settings, "ForwardRotation");
                    HoverControls.Field(settings, "ReturnRotation");
                }
            }
            HoverControls.Field(settings, "AutoReturn");
            bool autoReturn = settings.FindPropertyRelative("AutoReturn").boolValue;
            if (autoReturn)
                HoverControls.Field(settings, "ReturnDelay");
            // Day Flow can use the return time even with Auto Return off.
            HoverControls.Field(settings, "AutoReturnDuration");
            if (!tween && settings.FindPropertyRelative("AutoReturnDuration").floatValue > 0f)
                HoverControls.Field(settings, "AutoReturnRotation");
        }

        /// <summary>Shows one pose and lets the user copy it from the selected transform.</summary>
        /// <param name="pose">Position, rotation and scale for the endpoint.</param>
        /// <param name="target">Resolved sample or destination transform.</param>
        /// <param name="label">Label for the pose capture button.</param>
        private static void Pose(SerializedProperty pose, Transform target, string label)
        {
            if (!ObjectGroupScope.Allows(pose))
                return;
            StudioGUI.PropertyField(pose, true);
            using (new EditorGUI.DisabledScope(target == null))
                if (StudioButton.Draw(new GUIContent(label, "Copy the selected transform's local position, rotation and scale.")))
                    pose.boxedValue = PlayerToolPose.Read(target);
        }

        #endregion

        #region Ejection

        /// <summary>Draws Eject targeting, launch or pull controls, and cleanup settings.</summary>
        /// <param name="settings">Eject settings in the draft or preset.</param>
        /// <param name="sections">Foldouts in the current editor.</param>
        internal static void Eject(SerializedProperty settings, ObjectStudioSections sections)
        {
            TransferInteractionControls.Target(settings.FindPropertyRelative("Target"), sections);
            EjectAnimationControls.Draw(settings, sections);
            if (sections.Draw("Eject mode", "Push objects away or pull them in.", settings, "Behavior"))
                using (new StudioIndentScope())
                    HoverControls.Field(settings, "Behavior");
            if (settings.FindPropertyRelative("Behavior").enumValueIndex == (int)EjectBehavior.BlackHole)
                BlackHoleControls.Draw(settings, sections);
            else
                Impulse(settings, sections);
            if (sections.Draw("Eject Collisions", "Choose layers to ignore for a short time after ejection.", settings, "IgnoreCollisions", "IgnoredLayers", "IgnoreDuration"))
                using (new StudioIndentScope())
                {
                    HoverControls.Field(settings, "IgnoreCollisions");
                    if (settings.FindPropertyRelative("IgnoreCollisions").boolValue)
                    {
                        HoverControls.Field(settings, "IgnoredLayers");
                        HoverControls.Field(settings, "IgnoreDuration");
                    }
                }
            if (sections.Draw("Eject Lifetime", "Choose whether to remove ejected objects after a delay.", settings, "Despawn", "DespawnDelay"))
                using (new StudioIndentScope())
                {
                    HoverControls.Field(settings, "Despawn");
                    if (settings.FindPropertyRelative("Despawn").boolValue)
                        HoverControls.Field(settings, "DespawnDelay");
                }
        }

        /// <summary>Draws impulse settings for self-ejection or for targets in the contact area.</summary>
        /// <param name="settings">Eject settings in the draft.</param>
        /// <param name="sections">Foldouts in the current editor.</param>
        private static void Impulse(SerializedProperty settings, ObjectStudioSections sections)
        {
            HoverControls.Field(settings, "SelfEject", "Self Eject");
            bool self = settings.FindPropertyRelative("SelfEject").boolValue;
            if (self)
            {
                if (sections.Draw("Team Rocket Spin", "Roll around the object's forward axis during self-ejection.", settings, "TeamRocketSpin", "SpinSpeed"))
                    using (new StudioIndentScope())
                    {
                        HoverControls.Field(settings, "TeamRocketSpin");
                        if (settings.FindPropertyRelative("TeamRocketSpin").boolValue)
                            HoverControls.Field(settings, "SpinSpeed", "Spin Speed (°/s)");
                    }
                HoverControls.Field(settings, "TemporaryPhysics");
                if (settings.FindPropertyRelative("TemporaryPhysics").boolValue)
                    SingleInteractionControls.DrawRelease(settings.FindPropertyRelative("Physics"), sections);
            }
            if (sections.Draw("Ejection", "Set how the launch force is applied.", settings, "IncludeTriggers", "Tolerance", "ReleaseKinematic", "Mode", "SelfImpulse", "UseBulletImpulse", "BulletImpulseMultiplier"))
                using (new StudioIndentScope())
                {
                    if (!self)
                    {
                        HoverControls.Field(settings, "IncludeTriggers");
                        HoverControls.Field(settings, "Tolerance");
                    }
                    if (!self || !settings.FindPropertyRelative("TemporaryPhysics").boolValue)
                        HoverControls.Field(settings, "ReleaseKinematic");
                    HoverControls.Field(settings, "Mode", "Force Mode");
                    if (self)
                    {
                        HoverControls.Field(settings, "UseBulletImpulse", "Use Shot Impulse");
                        if (settings.FindPropertyRelative("UseBulletImpulse").boolValue)
                            HoverControls.Field(settings, "BulletImpulseMultiplier", "Shot Impulse Multiplier");
                        else
                        {
                            HoverControls.Field(settings.FindPropertyRelative("SelfImpulse"), "Impulse");
                            HoverControls.Field(settings.FindPropertyRelative("SelfImpulse"), "Space");
                        }
                    }
                }
            if (!self && sections.Draw("Eject Impulses", "Each body uses the first rule whose flags match.", settings, "Rules"))
                using (new StudioIndentScope())
                    Rules(settings.FindPropertyRelative("Rules"));
        }

        /// <summary>Draws the ordered list of flag filters and impulses.</summary>
        /// <param name="rules">Impulse rules in their priority order.</param>
        private static void Rules(SerializedProperty rules)
        {
            for (int index = 0; index < rules.arraySize; index++)
            {
                SerializedProperty rule = rules.GetArrayElementAtIndex(index);
                using (new EditorGUILayout.HorizontalScope())
                {
                    rule.isExpanded = StudioArrayGUI.Foldout(rule, new GUIContent("Impulse " + (index + 1),
                        "A body uses this rule if its flags match and no earlier rule matched."));
                    using (new EditorGUI.DisabledScope(index == 0))
                        if (GUILayout.Button(new GUIContent("↑", "Give this rule higher priority."), GUILayout.Width(26f)))
                        {
                            rules.MoveArrayElement(index, index - 1);
                            break;
                        }
                    if (GUILayout.Button(new GUIContent("−", "Remove this impulse group."), GUILayout.Width(26f)))
                    {
                        rules.DeleteArrayElementAtIndex(index);
                        break;
                    }
                }
                if (!rule.isExpanded)
                    continue;
                using StudioIndentScope indent = new StudioIndentScope();
                ObjectFlagSelector.Draw(rule.FindPropertyRelative("Flags"));
                if (rule.FindPropertyRelative("Flags").arraySize > 1)
                    HoverControls.Field(rule, "Match");
                HoverControls.Field(rule, "Impulse");
                HoverControls.Field(rule, "Space");
            }
            if (StudioButton.Draw(new GUIContent("+ Add Impulse", "Add a rule with its own flags and launch force.")))
            {
                // Start with a blank rule and an empty flag list.
                rules.arraySize++;
                rules.GetArrayElementAtIndex(rules.arraySize - 1).boxedValue = new EjectRule();
                rules.GetArrayElementAtIndex(rules.arraySize - 1).isExpanded = true;
            }
        }

        #endregion

        #endregion
    }
}
