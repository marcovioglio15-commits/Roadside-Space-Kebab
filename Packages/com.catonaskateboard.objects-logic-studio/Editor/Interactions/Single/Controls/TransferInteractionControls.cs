using StudioGUI = CatOnASkateboard.StudioColors.Editor.StudioFieldGUI;
using CatOnASkateboard.PlayerStudio;
using CatOnASkateboard.StudioColors.Editor;
using CatOnASkateboard.StudioIdentity.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Draws dispenser, container and shared targeting settings in cards and presets.</summary>
    internal static class TransferInteractionControls
    {
        #region State

        private static readonly string[] toolOutputs = { "To Hand", "Single Output", "Continuous Output" };

        #endregion

        #region Methods

        #region Settings

        /// <summary>Draws the supply, outputs and stock steps for the selected dispenser mode.</summary>
        /// <param name="settings">Dispenser settings in the draft or preset.</param>
        /// <param name="requirement">Tool rules used to decide which output controls apply.</param>
        /// <param name="action">Button used to target the dispenser.</param>
        /// <param name="sections">Foldouts in the current editor.</param>
        internal static void Dispenser(SerializedProperty settings, SerializedProperty requirement, InputActionReference action, ObjectStudioSections sections)
        {
            Target(settings.FindPropertyRelative("Target"), sections);
            bool scoopOnly = settings.FindPropertyRelative("Mode").enumValueIndex == (int)DispenseMode.ScoopOnly;
            if (sections.Draw("Dispenser Supply", "Set the source, stock and sound for withdrawals.", settings, "UseContainer", "Prefab", "Unlimited", "Stock", "DestroyWhenEmpty", "DispenseSound", "IndirectDispenseSound"))
                using (new StudioIndentScope())
                {
                    HoverControls.Field(settings, "DispenseSound");
                    if (!scoopOnly && settings.FindPropertyRelative("DispenseSound").boolValue && SupportsIndirectSound(requirement))
                        HoverControls.Field(settings, "IndirectDispenseSound");
                    if (!scoopOnly)
                        HoverControls.Field(settings, "UseContainer");
                    if (scoopOnly || !settings.FindPropertyRelative("UseContainer").boolValue)
                        Prefab(settings.FindPropertyRelative("Prefab"));
                    HoverControls.Field(settings, "Unlimited");
                    if (!settings.FindPropertyRelative("Unlimited").boolValue)
                    {
                        HoverControls.Field(settings, "Stock");
                        if (!scoopOnly)
                            HoverControls.Field(settings, "DestroyWhenEmpty");
                    }
                }
            if (sections.Draw("Dispenser Output", "Choose how items reach the hand or leave the outlets.", settings,
                "Mode", "SeparateToolOutput", "ToolMode", "Interval", "OutputsPerShot", "ScatterShotOutputs", "ScatterDistanceMultiplier", "Outlets", "PickupDuration", "OutputRotation"))
                using (new StudioIndentScope())
                    DispenserOutput(settings, requirement, action);
            if (scoopOnly)
            {
                // Scoop Only updates visible portions instead of running the regular dispense steps.
                ScoopDisplayControls.Draw(settings, sections);
                return;
            }
            if (sections.Draw("Dispense counting", "Pick whether steps use items left or items dispensed.", settings, "StepCounter"))
                using (new StudioIndentScope())
                    HoverControls.Field(settings, "StepCounter");
            if (settings.FindPropertyRelative("UseContainer").boolValue || !settings.FindPropertyRelative("Unlimited").boolValue
                || settings.FindPropertyRelative("StepCounter").enumValueIndex == (int)DispenseStepCounter.Dispensed)
                InventoryFillControls.Draw(settings.FindPropertyRelative("FillSteps"), sections, "Dispense Steps");
        }

        /// <summary>Checks whether the allowed tools can trigger a dispense sound through a hit.</summary>
        /// <param name="requirement">Tool rules in the draft.</param>
        /// <returns>True when at least one allowed tool can use impact interactions.</returns>
        private static bool SupportsIndirectSound(SerializedProperty requirement)
        {
            if (requirement.boxedValue is not InteractionToolRequirement configuration)
                return false;
            return configuration.Mode switch
            {
                InteractionToolMode.All => true,
                InteractionToolMode.Specific => configuration.Tool != null && configuration.Tool.UsesImpactInteractions,
                InteractionToolMode.Selection => configuration.Tools != null && System.Array.Exists(configuration.Tools, tool => tool != null && tool.UsesImpactInteractions),
                _ => false
            };
        }

        /// <summary>Draws options used by either the targeting output or the separate tool output.</summary>
        /// <param name="settings">Dispenser output settings in the draft.</param>
        /// <param name="requirement">Tool rules and any selected tool.</param>
        /// <param name="action">Button used to target the dispenser.</param>
        private static void DispenserOutput(SerializedProperty settings, SerializedProperty requirement, InputActionReference action)
        {
            HoverControls.Field(settings, "Mode", "Targeting Output");
            DispenseMode mode = (DispenseMode)settings.FindPropertyRelative("Mode").enumValueIndex;
            DispenseMode toolMode = mode;
            InteractionToolMode restriction = (InteractionToolMode)requirement.FindPropertyRelative("Mode").enumValueIndex;
            PlayerTool tool = requirement.FindPropertyRelative("Tool").objectReferenceValue as PlayerTool;
            // Separate tool output needs its own Use Tool button.
            if (DispenserSettings.CanSeparateToolOutput(mode, restriction, tool) && DispenserToolActions.HasDistinctAction(action, tool))
            {
                HoverControls.Field(settings, "SeparateToolOutput");
                if (settings.FindPropertyRelative("SeparateToolOutput").boolValue)
                {
                    SerializedProperty output = settings.FindPropertyRelative("ToolMode");
                    if (ObjectGroupScope.Allows(output))
                        output.enumValueIndex = StudioGUI.Popup(StudioFieldMenu.Value(output, new GUIContent("Tool Output", output.tooltip)),
                            output.enumValueIndex, toolOutputs);
                    toolMode = (DispenseMode)output.enumValueIndex;
                }
            }
            // Show hand pickup settings if either output can place an item in the hand.
            if (mode == DispenseMode.ToHand || toolMode == DispenseMode.ToHand)
            {
                HoverControls.Field(settings, "PickupDuration");
                HoverControls.Field(settings, "OutputRotation");
            }
            if (mode == DispenseMode.ContinuousOutput || toolMode == DispenseMode.ContinuousOutput && tool?.UsesImpactInteractions != true)
                HoverControls.Field(settings, "Interval");
            if (DispenserSettings.UsesWeaponBatch(toolMode, restriction, tool))
            {
                HoverControls.Field(settings, "OutputsPerShot");
                HoverControls.Field(settings, "ScatterShotOutputs");
                if (settings.FindPropertyRelative("ScatterShotOutputs").boolValue)
                    HoverControls.Field(settings, "ScatterDistanceMultiplier");
            }
            if (DispenserSettings.UsesWorldOutput(mode) || DispenserSettings.UsesWorldOutput(toolMode))
                DispenserOutletControls.Draw(settings);
        }

        /// <summary>Draws container targeting, storage and fill steps for its selected mode.</summary>
        /// <param name="settings">Container settings in the draft or preset.</param>
        /// <param name="sections">Foldouts in the current editor.</param>
        internal static void Container(SerializedProperty settings, ObjectStudioSections sections)
        {
            HoverControls.Field(settings, "Mode", "Container Mode");
            if (settings.FindPropertyRelative("Mode").enumValueIndex != (int)ContainerMode.ScoopFromDispenser)
                Target(settings.FindPropertyRelative("Target"), sections);
            if (sections.Draw("Container Storage", "Set accepted items and the rules for storing or scooping them.", settings, "AllowedFlags", "Match", "Unlimited", "Capacity", "LimitToDispenserSpace", "KeepVisible", "Position", "Rotation", "Spacing", "InitialFill", "ScoopAmount", "ScoopAnimation"))
                using (new StudioIndentScope())
                    Storage(settings);
            ContainerMode mode = (ContainerMode)settings.FindPropertyRelative("Mode").enumValueIndex;
            bool allowItemFill = mode == ContainerMode.ScoopFromDispenser
                || mode == ContainerMode.StoreObjects && !settings.FindPropertyRelative("KeepVisible").boolValue;
            InventoryFillControls.Draw(settings.FindPropertyRelative("FillSteps"), sections, "Container Steps", allowItemFill);
        }

        /// <summary>Draws the capacity, placement and scoop fields used by the current mode.</summary>
        /// <param name="settings">Container settings being edited.</param>
        private static void Storage(SerializedProperty settings)
        {
            SerializedProperty flags = settings.FindPropertyRelative("AllowedFlags");
            if (ObjectGroupScope.Allows(flags))
                ObjectFlagSelector.Draw(flags);
            if (flags.arraySize > 1)
                HoverControls.Field(settings, "Match");
            ContainerMode mode = (ContainerMode)settings.FindPropertyRelative("Mode").enumValueIndex;
            // Refill uses the dispenser's stock, so it only needs the accepted item filter here.
            if (mode == ContainerMode.RefillDispenser)
                return;
            if (mode == ContainerMode.ScoopFromDispenser)
            {
                HoverControls.Field(settings, "Capacity");
                HoverControls.Field(settings, "InitialFill");
                HoverControls.Field(settings, "ScoopAmount");
                ScoopAnimationControls.Draw(settings.FindPropertyRelative("ScoopAnimation"));
                return;
            }
            HoverControls.Field(settings, "Unlimited");
            if (!settings.FindPropertyRelative("Unlimited").boolValue)
                HoverControls.Field(settings, "Capacity");
            HoverControls.Field(settings, "LimitToDispenserSpace");
            HoverControls.Field(settings, "KeepVisible");
            if (settings.FindPropertyRelative("KeepVisible").boolValue)
            {
                HoverControls.Field(settings, "Position");
                HoverControls.Field(settings, "Rotation");
                HoverControls.Field(settings, "Spacing");
            }
        }

        /// <summary>Draws reach, aim and obstacle settings for a targeted action.</summary>
        /// <param name="target">Serialized targeting configuration.</param>
        /// <param name="sections">Foldouts in the current editor.</param>
        internal static void Target(SerializedProperty target, ObjectStudioSections sections)
        {
            if (!sections.Draw("Action Targeting", "Set the action's range, aim and blocking layers.", target))
                return;
            using StudioIndentScope indent = new StudioIndentScope();
            HoverControls.Field(target, "Distance");
            HoverControls.Field(target, "Mode", "Targeting Mode");
            Aim(target, "Mode", "Offset");
            HoverControls.Field(target, "ObstacleMask");
            HoverControls.Field(target, "DrawGizmos");
        }

        /// <summary>Shows the radius or solid-hit options used by the current aiming mode.</summary>
        /// <param name="target">Serialized targeting settings.</param>
        /// <param name="mode">Name of the selected aiming mode field.</param>
        /// <param name="offset">Name of the optional anchor offset field.</param>
        internal static void Aim(SerializedProperty target, string mode, string offset)
        {
            // Center Collider already tests the cursor against the collider.
            if (target.FindPropertyRelative(mode).enumValueIndex == (int)HoverTargetMode.CenterCollider)
                return;
            HoverControls.Field(target, "SolidHitOnly");
            if (target.FindPropertyRelative("SolidHitOnly").boolValue)
                return;
            if (target.FindPropertyRelative(mode).enumValueIndex == (int)HoverTargetMode.ViewCenter)
            {
                HoverControls.Field(target, "CenterRadius");
                HoverControls.Field(target, offset);
            }
        }

        /// <summary>Shows a picker for prefab roots in the Project window.</summary>
        /// <param name="property">Prefab reference in the draft.</param>
        internal static void Prefab(SerializedProperty property)
        {
            if (!ObjectGroupScope.Allows(property))
                return;
            EditorGUI.BeginChangeCheck();
            GameObject selected = (GameObject)StudioGUI.ObjectField(StudioFieldMenu.Value(property, new GUIContent(property.displayName, property.tooltip)),
                property.objectReferenceValue, typeof(GameObject), false);
            if (EditorGUI.EndChangeCheck())
                if (selected == null || PrefabUtility.IsPartOfPrefabAsset(selected) && selected.transform.parent == null)
                    property.objectReferenceValue = selected;
                else
                    Debug.LogWarning("Choose a prefab root from the Project window.");
        }

        #endregion

        #endregion
    }
}
